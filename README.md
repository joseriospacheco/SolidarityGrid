# SolidarityGrid — El Protocolo del Buen Samaritano

PoC de una malla de procesamiento de pagos en **.NET 8**, sin punto único de
fallo y sin ningún message broker externo. Los 3 nodos se coordinan entre sí
por HTTP directo (mesh P2P).

## Arquitectura de componentes

```
┌──────────────────────────────────────────────────────────────────┐
│                        CLIENTE EXTERNO                            │
│              POST /pay { amount, payload }                        │
└──────────────────────────┬───────────────────────────────────────┘
                           │
                           ▼
┌──────────────────────────────────────────────────────────────────┐
│                      GATEWAY (nginx)                              │
│                  round-robin :8080                                 │
│          (no participa en el consenso ni en la lógica)            │
└──┬────────────────┬────────────────┬──────────────────────────────┘
   │                │                │
   ▼                ▼                ▼
┌──────────┐  ┌──────────┐  ┌──────────┐
│  node-1  │  │  node-2  │  │  node-3  │
│  :8081   │  │  :8082   │  │  :8083   │
└────┬─────┘  └────┬─────┘  └────┬─────┘
     │             │             │
     │     HTTP Mesh (P2P)       │
     ├─────────────┼─────────────┤
     │     /internal/claim       │
     │     /internal/complete    │
     │     /internal/state       │
     │     /health (heartbeat)   │
     └───────────────────────────┘

           ┌─── CAPAS CLEAN ARCHITECTURE ──┐
           │                               │
           │  ┌────── API (presentación) ──┤
           │  │  Program.cs, Endpoints     │
           │  │  MapEndpoints()            │
           │  ├───── Application (casos de uso) ─┤
           │  │  PaymentService            │
           │  │  AcceptNewPayment()         │
           │  │  TakeOverAsync()            │
           │  ├── Infrastructure (implementaciones) │
           │  │  TransactionStore  ← CAS   │
           │  │  MeshClient        ← P2P   │
           │  │  HeartbeatMonitor  ← ping  │
           │  ├────── Domain (entidades) ──┤
           │  │  Payment, PaymentStatus    │
           │  │  ITransactionStore         │
           │  └────────────────────────────┘
           └───────────────────────────────┘
```

## Clean Architecture

El código sigue los principios de **Clean Architecture** (Robert C. Martin)
para mantener separación de responsabilidades y dependencias:

| Capa | Depende de | Responsabilidad |
|---|---|---|
| **Domain** | Nada | Entidades (`Payment`), enums (`PaymentStatus`), contratos (`ITransactionStore`) |
| **Application** | Domain | Casos de uso (`PaymentService`), DTOs, puertos de salida (`IMeshClient`, `IPaymentService`, `IHeartbeatMonitor`) |
| **Infrastructure** | Application | Implementaciones concretas (`TransactionStore`, `MeshClient`, `HeartbeatMonitor`) |
| **Api** | Infrastructure + Application | `Program.cs` (bootstrap), endpoints HTTP, registro de DI |

La **dependency rule** se respeta estrictamente: las dependencias apuntan
hacia adentro (Domain no sabe nada de las demás capas). La composición
final se hace en `Api/Extensions/ServiceCollectionExtensions.cs`.

## Estrategia de comunicación

Los nodos se comunican exclusivamente por **HTTP directo** (mesh P2P). No hay
broker externo, no hay UDP multicast, no hay gRPC streams.

### Canales de comunicación

| Canal | Dirección | Frecuencia | Propósito |
|---|---|---|---|
| `GET /health` | Nodo → cada peer | Cada 2s | Heartbeat / liveness |
| `POST /internal/claim` | Nodo → todos los peers | 1-2 por transacción | Anunciar "yo tomé este trabajo" |
| `POST /internal/complete` | Nodo → todos los peers | 1 por transacción | Anunciar "este trabajo terminó" |
| `GET /internal/state` | Nodo → peers (bootstrap) | 1 al arrancar | Sincronizar estado al reiniciar |

### ¿Por qué HTTP en vez de gRPC o UDP?

- Para 3 nodos el volumen de mensajes es mínimo (< 10 msg/s).
- HTTP es trivial de depurar con `curl`.
- No añade infraestructura extra al `docker-compose`.
- La latencia no es crítica (el pago ya tiene delay de 5-10s).

## Estrategia de consenso

El consenso se logra con **dos mecanismos combinados** que resuelven el
problema central: *"quién rescata"* y *"cómo evitar doble procesamiento"*.

### Nivel 1: Elección determinista de rescatista (sin coordinación extra)

Cuando un nodo detecta que un peer cayó (2 heartbeats fallidos consecutivos),
todos los nodos vivos calculan **de forma independiente** quién debe actuar:

```
rescatista = min( { nodos vivos } )
```

Como todos parten de la misma vista (*aproximadamente* al mismo tiempo),
todos llegan al mismo resultado sin enviarse ni un solo mensaje de
coordinación. Esto evita la carrera clásica donde dos nodos intentan
rescatar la misma transacción.

**¿Y si dos nodos detectan la caída en momentos distintos?**

El que detecta primero ejecuta `OnPeerDownAsync` inmediatamente. Si el que
detecta después no es el menor ID, simplemente no hace nada. Si por algún
desfase el menor ID detecta después que otro nodo, el segundo se da cuenta
de que el takeover ya ocurrió porque la versión de la transacción avanzó
(protegido por el Nivel 2).

