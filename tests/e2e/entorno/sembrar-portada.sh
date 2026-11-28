#!/usr/bin/env bash
# Siembra el catálogo FICTICIO de la medición de la portada (`web-muestrario-de-portada` T05): 200 obras con portada real en un almacén S3 local (rustfs) y en la base del E-commerce.
# REEMPLAZA TODO EL CATÁLOGO del entorno: úsalo en un entorno propio (E2E_PROYECTO y E2E_ENV_FILE), nunca sobre datos que otro recorrido esté usando.
# El archivo de entorno debe apuntar el almacén del catálogo a este S3 local: BABELHUB__Almacen__Catalogo__Endpoint='http://localhost:<E2E_PUERTO_S3>'.
# Uso: E2E_PROYECTO=bhmue E2E_ENV_FILE=<archivo> bash tests/e2e/entorno/sembrar-portada.sh --reemplazar-catalogo [obras]
set -euo pipefail
cd "$(dirname "$0")/../../.."

[ "${1:-}" = "--reemplazar-catalogo" ] || { echo "uso: $0 --reemplazar-catalogo [obras] (borra el catálogo del entorno)" >&2; exit 2; }
obras="${2:-200}"
proyecto="${E2E_PROYECTO:?Define E2E_PROYECTO: el proyecto de Compose de un entorno propio}"
archivo="${E2E_ENV_FILE:?Define E2E_ENV_FILE: el archivo de entorno de ese proyecto}"
puerto="${E2E_PUERTO_S3:-9490}"
set -a; source "$archivo"; set +a

almacen="${proyecto}-s3"
if [ -z "$(docker ps -q -f "name=^${almacen}$")" ]; then
  docker run -d --name "$almacen" -p "127.0.0.1:${puerto}:9000" \
    -e RUSTFS_ACCESS_KEY="$BABELHUB__Almacen__Catalogo__ClaveDeAcceso" -e RUSTFS_SECRET_KEY="$BABELHUB__Almacen__Catalogo__ClaveSecreta" rustfs/rustfs:latest >/dev/null
fi

temporal="$(mktemp -d)"
trap 'rm -rf "$temporal"' EXIT
# En Git Bash la ruta del volumen se pasa en formato de Windows y sin conversión automática.
origen="$(command -v cygpath >/dev/null 2>&1 && cygpath -w "$temporal" || echo "$temporal")"
s3() {
  MSYS_NO_PATHCONV=1 docker run --rm --network "container:$almacen" -v "$origen:/datos" \
    -e AWS_ACCESS_KEY_ID="$BABELHUB__Almacen__Catalogo__ClaveDeAcceso" -e AWS_SECRET_ACCESS_KEY="$BABELHUB__Almacen__Catalogo__ClaveSecreta" -e AWS_DEFAULT_REGION=us-east-1 \
    amazon/aws-cli --endpoint-url http://localhost:9000 "$@"
}

for intento in $(seq 1 20); do
  s3 s3api list-buckets >/dev/null 2>&1 && break
  sleep 1
done
s3 s3api head-bucket --bucket portadas >/dev/null 2>&1 || s3 s3 mb s3://portadas >/dev/null

(cd tests/e2e && node entorno/sembrar-portada.mjs "$origen" "$obras")
s3 s3 cp /datos/portadas s3://portadas/ --recursive --content-type image/jpeg --only-show-errors
docker compose -p "$proyecto" -f infra/docker-compose.local.yml --env-file "$archivo" exec -T postgres psql -v ON_ERROR_STOP=1 -q -U "$POSTGRES_ADMIN_USER" -d ecommerce < "$temporal/catalogo.sql"
echo "portada sembrada: $obras obras en el proyecto $proyecto y sus portadas en $almacen (puerto $puerto)"
