#!/usr/bin/env bash
# Simula la caída abrupta de un nodo mientras procesa un pago.
#
# Uso:
#   ./scripts/simulate-failure.sh [nodo] [monto]
#   ./scripts/simulate-failure.sh node-1 1000.00
#
# Qué hace:
#   1. Envía un pago al gateway (puede caer en cualquier nodo).
#   2. Espera ~3 segundos (a mitad del procesamiento de 5-10s).
#   3. Mata el contenedor indicado con "docker kill" (simula una caída
#      real de proceso, no un apagado ordenado).
#   4. Espera y consulta /internal/state de los nodos sobrevivientes
#      para mostrar que la transacción terminó "Completed".
NODE_TO_KILL="${1:-node-1}"
AMOUNT="${2:-1000.00}"
GATEWAY_URL="${GATEWAY_URL:-http://localhost:8080}"

echo "== 1) Enviando pago de prueba (COP ${AMOUNT}) =="
RESPONSE=$(curl -s -X POST "${GATEWAY_URL}/pay" \
  -H "Content-Type: application/json" \
  -d "{\"amount\": ${AMOUNT}, \"payload\": \"chaos-test\"}")
echo "Respuesta inicial: ${RESPONSE}"

TX_ID=$(echo "${RESPONSE}" | grep -o '"TxId":"[^"]*"' | cut -d'"' -f4)
echo "TxId asignado: ${TX_ID}"

echo ""
echo "== 2) Esperando 3 segundos (el nodo está a mitad de camino) =="
sleep 3

echo ""
echo "== 3) Matando el contenedor ${NODE_TO_KILL} abruptamente (docker kill) =="
docker kill "${NODE_TO_KILL}" || true

echo ""
echo "== 4) Esperando a que los sobrevivientes detecten la caída y rescaten =="
sleep 12

echo ""
echo "== 5) Estado final visto por los nodos vivos =="
for port in 8081 8082 8083; do
  echo "--- puerto ${port} ---"
  curl -s "http://localhost:${port}/internal/state" || true
  echo ""
done

echo ""
echo "Revisa los logs con: docker logs node-2 --tail 50   (o node-3)"
echo "Para reiniciar el nodo caído: docker start ${NODE_TO_KILL}"
