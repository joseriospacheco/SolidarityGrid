# Instrucciones para simular el escenario de caos

Usa el menú interactivo `run.sh`. Todas las opciones están numeradas.

---

## 1. Abrir el menú

```bash
./run.sh
```

## 2. Opción 1 — Levantar el clúster

Selecciona `1) Levantar el clúster (build + up)`. Espera a que los 3 nodos
respondan (el menú lo indica).

Para confirmar manualmente que los 3 nodos y el gateway están sanos:

```bash
curl http://localhost:8081/health
curl http://localhost:8082/health
curl http://localhost:8083/health
```

Todos deben responder `{"nodeId":"node-X","status":"alive"}`.

## 3. Opción 5 — Ver logs en vivo

Elige `5) Ver logs en vivo (todos los servicios)`. Déjala corriendo en una
terminal para ver los eventos en tiempo real (Ctrl+C para salir).

## 4. Opción 3 — Simular la caída

**En otra terminal**, abre `run.sh` de nuevo y elige:

```
3) Simular caída de un nodo (chaos test)
```

Te pedirá:
- **Nodo a matar**: `node-1` (por defecto)
- **Monto COP**: `1000` (por defecto)

El script envía un pago, espera 3s, mata el nodo, y muestra el estado final
de los nodos vivos con la transacción `"Status":"Completed"`.

Para verificar manualmente el resultado final, consulta el estado en cada
nodo (el nodo muerto dará "connection refused" — es normal):

```bash
curl http://localhost:8082/status/TX-XXXX
curl http://localhost:8083/status/TX-XXXX
```

Debe mostrar `"Status":"Completed"` en los nodos vivos.

## 5. Opción 4 — Ver el estado

En cualquier momento puedes elegir `4) Ver estado/salud de los 3 nodos` para
inspeccionar las transacciones conocidas por cada nodo.

## 6. Opción 1 de nuevo — Reiniciar el nodo caído

Si quieres dejar el clúster sano otra vez:

```bash
docker start node-1
```

Luego elige `4) Ver estado/salud de los 3 nodos` para confirmar que
node-1 se recuperó.

## 7. Opción 7 — Bajar el clúster

```bash
7) Bajar el clúster
```

---

### Resumen del menú

| Opción | Acción |
|---|---|
| 1 | Levantar clúster |
| 2 | Enviar pago de prueba |
| 3 | **Simular caída (chaos test)** |
| 4 | Ver estado/salud |
| 5 | Ver logs en vivo |
| 6 | Pipeline completo automatizado |
| 7 | Bajar clúster |
| 8 | Limpiar todo |
| 0 | Salir |
