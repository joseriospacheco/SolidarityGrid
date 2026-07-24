#!/usr/bin/env bash
# Envía un pago a través del gateway (round-robin) y muestra el TxId asignado.
set -euo pipefail

GATEWAY_URL="${GATEWAY_URL:-http://localhost:8080}"
AMOUNT="${1:-1000.00}"

echo "Enviando pago de COP ${AMOUNT} a ${GATEWAY_URL}/pay ..."
RESPONSE=$(curl -s -X POST "${GATEWAY_URL}/pay" \
  -H "Content-Type: application/json" \
  -d "{\"amount\": ${AMOUNT}, \"payload\": \"compra-demo\"}")

echo "Respuesta: ${RESPONSE}"