### Nivel 2: CAS por versión (fencing token)

Cada `Payment` lleva un `int Version` que actúa como **fencing token**.
`ApplyIfNewer()` implementa el CAS:

```
¿La transacción ya está Completed?  →  RECHAZAR (estado terminal)
¿La versión entrante es MAYOR?      →  ACEPTAR
No                                  →  RECHAZAR
```

Esto garantiza **idempotencia** incluso si:

- Llega un mensaje duplicado por retries.
- Llega un mensaje fuera de orden (latencia de red).
- Dos nodos intentan completar la misma transacción por error.

### Nivel 3: Bootstrap al arrancar

Si un nodo se reinicia (después de ser matado), arranca **en blanco**. En
`ApplicationStarted` hace un bootstrap: consulta `/internal/state` de sus
peers para reconstruir el estado conocido. Así no asume que sus
transacciones viejas siguen pendientes ni reintenta completar algo que ya
otro nodo terminó.

### Flujo completo del takeover

```
  node-1                node-2                node-3
    │                     │                     │
    │──[procesa TX-99]───│                     │
    │                     │                     │
    │  ( MUERE )          │                     │
    │                     │                     │
    │                     │◄── ping /health ────│
    │                     │── ping /health ────►│
    │                     │  (timeout)          │  (timeout)
    │                     │                     │
    │                     │  node-1 falló 2x    │  node-1 falló 2x
    │                     │  ¿soy el menor vivo? │  ¿soy el menor vivo?
    │                     │  Sí → tomo takeover  │  No → espero
    │                     │                     │
    │                     │──[claim TX-99]─────►│
    │                     │──[procesa TX-99]───│
    │                     │──[complete TX-99]─►│
    │                     │                     │
    │                     │  TX-99 Completed     │  TX-99 Completed
```

## Idempotencia: garantía de una sola vez

El sistema garantiza que una transacción se completa exactamente una vez:

1. **Elección determinista** → solo un nodo intenta el takeover.
2. **CAS por versión** → si dos nodos intentaran completar, el segundo se
   descarta porque su versión no es mayor.
3. **Estado terminal inmutable** → `Completed` nunca se sobreescribe, ni
   siquiera con una versión mayor.

## Observabilidad

Los logs siguen el formato que pide el enunciado:

```
[node-2] Detecté que node-1 dejó de responder.
[node-2] Asumiendo transacción TX-99 (antes en node-1).
[node-2] Transacción TX-99 completada con éxito.
```

## Cómo ejecutar

### Un solo comando (requisito mínimo)

```bash
docker compose up -d --build
```

### Menú interactivo

```bash
./run.sh
```

### Simular una caída manualmente

```bash
# Terminal 1: enviar un pago
curl -X POST http://localhost:8080/pay \
  -H "Content-Type: application/json" \
  -d '{"amount": 1000.00, "payload": "test"}'

# Terminal 2: matar el nodo a mitad de proceso (tras ~3s)
docker kill node-1

# Verificar que la transacción se completó en otro nodo
curl -s http://localhost:8082/internal/state

# Recuperar el nodo caído
docker start node-1
```

## Estructura del repositorio

```
SolidarityGrid/
├── SolidarityGrid.sln
├── run.sh                       # menú interactivo
├── docker-compose.yaml          # 3 nodos + gateway nginx
├── nginx/
│   └── nginx.conf               # round-robin a los 3 nodos
├── scripts/
│   ├── send-payment.sh          # envía un pago de prueba
│   ├── simulate-failure.sh      # mata un nodo a mitad de proceso
│   └── local-pipeline.sh        # ciclo de vida completo automatizado
└── src/SolidarityGrid.Node/
    ├── Dockerfile
    ├── SolidarityGrid.Node.csproj
    ├── Program.cs               # bootstrap + DI wiring
    ├── Properties/
    │   └── launchSettings.json
    ├── Domain/                              ← capa más interna
    │   ├── Entities/
    │   │   └── Payment.cs                   # entidad del negocio
    │   ├── Enums/
    │   │   └── PaymentStatus.cs             # Claimed, Completed
    │   └── Interfaces/
    │       └── ITransactionStore.cs         # puerto de repositorio
    ├── Application/                         ← casos de uso
    │   ├── DTOs/
    │   │   ├── Requests.cs                  # PayRequest, ClaimMessage, CompleteMessage
    │   │   └── Responses.cs                 # NodeStateResponse
    │   ├── Interfaces/
    │   │   ├── IMeshClient.cs               # puerto de comunicación P2P
    │   │   ├── IPaymentService.cs           # puerto de lógica de pagos
    │   │   └── IHeartbeatMonitor.cs         # puerto de health snapshot
    │   └── Services/
    │       └── PaymentService.cs            # lógica de negocio
    ├── Infrastructure/                      ← implementaciones concretas
    │   ├── Store/
    │   │   └── TransactionStore.cs          # CAS por versión en memoria
    │   ├── Mesh/
    │   │   └── MeshClient.cs                # HTTP fan-out a peers
    │   └── Heartbeat/
    │       └── HeartbeatMonitor.cs          # detección de caídas + takeover
    └── Api/                                 ← punto de entrada
        ├── Endpoints/
        │   └── Endpoints.cs                 # MapEndpoints()
        └── Extensions/
            └── ServiceCollectionExtensions.cs  # DI registration
```
