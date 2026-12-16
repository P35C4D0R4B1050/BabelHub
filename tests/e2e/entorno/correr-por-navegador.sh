#!/usr/bin/env bash
# Corre los recorridos un navegador cada vez, sembrando antes de cada uno. Con una sola siembra, los tres proyectos comparten el mismo stock (8 unidades en Ayacucho) y las compras de uno dejaban sin stock a otro
# («No hay stock suficiente»). Uso (con el entorno ya arrancado): bash tests/e2e/entorno/correr-por-navegador.sh pagos pedidos
# Navegadores: E2E_NAVEGADORES="escritorio telefono" (por defecto, los tres; quita «webkit» si la caché no lo tiene). Termina con error si alguno falla, después de correrlos todos.
set -uo pipefail
cd "$(dirname "$0")/.."

fallidos=()
for navegador in ${E2E_NAVEGADORES:-escritorio telefono webkit}; do
  echo "== $navegador: sembrando y corriendo"
  bash entorno/sembrar-datos.sh --limpiar || exit 2
  npx playwright test "$@" --project="$navegador" --workers=1 || fallidos+=("$navegador")
done
if [[ ${#fallidos[@]} -gt 0 ]]; then
  echo "Con fallos en: ${fallidos[*]}" >&2
  exit 1
fi
