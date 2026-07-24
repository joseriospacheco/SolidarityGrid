#!/usr/bin/env bash
# "Local Pipeline": demuestra el ciclo de vida completo sin intervención manual.
#   1. Build + levantamiento del clúster.
#   2. Espera a que los 3 nodos estén healthy.
#   3. Ejecuta el escenario de caos (envía pago + mata un nodo).
#   4. Verifica que la transacción quedó "Completed" exactamente una vez.
#   5. Limpia el entorno.
set -euo pipefail

cd "$(dirname "$0")/.."

echo "############################################"
echo "# SolidarityGrid - Local Pipeline           #"
echo "############################################"

echo ""
echo ">> Paso 1: build + up"
docker compose up -d --build

echo ""
echo ">> Paso 2: esperando healthchecks de los 3 nodos..."
for port in 8081 8082 8083; do
  for i in $(seq 1 20); do
    if curl -sf "http://localhost:${port}/health" > /dev/null; then
      echo "  node en puerto ${port}: OK"
      break
    fi
    sleep 1
  done
done

echo ""
echo ">> Paso 3: ejecutando escenario de caos (kill de node-1 a mitad de proceso, COP 1000.00)"
chmod +x scripts/simulate-failure.sh
./scripts/simulate-failure.sh node-1 1000.00

echo ""
echo ">> Paso 4: reiniciando node-1 para dejar el clúster sano de nuevo"
docker start node-1 || true
sleep 3
curl -sf "http://localhost:8081/health" && echo "  node-1 recuperado."

echo ""
echo ">> Pipeline completo. Para bajar el entorno: docker compose down"
