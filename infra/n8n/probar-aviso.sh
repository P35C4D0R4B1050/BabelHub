#!/usr/bin/env bash
# Prueba de humo del flujo de avisos con un número de PRUEBA propio (transversal-notificaciones S1; paso 2 de infra/n8n/README.md).
# Firma y envía a n8n, igual que el servicio, un aviso `pedido-estado` con datos de ejemplo y muestra la respuesta de n8n:
#   200 {"estado":"aceptado","duplicado":false}  -> n8n aceptó y mandó el mensaje a Evolution (debe llegar el WhatsApp);
#   401 rechazado -> la clave no coincide con la del servicio; 400 rechazado -> el cuerpo no cumple el catálogo.
# Se ejecuta EN LA VM-VENTAS (n8n solo escucha en 127.0.0.1). La clave se lee de n8n.env y no se imprime; el número se pide por teclado (no queda en el historial).
# El aviso es de ejemplo: el estado de entrega que n8n envía después al E-commerce no corresponde a ningún aviso real (ese 404 es esperado).
# Uso: BABELHUB_SECRETOS=/ruta/a/ventas infra/n8n/probar-aviso.sh
set -euo pipefail

n8n_env="${BABELHUB_SECRETOS:?Falta BABELHUB_SECRETOS (la carpeta con n8n.env)}/n8n.env"
[[ -r "$n8n_env" ]] || { echo "No se puede leer $n8n_env" >&2; exit 1; }
clave="$(grep -E '^BABELHUB_FIRMA_DE_AVISOS=' "$n8n_env" | head -n 1 | cut -d= -f2- | tr -d '"')"
[[ ${#clave} -ge 32 ]] || { echo "BABELHUB_FIRMA_DE_AVISOS falta o es muy corta en n8n.env" >&2; exit 1; }

read -r -p "Tu número de prueba con código de país (por ejemplo +51987654321): " numero
[[ "$numero" =~ ^\+[1-9][0-9]{7,14}$ ]] || { echo "Formato no válido: usa +, el código de país y solo dígitos." >&2; exit 1; }

ruta="/webhook/babelhub-avisos"
url="${N8N_URL:-http://127.0.0.1:5678}$ruta"
h="$(openssl rand -hex 16)"
aviso_id="${h:0:8}-${h:8:4}-4${h:13:3}-8${h:17:3}-${h:20:12}"
marca="$(date +%s)"
cuerpo="{\"avisoId\":\"$aviso_id\",\"plantilla\":\"pedido-estado\",\"version\":1,\"campos\":{\"numeroDePedido\":\"PRUEBA-1\",\"estado\":\"en preparacion\"},\"numero\":\"$numero\"}"
# La clave pasa un instante por la línea de órdenes de openssl (visible con `ps` para quien tenga sesión en la VM, que es solo el administrador); el número va por la entrada estándar de curl.
firma="$(printf '%s' "$marca.POST.$ruta.$cuerpo" | openssl dgst -sha256 -hmac "$clave" -r | cut -d' ' -f1)"

# printf (y no <<<) para que el cuerpo salga byte por byte como se firmó, sin salto de línea final.
codigo="$(printf '%s' "$cuerpo" | curl -sS -m 20 -w '
%{http_code}' -X POST "$url" -H 'Content-Type: application/json'   -H "X-Babelhub-Marca: $marca" -H "X-Babelhub-Firma: $firma" --data-binary @-)"
echo "$codigo"
if [[ "$codigo" == *$'
200' ]]; then echo "Aviso de prueba $aviso_id aceptado por n8n. Revisa tu WhatsApp (puede tardar unos segundos)."; else echo "n8n no aceptó el aviso (ver arriba)." >&2; exit 1; fi
