#!/usr/bin/env bash
# Arranca delante del host local el borde REAL (infra/nginx/nginx.conf), con su compresión, para medir la portada como se sirve. Solo para medir en local.
# Cambia únicamente lo que el equipo no tiene: los servidores de destino apuntan al host local y se confía en CF-Connecting-IP venga de donde venga (en producción, solo de cloudflared).
# La tienda debe escuchar en http://0.0.0.0:<DESTINO> y permitir el host «localhost».
# Uso: E2E_PROYECTO=<proyecto> bash tests/e2e/entorno/arrancar-borde.sh [puerto del borde, 8091] [destino, 8090]
set -euo pipefail
cd "$(dirname "$0")/../../.."
proyecto="${E2E_PROYECTO:?Define E2E_PROYECTO: el proyecto de Compose de un entorno propio}"
puerto="${1:-8091}"
destino="${2:-8090}"
borde="${proyecto}-borde"

# La dirección IPv4 del equipo vista desde Docker: por nombre también se ofrece una IPv6 sin ruta, y un fallo suelto de conexión no debe sacar de servicio al único destino (max_fails=0).
equipo="$(docker run --rm --add-host host.docker.internal:host-gateway nginx:1.27-alpine getent ahostsv4 host.docker.internal | awk 'NR==1 {print $1}')"
[ -n "$equipo" ] || { echo "no se pudo resolver el equipo desde Docker" >&2; exit 1; }

temporal="$(mktemp -d)"
sed -e "s/server ecommerce:8080 resolve;/server ${equipo}:${destino} max_fails=0;/" \
  -e "s/server ecommerce-gestion:8081;/server ${equipo}:${destino} max_fails=0;/" \
  -e 's/set_real_ip_from 10\.213\.10\.2;/set_real_ip_from 0.0.0.0\/0;/' \
  -e 's|10\.213\.10\.2/32 1;|0.0.0.0/0 1;|' infra/nginx/nginx.conf > "$temporal/nginx.conf"
chmod 0644 "$temporal/nginx.conf"
archivo="$(command -v cygpath >/dev/null 2>&1 && cygpath -m "$temporal/nginx.conf" || echo "$temporal/nginx.conf")"

docker rm -f "$borde" >/dev/null 2>&1 || true
MSYS_NO_PATHCONV=1 docker run -d --name "$borde" -p "127.0.0.1:${puerto}:8080" -v "$archivo:/etc/nginx/nginx.conf:ro" nginx:1.27-alpine >/dev/null
echo "borde real en http://localhost:${puerto} -> host local:${destino} (contenedor ${borde}; docker rm -f ${borde} para quitarlo)"
