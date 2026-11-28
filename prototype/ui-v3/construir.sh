#!/usr/bin/env bash
# Regenera el prototipo v3: las páginas (Node, sin dependencias) y la hoja de estilos (Tailwind CSS 4 + daisyUI 5 sin Node ni CDN).
#   bash prototype/ui-v3/construir.sh
# Usa las mismas herramientas verificadas que la aplicación: si faltan en .herramientas/, primero corre scripts/construir-estilos.sh,
# que las descarga y comprueba su huella SHA-256 contra src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Web/versiones.json.
set -euo pipefail

AQUI="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
RAIZ="$(cd "$AQUI/../.." && pwd)"
case "$(uname -s)" in MINGW*|MSYS*|CYGWIN*) TW="$RAIZ/.herramientas/tailwind/tailwindcss.exe" ;; *) TW="$RAIZ/.herramientas/tailwind/tailwindcss" ;; esac

if [ ! -x "$TW" ] || [ ! -f "$RAIZ/.herramientas/daisyui/daisyui.mjs" ]; then
  echo "construir: faltan las herramientas; ejecuta antes bash scripts/construir-estilos.sh" >&2
  exit 1
fi

node "$AQUI/fuente/construir.mjs"
"$TW" -i "$AQUI/css/entrada.css" -o "$AQUI/css/estilos.css" --minify
