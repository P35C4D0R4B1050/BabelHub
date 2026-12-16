#!/usr/bin/env bash
# Ejecuta un escenario k6 que mide la TIENDA (el E-commerce), no el Inventario: hoy `checkout-con-asistente` (asistente-compra-ia T24). Usa la misma imagen fijada de k6 que
# ejecutar.sh y deja los resultados en progress/evidencias/k6/<fecha>/. La tienda debe correr antes en Development con el entorno de las pruebas E2E (tests/e2e/entorno/:
# preparar-entorno.sh, sembrar-datos.sh y arrancar-host.sh con E2E_TLS=1) y el proveedor simulado lento del asistente, p. ej. con un archivo E2E_ENV_ADICIONAL que diga
#   BABELHUB__Asistente__Adaptador='Simulado'  BABELHUB__Asistente__Simulado__Modo='Lento'  BABELHUB__Asistente__Simulado__DemoraEnSegundos='40'
# Uso: bash tests/load/ejecutar-tienda.sh checkout-con-asistente. La clave del sembrador sale del archivo de entorno E2E (fuera del repositorio) y nunca se escribe en resultados.
set -euo pipefail
cd "$(dirname "$0")/../.."
escenario="${1:?uso: ejecutar-tienda.sh <escenario>}"
[ -f "tests/load/escenarios/$escenario.js" ] || { echo "no existe el escenario $escenario" >&2; exit 2; }
set -a; source "${E2E_ENV_FILE:-${LOCALAPPDATA:-$HOME}/babelhub-e2e/env}"; set +a
IMAGEN_K6="${IMAGEN_K6:-grafana/k6@sha256:3d8e5c7f1d53ec59408c2ffbd9943602a0985ffcbd4a2430ec00f3ffca89796e}"
puerto="${E2E_PUERTO_HTTPS:-8443}"
fecha="${CARGA_FECHA:-$(date +%Y-%m-%d)}"
resultados="progress/evidencias/k6/$fecha"
mkdir -p "$resultados"
curl -sk -o /dev/null -w "%{http_code}" "https://localhost:$puerto/catalogo" | grep -q 200 || { echo "la tienda no responde en https://localhost:$puerto" >&2; exit 3; }

export BASE_URL="https://host.docker.internal:$puerto" HOST_DE_LA_TIENDA="localhost:$puerto" SEMBRADOR="$BABELHUB__Sembrador__Clave" DIRECTORIO_DE_RESULTADOS=/resultados MSYS_NO_PATHCONV=1
extra=()
for v in DEPURAR PAUSA_DEL_ASISTENTE_S CLIENTES_DEL_ASISTENTE COMPRADORES RITMO SEGUNDOS_BASE SEGUNDOS_CON_ASISTENTE OBRA EDICION SUCURSAL; do [ -n "${!v:-}" ] && { export "$v"; extra+=(-e "$v"); }; done
nombre_k6="${CARGA_PROYECTO:-bhtienda}-k6"
docker rm -f "$nombre_k6" >/dev/null 2>&1 || true
trap 'docker rm -f "$nombre_k6" >/dev/null 2>&1 || true' EXIT
timeout "${TOPE_K6_S:-900}" docker run --name "$nombre_k6" --rm -i \
  -v "$(cygpath -w "$PWD/tests/load"):/carga:ro" -v "$(cygpath -w "$PWD/$resultados"):/resultados" \
  -e BASE_URL -e HOST_DE_LA_TIENDA -e SEMBRADOR -e DIRECTORIO_DE_RESULTADOS "${extra[@]}" \
  "$IMAGEN_K6" run "/carga/escenarios/$escenario.js"
