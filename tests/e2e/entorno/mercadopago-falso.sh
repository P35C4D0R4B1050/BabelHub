#!/usr/bin/env bash
# Genera (fuera del repositorio) el archivo de entorno ADICIONAL para correr el host de la tienda con la pasarela `mercadopago` y credenciales INVENTADAS con la forma correcta,
# solo para los recorridos E2E de `pagos/pago-mercadopago.spec.ts` (ecommerce-pagos T66). Nada de aquí es una credencial real ni sirve contra Mercado Pago: la llave pública es `APP_USR-`
# más un UUID al azar y el Access Token es `APP_USR-<dígitos>-<mmddhh>-<32 hex>-<dígitos>` al azar; el ambiente es `pruebas` (solo se acepta en Development y Test).
# Uso:  E2E_ENV_ADICIONAL=<archivo> bash tests/e2e/entorno/mercadopago-falso.sh
#       E2E_ENV_ADICIONAL=<archivo> E2E_TLS=1 bash tests/e2e/entorno/arrancar-host.sh ecommerce      # arrancar-host.sh lee el archivo después del principal y pisa la pasarela
#       E2E_PASARELA=mercadopago npx playwright test pagos/pago-mercadopago ...
# Nunca pidas ni pegues credenciales reales aquí: el archivo se sobrescribe en cada corrida.
set -euo pipefail

archivo="${E2E_ENV_ADICIONAL:-${LOCALAPPDATA:-$HOME}/babelhub-e2e/mercadopago-falso.env}"
mkdir -p "$(dirname "$archivo")"
hex() { head -c 64 /dev/urandom | od -An -tx1 | tr -d ' \n' | head -c "$1"; }
digitos() { head -c 64 /dev/urandom | od -An -tu1 | tr -s ' ' '\n' | awk 'NF { printf "%d", $1 % 10 }' | head -c "$1"; }
uuid="$(hex 8)-$(hex 4)-$(hex 4)-$(hex 4)-$(hex 12)"

{
  echo "BABELHUB__Pagos__Pasarela='mercadopago'"
  echo "BABELHUB__Pagos__Ambiente='pruebas'"
  echo "BABELHUB__Pagos__LlavePublica='APP_USR-$uuid'"
  echo "BABELHUB__Pagos__LlavePrivada='APP_USR-$(digitos 16)-$(date +%m%d%H)-$(hex 32)-$(digitos 9)'"
} > "$archivo"
echo "credenciales FALSAS de Mercado Pago escritas en $archivo (llave pública con forma APP_USR-<uuid>; nada real)"
