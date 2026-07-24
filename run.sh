#!/usr/bin/env bash
# Menú interactivo de SolidarityGrid. Pensado para quien no quiere
# memorizar comandos de docker/make: solo corre ./run.sh y elige una opción.
set -euo pipefail
cd "$(dirname "$0")"

GREEN='\033[0;32m'
CYAN='\033[0;36m'
YELLOW='\033[1;33m'
NC='\033[0m'

check_requirements() {
  if ! command -v docker &> /dev/null; then
    echo "Docker no está instalado o no está en el PATH. Instálalo antes de continuar."
    exit 1
  fi
  if ! docker compose version &> /dev/null; then
    echo "No se encontró 'docker compose' (plugin v2). Instálalo o usa 'docker-compose' manualmente."
    exit 1
  fi
}

wait_for_health() {
  echo -e "${CYAN}Esperando a que los 3 nodos respondan...${NC}"
  for port in 8081 8082 8083; do
    for i in $(seq 1 20); do
      if curl -sf "http://localhost:${port}/health" > /dev/null 2>&1; then
        echo -e "  nodo :${port} -> ${GREEN}OK${NC}"
        break
      fi
      sleep 1
      if [ "$i" -eq 20 ]; then
        echo -e "  nodo :${port} -> ${YELLOW}no respondió a tiempo${NC}"
      fi
    done
  done
}

show_status() {
  for port in 8081 8082 8083; do
    echo -e "${CYAN}--- nodo en puerto ${port} ---${NC}"
    curl -s "http://localhost:${port}/internal/state" || true
    echo ""
  done
}

menu() {
  echo ""
  echo "======================================"
  echo "   SolidarityGrid — Panel de control"
  echo "======================================"
  echo "  1) Levantar el clúster (build + up)"
  echo "  2) Enviar un pago de prueba"
  echo "  3) Simular caída de un nodo (chaos test)"
  echo "  4) Ver estado/salud de los 3 nodos"
  echo "  5) Ver logs en vivo (todos los servicios)"
  echo "  6) Correr el pipeline completo automatizado"
  echo "  7) Bajar el clúster"
  echo "  8) Limpiar todo (contenedores + imágenes locales)"
  echo "  0) Salir"
  echo "--------------------------------------"
  read -rp "Elige una opción: " opt

  case "$opt" in
    1)
      docker compose up -d --build
      wait_for_health
      ;;
    2)
      read -rp "Monto a enviar COP [1000.00]: " amount
      amount="${amount:-1000.00}"
      ./scripts/send-payment.sh "$amount"
      ;;
    3)
      read -rp "Nodo a matar (node-1/node-2/node-3) [node-1]: " node
      node="${node:-node-1}"
      read -rp "Monto a enviar COP [1000.00]: " amount
      amount="${amount:-1000.00}"
      ./scripts/simulate-failure.sh "$node" "$amount"
      ;;
    4)
      show_status
      ;;
    5)
      echo "(Ctrl+C para salir de los logs)"
      docker compose logs -f
      ;;
    6)
      ./scripts/local-pipeline.sh
      ;;
    7)
      docker compose down
      ;;
    8)
      docker compose down --rmi local --volumes --remove-orphans
      ;;
    0)
      exit 0
      ;;
    *)
      echo "Opción no reconocida."
      ;;
  esac
}

check_requirements
while true; do
  menu
done
