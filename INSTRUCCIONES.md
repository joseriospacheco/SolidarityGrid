# Instrucciones para simular el escenario de caos

Prueba de resiliencia de **SolidarityGrid**: matar un nodo a mitad de
procesamiento y verificar que otro toma el relevo automáticamente.

---

## 1. Levantar el clúster

```bash
docker compose up -d --build
```

## 2. Confirmar que los 3 nodos y el gateway están sanos

```bash
docker compose ps
curl http://localhost:8081/health
curl http://localhost:8082/health
curl http://localhost:8083/health
```

Todos deben responder `{"nodeId":"node-X","status":"alive"}`.

## 3. Abrir logs en una terminal aparte

```bash
docker compose logs -f node-1 node-2 node-3
```

Déjala corriendo para ver los eventos en tiempo real.

## 4. Enviar un pago en otra terminal

```bash
curl -X POST http://localhost:8080/pay \
  -H "Content-Type: application/json" \
  -d '{"amount": 1000.00, "payload": "test-manual"}'
```

Anota el `TxId` que devuelve, ej: `{"TxId":"TX-XXXXXX"}`.

## 5. Identificar el nodo dueño y matarlo

Revisa en los logs qué nodo dijo `"Recibí el pago TX-XXXXXX"`. Ese es
el nodo que está procesando. En los 3-4 segundos siguientes, mátalo:

```bash
docker kill node-1   # o node-2 / node-3, el que corresponda
```

> Si matas un nodo distinto al dueño, el takeover no se dispara
> porque el dueño sigue vivo y completa solo.

## 6. Observar el takeover en los logs

En 4-6 segundos deberías ver algo como:

```
[node-2] Detecté que node-1 dejó de responder.
[node-2] Asumiendo transacción TX-XXXXXX (antes en node-1).
[node-2] Transacción TX-XXXXXX completada con éxito.
```

## 7. Verificar el estado final

```bash
# El nodo muerto (808X) dará "connection refused" — es normal
curl http://localhost:8082/status/TX-XXXXXX
curl http://localhost:8083/status/TX-XXXXXX
```

Debe mostrar `"Status":"Completed"` en los nodos vivos.

## 8. Verificar idempotencia

La transacción debe aparecer como `Completed` exactamente una vez
en el estado de cada nodo vivo:

```bash
curl -s http://localhost:8082/internal/state | grep -o '"Completed"' | wc -l
# Debe devolver 1
```

## 9. Reiniciar el nodo caído

```bash
docker start node-1
curl http://localhost:8081/health
```

El nodo reiniciado sincronizará el estado con sus peers vía bootstrap.

---

## Alternativa: forzar el pago a un nodo específico

Para evitar tener que adivinar qué nodo recibió el pago, puedes
saltarte el gateway y enviar el pago directo al nodo que quieras
matar:

```bash
curl -X POST http://localhost:8081/pay \
  -H "Content-Type: application/json" \
  -d '{"amount": 1000.00, "payload": "directo"}'

docker kill node-1   # sabes con certeza que es el dueño
```

## Alternativa: script automatizado

```bash
./scripts/simulate-failure.sh node-1 1000.00
```

Hace todo automático: envía pago, espera, mata, y muestra el estado final.

## Pipeline completo

```bash
./scripts/local-pipeline.sh
```

Ejecuta build → up → chaos → recovery en un solo comando.
