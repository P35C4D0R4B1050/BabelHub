#!/usr/bin/env bash
# Ensayo de restauración de respaldos (spike T01; PLA-10, PLA-17, AC-PLA-10; D12, D25, D28): baja de Cloudflare R2 la copia diaria cifrada del clúster
# y el archivo de cambios (WAL) que le sigue, los descifra con la copia fuera de línea de la clave de `age`, restaura todo en un PostgreSQL
# DESECHABLE (un contenedor sin red, o el PostgreSQL local del equipo de ensayo), comprueba la integridad, mide el RPO y el RTO y lo destruye.
# NUNCA toca la base viva ni las VMs: solo LEE de R2 con la credencial de `respaldos-lector` y no sube nada. Procedimiento paso a paso, qué hace
# la persona con sus claves y qué se registra: docs/07-proceso-de-desarrollo/08-guia-primer-despliegue.md, §15.4 (spike T01).
#
#   scripts/ensayo-de-restauracion.sh --trabajo <carpeta-nueva> --volumen-cifrado (--copia <AAAA-MM-DD/nombre> | --ultima) [opciones] < clave-privada
#
# Obligatorias
#   --trabajo <carpeta>      carpeta NUEVA (o vacía) donde se descarga y se descifra: lleva datos en claro, así que debe estar en un volumen
#                            cifrado o en memoria (tmpfs); se destruye al terminar. Nunca tu carpeta personal ni una nube sincronizada.
#   --volumen-cifrado        declaras que --trabajo está en un volumen cifrado (LUKS, BitLocker, ecryptfs…) o en memoria. Con tmpfs no hace falta.
#   --copia <nombre>         la copia del clúster, por el nombre que anotaste en la comprobación diaria (guía §14): «AAAA-MM-DD/HHMMSS-<suma>.tar.zst.age».
#                            Es lo correcto para una restauración real: quien tenga la credencial de la VM de datos puede subir copias falsas.
#   --ultima                 en el ensayo, elige la copia del clúster más reciente de respaldos-diarios (y avisa); no se combina con --copia.
# Opciones
#   --lector <archivo>       archivo con las variables RCLONE_CONFIG_LECTOR_* de respaldos-lector, permisos 600
#                            (por defecto ~/.config/babelhub/r2-lector.env, el mismo de la comprobación diaria).
#   --clave <archivo>        lee la clave privada de ese archivo (permisos 600) en vez de la entrada estándar. Nunca va como argumento.
#   --custodia <archivo>     custodia con el destinatario público registrado (por defecto infra/respaldos/custodia.md).
#   --motor docker|local     docker (por defecto): contenedor desechable sin red. local: el PostgreSQL del equipo (pg_ctl, psql); solo como el
#                            usuario «postgres» del sistema: para una VM o una distro de ensayo con PostgreSQL y las pruebas del repositorio.
#   --imagen <referencia>    imagen de PostgreSQL de infra/postgres, la misma publicada (por digest). Por defecto, $IMAGEN_POSTGRES.
#   --plataforma <p>         linux/arm64 (por defecto, D12: la copia viene de una VM ARM; en un equipo x86 corre emulada y es lenta),
#                            linux/amd64 o nativa (sin --platform).
#   --sin-wal                restaura solo la copia (vía B): el instante del respaldo; mide el peor caso de PLA-10 (24 h).
#   --hasta <segmento>       prepara el archivo de cambios solo hasta ese segmento (24 caracteres hexadecimales): el RPO no se evalúa.
#   --comparar <carpeta>     carpeta con ecommerce.txt e inventario.txt: la salida de infra/respaldos/ensayo-comprobaciones.sql corrida por ti (solo
#                            lectura) sobre la base viva; el informe lista las diferencias de huella y de filas.
#   --informe <carpeta>      dónde se escriben el informe local (con el nombre de la copia) y la constancia para versionar (solo contadores).
#                            Por defecto progress/ensayos/local (fuera del repositorio por .gitignore).
#   --limite <segundos>      tiempo máximo de la recuperación (por defecto 14400, 4 h).
#   --conservar              no destruye lo restaurado al terminar (queda el contenedor y su volumen, o la carpeta de trabajo): úsalo solo para
#                            investigar y destrúyelo después.
#   -h, --ayuda
#
# La clave privada entra por la entrada estándar (o --clave) y solo vive en una variable de este proceso: no se exporta, no se imprime y no llega al
# contenedor. Las credenciales de R2 solo salen del archivo --lector. Se niega a correr si detecta un agente o una integración continua
# (CLAUDECODE, CODEX_SANDBOX, CI…): se ejecuta en tu propia terminal.
#
# Códigos: 0 converge (con o sin avisos), 1 no converge o falló un paso, 2 uso o entorno inválidos, 3 la clave no corresponde a la custodia.
set -uo pipefail

RAIZ="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
RCLONE="${RCLONE:-rclone}"
DOCKER="${DOCKER:-docker}"
SQL="$RAIZ/infra/respaldos/ensayo-comprobaciones.sql"
CONTENEDOR_DIARIOS=respaldos-diarios
CONTENEDOR_WAL=respaldos-wal
RPO_MAXIMO=900      # PLA-10: 15 minutos con el archivo de cambios completo
RPO_SIN_WAL=86400   # PLA-10: 24 horas si solo está la copia diaria
RTO_MAXIMO=14400    # PLA-10: 4 horas
TABLAS_CLAVE_ECOMMERCE="pedidos.pedidos pedidos.lineas_de_pedido pedidos.anulaciones pagos.intenciones pagos.intentos"
TABLAS_CLAVE_INVENTARIO="reservas.reservas fuentes.stock ajustes.ajustes traslados.traslados"
BASES="ecommerce inventario"

TRABAJO="" COPIA="" ULTIMA=0 CIFRADO=0 CONSERVAR=0 SIN_WAL=0 HASTA="" COMPARAR="" LIMITE=14400
LECTOR="${XDG_CONFIG_HOME:-${HOME:-/tmp}/.config}/babelhub/r2-lector.env"
CLAVE_ARCHIVO="" CUSTODIA="$RAIZ/infra/respaldos/custodia.md" MOTOR=docker IMAGEN="${IMAGEN_POSTGRES:-}" PLATAFORMA=linux/arm64
INFORME="$RAIZ/progress/ensayos/local"

uso() { sed -n '2,/^set -uo pipefail/p' "${BASH_SOURCE[0]}" | sed '$d' | sed 's/^# \{0,1\}//' >&2; exit 2; }
morir() { local codigo="$1"; shift; echo "Error: $*" >&2; exit "$codigo"; }

while [[ $# -gt 0 ]]; do
  case "$1" in
    --trabajo) [[ $# -ge 2 ]] || uso; TRABAJO="$2"; shift 2 ;;
    --copia) [[ $# -ge 2 ]] || uso; COPIA="$2"; shift 2 ;;
    --ultima) ULTIMA=1; shift ;;
    --volumen-cifrado) CIFRADO=1; shift ;;
    --lector) [[ $# -ge 2 ]] || uso; LECTOR="$2"; shift 2 ;;
    --clave) [[ $# -ge 2 ]] || uso; CLAVE_ARCHIVO="$2"; shift 2 ;;
    --custodia) [[ $# -ge 2 ]] || uso; CUSTODIA="$2"; shift 2 ;;
    --motor) [[ $# -ge 2 && "$2" =~ ^(docker|local)$ ]] || uso; MOTOR="$2"; shift 2 ;;
    --imagen) [[ $# -ge 2 ]] || uso; IMAGEN="$2"; shift 2 ;;
    --plataforma) [[ $# -ge 2 && "$2" =~ ^(linux/arm64|linux/amd64|nativa)$ ]] || uso; PLATAFORMA="$2"; shift 2 ;;
    --sin-wal) SIN_WAL=1; shift ;;
    --hasta) [[ $# -ge 2 && "$2" =~ ^[0-9A-F]{24}$ ]] || uso; HASTA="$2"; shift 2 ;;
    --comparar) [[ $# -ge 2 ]] || uso; COMPARAR="$2"; shift 2 ;;
    --informe) [[ $# -ge 2 ]] || uso; INFORME="$2"; shift 2 ;;
    --limite) [[ $# -ge 2 && "$2" =~ ^[1-9][0-9]{1,6}$ ]] || uso; LIMITE="$2"; shift 2 ;;
    --conservar) CONSERVAR=1; shift ;;
    -h | --ayuda) uso ;;
    *) if [[ "$1" == *AGE-SECRET-KEY-* ]]; then echo "Argumento desconocido (parece una clave privada: no se repite; la clave entra por la entrada estándar)" >&2; else echo "Argumento desconocido «${1:0:30}» (la clave y las credenciales nunca se pasan como argumento)" >&2; fi; uso ;;
  esac
done

# ---------- 0. Antes de tocar nada ----------

for variable in CLAUDECODE CLAUDE_CODE_ENTRYPOINT CODEX_SANDBOX CURSOR_AGENT GEMINI_CLI CI GITHUB_ACTIONS; do
  [[ -z "${!variable:-}" ]] || morir 2 "hay un agente o una integración continua en este entorno ($variable): la clave y las credenciales no se usan aquí. Ejecútalo en tu propia terminal"
done
[[ -n "$TRABAJO" ]] || uso
[[ -n "$COPIA" || $ULTIMA -eq 1 ]] || morir 2 "indica la copia: --copia <nombre anotado> (lo correcto) o --ultima (solo para el ensayo)"
[[ -z "$COPIA" || $ULTIMA -eq 0 ]] || morir 2 "--copia y --ultima no se combinan"
[[ $- != *x* ]] || morir 2 "no se corre con trazado (bash -x): imprimiría la clave"
# Con el motor docker lo restaurado vive en el almacenamiento de Docker, no en --trabajo: ahí tampoco vale tmpfs; el volumen cifrado debe cubrirlo.
[[ $CIFRADO -eq 1 || ( "$MOTOR" == local && "$(stat -f -c %T "$(dirname "$TRABAJO")" 2>/dev/null)" =~ ^(tmpfs|ramfs)$ ) ]] \
  || morir 2 "--trabajo lleva datos en claro: ponlo en un volumen cifrado (con --motor local también vale tmpfs) y confírmalo con --volumen-cifrado; con Docker el cifrado debe cubrir también su almacenamiento"
if [[ "$MOTOR" == docker ]]; then
  [[ -z "${DOCKER_HOST:-}" && "$("$DOCKER" context show 2>/dev/null </dev/null)" =~ ^(default|desktop-linux|)$ ]] \
    || morir 2 "Docker apunta a un servidor remoto o a un contexto no local (DOCKER_HOST o «docker context»): los datos en claro viajarían a otro equipo"
  [[ "$IMAGEN" =~ @sha256:[0-9a-f]{64}$ ]] || morir 2 "la imagen debe ir por digest (…@sha256:<64 hex>), la misma publicada"
fi
case "$INFORME" in
  "$RAIZ/progress/ensayos/local" | "$RAIZ/progress/ensayos/local/"*) ;;
  "$RAIZ"/*) morir 2 "--informe dentro del repositorio solo en progress/ensayos/local (el informe lleva el nombre de la copia)" ;;
esac
[[ $SIN_WAL -eq 0 || -z "$HASTA" ]] || morir 2 "--hasta no se combina con --sin-wal"
[[ -z "$COPIA" || "$COPIA" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}/[0-9]{6}-[0-9a-f]{64}\.tar\.zst\.age$ ]] \
  || morir 2 "el nombre de la copia debe ser «AAAA-MM-DD/HHMMSS-<suma>.tar.zst.age» (y no la de la configuración, «-config-»)"
[[ -f "$SQL" ]] || morir 2 "no existe $SQL"
[[ -f "$CUSTODIA" ]] || morir 2 "no existe la custodia $CUSTODIA"
[[ -z "$COMPARAR" || ( -f "$COMPARAR/ecommerce.txt" && -f "$COMPARAR/inventario.txt" ) ]] || morir 2 "--comparar necesita ecommerce.txt e inventario.txt en la carpeta"
if [[ -e "$TRABAJO" ]] && [[ -n "$(ls -A "$TRABAJO" 2>/dev/null)" ]]; then
  morir 2 "$TRABAJO ya existe y no está vacía: el ensayo solo escribe en una carpeta nueva"
fi

herramientas=("$RCLONE" age age-keygen zstd tar sha256sum awk sed)
if [[ "$MOTOR" == docker ]]; then
  herramientas+=("$DOCKER")
  [[ -n "$IMAGEN" ]] || morir 2 "falta la imagen de PostgreSQL: --imagen <referencia por digest> o la variable IMAGEN_POSTGRES"
else
  herramientas+=(pg_ctl psql)
  [[ "$(id -un)" == postgres ]] || morir 2 "--motor local solo corre como el usuario «postgres» del sistema (el control de acceso del clúster restaurado es por «peer»)"
fi
for herramienta in "${herramientas[@]}"; do
  command -v "$herramienta" >/dev/null || morir 2 "falta $herramienta en este equipo"
done
# Sin tuberías con cierre temprano (`| head | grep -q`): con «pipefail» fallan al azar bajo carga (SIGPIPE al productor) y un guardia así se cae solo.
version_de_tar="$(tar --version 2>/dev/null)"
[[ "${version_de_tar%%$'\n'*}" == *'GNU tar'* ]] || morir 2 "se necesita GNU tar"
if [[ "$MOTOR" == docker ]]; then
  "$DOCKER" info >/dev/null 2>&1 </dev/null || morir 2 "Docker no responde (¿está iniciado?)"
fi

# Las credenciales de respaldos-lector: solo las variables RCLONE_CONFIG_LECTOR_* de un archivo con permisos 600. Lo que no encaja no se muestra
# (podría ser un secreto).
[[ -f "$LECTOR" ]] || morir 2 "no existe $LECTOR (las variables RCLONE_CONFIG_LECTOR_* de respaldos-lector, guía §14 paso 4)"
[[ "$(stat -c %a "$LECTOR" 2>/dev/null)" =~ ^[0-7]00$ ]] || morir 2 "los permisos de $LECTOR deben ser 600 (en WSL, fuera de /mnt/c)"
while IFS= read -r linea || [[ -n "$linea" ]]; do
  linea="${linea%$'\r'}"
  [[ -z "${linea//[[:space:]]/}" || "$linea" == \#* ]] && continue
  [[ "$linea" =~ ^(export[[:space:]]+)?(RCLONE_CONFIG_LECTOR_[A-Z_]+)=(.*)$ ]] || morir 2 "una línea de $LECTOR no es una variable RCLONE_CONFIG_LECTOR_* (no se muestra su contenido)"
  valor="${BASH_REMATCH[3]}"
  valor="${valor#\"}"; valor="${valor%\"}"; valor="${valor#\'}"; valor="${valor%\'}"
  export "${BASH_REMATCH[2]}=$valor"
done <"$LECTOR"
unset valor linea
for variable in RCLONE_CONFIG_LECTOR_TYPE RCLONE_CONFIG_LECTOR_ACCESS_KEY_ID RCLONE_CONFIG_LECTOR_SECRET_ACCESS_KEY; do
  [[ -n "${!variable:-}" ]] || morir 2 "falta $variable en $LECTOR"
done

# La clave privada: entrada estándar o archivo; solo en una variable no exportada.
if [[ -n "$CLAVE_ARCHIVO" ]]; then
  [[ -f "$CLAVE_ARCHIVO" && "$(stat -c %a "$CLAVE_ARCHIVO" 2>/dev/null)" =~ ^[46]00$ ]] || morir 2 "--clave debe ser un archivo con permisos 600 (o 400)"
  identidad="$(<"$CLAVE_ARCHIVO")"
else
  [[ ! -t 0 ]] || morir 2 "la clave privada entra por la entrada estándar (por ejemplo, < /ruta/al/dispositivo/clave-respaldos.txt), no se teclea aquí"
  identidad="$(cat)"
fi
[[ "$identidad" =~ AGE-SECRET-KEY-[0-9A-Z]{10,} ]] || morir 2 "lo que llegó como clave no es una clave privada de age"
# (`env | grep -q … && morir` con «pipefail» fallaba ABIERTO si `grep -q` cerraba la tubería antes de que `env` terminara: se captura el entorno.)
entorno_actual="$(env)"
[[ "$entorno_actual" != *'AGE-SECRET-KEY-'* ]] || morir 2 "hay una clave privada de age en el entorno: no se continúa"
unset entorno_actual
printf '%s\n' "$identidad" | bash "$RAIZ/scripts/descifrar-respaldo.sh" --comprobar-clave --custodia "$CUSTODIA"
codigo=$?
if [[ $codigo -ne 0 ]]; then
  [[ $codigo -eq 3 ]] && exit 3
  exit "$codigo"
fi

# ---------- Preparación del terreno, destrucción y medición ----------

umask 077
mkdir -p "$TRABAJO" && chmod 700 "$TRABAJO" || morir 2 "no se pudo crear $TRABAJO"
TRABAJO="$(cd "$TRABAJO" && pwd)"
mkdir -p "$INFORME" || morir 2 "no se pudo crear $INFORME"
SUFIJO="$$-$(date -u +%s)"
VOLUMEN="bh-ensayo-$SUFIJO"
CONT="$VOLUMEN"
MOTOR_ARRANCADO=0
TERMINADO=0

limpiar() {
  local estado=$?
  if [[ $CONSERVAR -eq 1 && $TERMINADO -eq 1 ]]; then
    echo >&2
    echo "Se conserva lo restaurado (--conservar). Destrúyelo al terminar: $( [[ "$MOTOR" == docker ]] && echo "docker rm -f $CONT && docker volume rm $VOLUMEN; " )rm -rf $TRABAJO" >&2
    return
  fi
  if [[ "$MOTOR" == docker ]]; then
    "$DOCKER" rm -f "$CONT" >/dev/null 2>&1 </dev/null
    "$DOCKER" volume rm -f "$VOLUMEN" >/dev/null 2>&1 </dev/null
  elif [[ $MOTOR_ARRANCADO -eq 1 ]]; then
    pg_ctl -D "$TRABAJO/restaurada" -m immediate -w stop >/dev/null 2>&1
  fi
  rm -rf "$TRABAJO/copia" "$TRABAJO/objetos" "$TRABAJO/restaurada" "$TRABAJO/cambios" "$TRABAJO/socket" "$TRABAJO/pg.log" "$TRABAJO/lista-wal" 2>/dev/null
  rmdir "$TRABAJO" 2>/dev/null
  identidad=""
  return $estado
}
trap limpiar EXIT
trap 'echo "Interrumpido: se destruye lo restaurado." >&2; exit 1' INT TERM

declare -A DURACION=()
ORDEN=()
FASE="" FASE_INICIO=0
INICIO_TOTAL=$(date +%s)
cerrar_fase() {
  [[ -n "$FASE" ]] || return 0
  DURACION[$FASE]=$(($(date +%s) - FASE_INICIO))
  echo "    ($FASE: ${DURACION[$FASE]} s)"
}
fase() { # fase <nombre-corto> <texto>
  cerrar_fase
  FASE="$1"
  FASE_INICIO=$(date +%s)
  ORDEN+=("$1")
  echo
  echo "==> $2"
}
tam() { awk -v bytes="$1" 'BEGIN { printf "%.1f MiB", bytes / 1048576 }'; }

AVISOS=()
FALLAS=()
aviso() { AVISOS+=("$*"); echo "AVISO: $*" >&2; }
falla() { FALLAS+=("$*"); echo "FALLA: $*" >&2; }

rcl() { "$RCLONE" "$@" --retries 3 --low-level-retries 3 --contimeout 20s --timeout 120s --quiet; }

# Una orden SQL en el clúster restaurado (por el socket local, como el usuario postgres). `sql_archivo` manda el archivo SQL por la entrada estándar;
# `sql` no lee la del script (docker exec -i la consumiría).
psql_del_motor() {
  local base="$1"
  shift
  if [[ "$MOTOR" == docker ]]; then
    "$DOCKER" exec -i -u postgres "$CONT" psql -X -q -At -F'|' -v ON_ERROR_STOP=1 -d "$base" "$@"
  else
    psql -X -q -At -F'|' -v ON_ERROR_STOP=1 -h "$TRABAJO/socket" -U postgres -d "$base" "$@"
  fi
}
sql() { psql_del_motor "$@" </dev/null; }
sql_archivo() { psql_del_motor "$1" -f - <"$SQL"; }
registro_del_motor() {
  if [[ "$MOTOR" == docker ]]; then "$DOCKER" logs "$CONT" 2>&1 </dev/null; else cat "$TRABAJO/pg.log" 2>/dev/null; fi
}

# ---------- 1. Elegir la copia ----------

fase listar "1/6 Elegir la copia del clúster en R2 (solo lectura)"
listado="$(rcl lsf -R --files-only "lector:$CONTENEDOR_DIARIOS")" || morir 1 "no se pudo listar $CONTENEDOR_DIARIOS (¿credenciales de respaldos-lector, red?)"
patron_copia='^[0-9]{4}-[0-9]{2}-[0-9]{2}/[0-9]{6}-[0-9a-f]{64}\.tar\.zst\.age$'
candidatas="$(printf '%s\n' "$listado" | grep -E "$patron_copia" | sort)"
if [[ $ULTIMA -eq 1 ]]; then
  COPIA="$(printf '%s\n' "$candidatas" | tail -n 1)"
  [[ -n "$COPIA" ]] || morir 1 "no hay ninguna copia del clúster en $CONTENEDOR_DIARIOS"
  del_dia="$(printf '%s\n' "$candidatas" | grep -c "^${COPIA%%/*}/")"
  echo "    Se elige la más reciente (${COPIA%%/*}, hay $del_dia del día). En una restauración real se elige por el nombre anotado, no «la más reciente»."
  [[ "$del_dia" -le 1 ]] || aviso "hay $del_dia copias del clúster el ${COPIA%%/*} (respaldos bajo demanda o copias ajenas): compara la elegida con tu hoja de anotaciones"
else
  printf '%s\n' "$candidatas" | grep -Fxq "$COPIA" || morir 1 "la copia indicada no está en $CONTENEDOR_DIARIOS (¿venció su retención de 7 días?)"
fi
NOMBRE_COPIA="${COPIA#*/}"
DIA_COPIA="${COPIA%%/*}"
HORA_COPIA="${NOMBRE_COPIA:0:2}:${NOMBRE_COPIA:2:2}:${NOMBRE_COPIA:4:2}"
SUMA_COPIA="${NOMBRE_COPIA:7:64}"
echo "    Copia del $DIA_COPIA a las $HORA_COPIA UTC."

# ---------- 2. Descargar y comprobar la suma ----------

fase descargar "2/6 Descargar la copia y comprobar que coincide con la suma de su nombre"
mkdir -p "$TRABAJO/copia"
rcl copyto "lector:$CONTENEDOR_DIARIOS/$COPIA" "$TRABAJO/copia/$NOMBRE_COPIA" || morir 1 "no se pudo descargar la copia"
BYTES_COPIA="$(wc -c <"$TRABAJO/copia/$NOMBRE_COPIA" | tr -d ' ')"
[[ "$(sha256sum "$TRABAJO/copia/$NOMBRE_COPIA" | cut -d' ' -f1)" == "$SUMA_COPIA" ]] \
  || morir 1 "la copia descargada NO coincide con la suma de su nombre (dañada o alterada): no se continúa"
echo "    $(tam "$BYTES_COPIA") cifrados; la suma coincide."

# ---------- 3. Descifrar y extraer ----------

fase descifrar "3/6 Descifrar con la copia fuera de línea de la clave y extraer con seguridad"
printf '%s\n' "$identidad" | bash "$RAIZ/scripts/descifrar-respaldo.sh" --entrada "$TRABAJO/copia/$NOMBRE_COPIA" --custodia "$CUSTODIA" \
  | bash "$RAIZ/scripts/extraer-respaldo.sh" --destino "$TRABAJO/restaurada"
codigos=("${PIPESTATUS[@]}")
[[ ${codigos[1]} -ne 3 ]] || exit 3
[[ ${codigos[1]} -eq 0 && ${codigos[2]} -eq 0 ]] || morir 1 "no se pudo descifrar o extraer la copia (descifrado ${codigos[1]}, extracción ${codigos[2]})"
rm -rf "$TRABAJO/copia"
ETIQUETA="$TRABAJO/restaurada/backup_label"
DESDE="$(sed -n 's/^START WAL LOCATION: [^ ]* (file \([0-9A-F]\{24\}\))$/\1/p' "$ETIQUETA" 2>/dev/null | head -n 1)"
INICIO_COPIA="$(sed -n 's/^START TIME: \(.*\)$/\1/p' "$ETIQUETA" 2>/dev/null | head -n 1)"
VERSION_PG="$(head -n 1 "$TRABAJO/restaurada/PG_VERSION" 2>/dev/null)"
# Lo que sale de la copia no se confía: se valida antes de usarlo en SQL o en la constancia.
[[ "$INICIO_COPIA" =~ ^[0-9A-Za-z\ :.+-]+$ && "$VERSION_PG" =~ ^[0-9]+(\.[0-9]+)?$ ]] || morir 1 "el backup_label o PG_VERSION de la copia traen valores inesperados: no se continúa"
rm -f "$TRABAJO/restaurada/tablespace_map"   # crearía enlaces simbólicos absolutos al arrancar
[[ -n "$DESDE" && -n "$INICIO_COPIA" ]] || morir 1 "la copia no trae un backup_label válido (no es una copia base de pg_basebackup)"
LINEA="${DESDE:0:8}"
echo "    PostgreSQL $VERSION_PG; la copia pide el archivo de cambios desde el segmento $DESDE."

# ---------- 4. El archivo de cambios ----------

fase archivo-de-cambios "4/6 Bajar y preparar el archivo de cambios (WAL) desde $DESDE"
mkdir -p "$TRABAJO/objetos"
lista_wal="$(rcl lsf --files-only "lector:$CONTENEDOR_WAL")" || morir 1 "no se pudo listar $CONTENEDOR_WAL"
REFERENCIA=$(date +%s)   # el «instante del desastre» del ensayo: lo que la base viva archivó hasta aquí es lo recuperable
{
  if [[ $SIN_WAL -eq 0 ]]; then
    printf '%s\n' "$lista_wal" | grep -E '^[0-9A-F]{24}-[0-9a-f]{64}\.zst\.age$' \
      | awk -v linea="$LINEA" -v desde="$DESDE" -v hasta="$HASTA" 'substr($0, 1, 8) == linea && substr($0, 1, 24) >= desde && (hasta == "" || substr($0, 1, 24) <= hasta)'
  fi
  printf '%s\n' "$lista_wal" | grep -E '^[0-9A-F]{8}\.history-[0-9a-f]{64}\.zst\.age$'
} >"$TRABAJO/lista-wal"
OBJETOS_WAL="$(grep -c . "$TRABAJO/lista-wal")"
if [[ "$OBJETOS_WAL" -gt 0 ]]; then
  rcl copy "lector:$CONTENEDOR_WAL" "$TRABAJO/objetos" --files-from "$TRABAJO/lista-wal" --transfers 8 || morir 1 "no se pudo descargar el archivo de cambios"
fi
BYTES_WAL="$(cat "$TRABAJO/objetos"/* 2>/dev/null | wc -c | tr -d ' ')"
WAL_INCOMPLETO=0
if [[ $SIN_WAL -eq 1 ]]; then
  bash "$RAIZ/scripts/descifrar-wal.sh" --entrada "$TRABAJO/objetos" --destino "$TRABAJO/cambios" --desde "$DESDE" --sin-cambios || morir 1 "no se pudo preparar la carpeta de cambios vacía"
else
  printf '%s\n' "$identidad" | bash "$RAIZ/scripts/descifrar-wal.sh" --entrada "$TRABAJO/objetos" --destino "$TRABAJO/cambios" --desde "$DESDE" \
    ${HASTA:+--hasta "$HASTA"} --restaurada "$TRABAJO/restaurada" --custodia "$CUSTODIA"
  codigo=$?
  case "$codigo" in
    0) ;;
    4) WAL_INCOMPLETO=1; aviso "el archivo de cambios está incompleto o alterado desde un segmento: se recupera hasta el anterior (el RPO medido lo dirá)" ;;
    3) exit 3 ;;
    *) morir 1 "no se pudo preparar el archivo de cambios (código $codigo)" ;;
  esac
fi
rm -rf "$TRABAJO/objetos" "$TRABAJO/lista-wal"
mapfile -t SEGMENTOS < <(ls "$TRABAJO/cambios" 2>/dev/null | grep -E '^[0-9A-F]{24}$' | sort)
NUM_SEGMENTOS=${#SEGMENTOS[@]}
ULTIMO_SEGMENTO=""
[[ $NUM_SEGMENTOS -eq 0 ]] || ULTIMO_SEGMENTO="${SEGMENTOS[$((NUM_SEGMENTOS - 1))]}"
[[ $SIN_WAL -eq 1 || $NUM_SEGMENTOS -gt 0 ]] || morir 1 "no quedó ningún segmento preparado (el archivo de cambios no sirve desde $DESDE)"
echo "    $NUM_SEGMENTOS segmentos preparados$( [[ -n "$ULTIMO_SEGMENTO" ]] && echo ", hasta $ULTIMO_SEGMENTO" ), $(tam "$BYTES_WAL") cifrados descargados."

# ---------- 5. Arrancar la recuperación ----------

fase recuperar "5/6 Arrancar el PostgreSQL desechable y dejar que recupere"
if [[ "$MOTOR" == docker ]]; then RUTA_CAMBIOS=/ensayo/cambios; else RUTA_CAMBIOS="$TRABAJO/cambios"; fi
{
  echo "restore_command = 'cp $RUTA_CAMBIOS/%f %p'"
  echo "recovery_target_timeline = 'current'"
  if [[ $SIN_WAL -eq 1 ]]; then
    echo "recovery_target = 'immediate'"
    echo "recovery_target_action = 'promote'"
  fi
} >>"$TRABAJO/restaurada/postgresql.auto.conf"
: >"$TRABAJO/restaurada/recovery.signal"
# hot_standby=off: durante la recuperación no se admiten conexiones y PostgreSQL no compara max_connections y otros límites con los del servidor de
# origen (el postgresql.conf del respaldo se reemplazó por uno generado). Sin red, sin archivado y sin escribir fuera de la copia.
PARAMETROS=(-c hot_standby=off -c listen_addresses= -c archive_mode=off -c max_logical_replication_workers=0 -c log_min_messages=log)
# Ya no se lee de R2: las credenciales no llegan al clúster restaurado (con el motor local heredaría el entorno).
unset "${!RCLONE_CONFIG_LECTOR_@}"
if [[ "$MOTOR" == docker ]]; then
  PLATAFORMA_DOCKER=(); [[ "$PLATAFORMA" == nativa ]] || PLATAFORMA_DOCKER=(--platform "$PLATAFORMA")
  "$DOCKER" volume create "$VOLUMEN" >/dev/null </dev/null || morir 1 "no se pudo crear el volumen del ensayo"
  # Sin montar carpetas del equipo (las rutas de WSL, Linux y Windows no se traducen igual): la copia extraída y el archivo de cambios pasan por una
  # tubería al volumen de Docker, con el dueño y los permisos que exige PostgreSQL.
  tar -C "$TRABAJO" -cf - restaurada cambios \
    | "$DOCKER" run --rm -i "${PLATAFORMA_DOCKER[@]}" --user 0 --network none --entrypoint sh -v "$VOLUMEN:/ensayo" "$IMAGEN" \
        -c 'tar -xf - -C /ensayo && chown -R postgres:postgres /ensayo && chmod 700 /ensayo/restaurada'
  [[ ${PIPESTATUS[0]} -eq 0 && ${PIPESTATUS[1]} -eq 0 ]] || morir 1 "no se pudo copiar la copia extraída al volumen del ensayo"
  rm -rf "$TRABAJO/restaurada" "$TRABAJO/cambios"   # el claro ya solo vive en el volumen de Docker
  "$DOCKER" run -d --name "$CONT" "${PLATAFORMA_DOCKER[@]}" --user postgres --network none --read-only --tmpfs /tmp --tmpfs /run/postgresql \
    --cap-drop ALL --security-opt no-new-privileges:true --pids-limit 300 --entrypoint postgres \
    -v "$VOLUMEN:/ensayo" "$IMAGEN" -D /ensayo/restaurada "${PARAMETROS[@]}" >/dev/null </dev/null \
    || morir 1 "no se pudo arrancar el contenedor del ensayo"
else
  mkdir -p "$TRABAJO/socket"
  pg_ctl -D "$TRABAJO/restaurada" -o "${PARAMETROS[*]} -c unix_socket_directories=$TRABAJO/socket" -l "$TRABAJO/pg.log" -W start >/dev/null \
    || morir 1 "no se pudo arrancar PostgreSQL"
  MOTOR_ARRANCADO=1
fi
INICIO_RECUPERACION=$(date +%s)
LISTO=0
while (($(date +%s) - INICIO_RECUPERACION < LIMITE)); do
  if [[ "$MOTOR" == docker && "$("$DOCKER" inspect -f '{{.State.Running}}' "$CONT" 2>/dev/null </dev/null)" != true ]]; then break; fi
  if sql postgres -c 'SELECT 1' >/dev/null 2>&1; then LISTO=1; break; fi
  sleep 2
done
if [[ $LISTO -eq 0 ]]; then
  echo "--- últimas líneas del registro de PostgreSQL ---" >&2
  registro_del_motor | tail -n 25 >&2
  morir 1 "la recuperación no terminó (el servidor se detuvo o pasó el límite de $LIMITE s): NO CONVERGE"
fi
[[ "$(sql postgres -c 'SELECT pg_is_in_recovery()' 2>/dev/null)" == f ]] || falla "el clúster sigue en recuperación tras aceptar conexiones"
REGISTRO="$(registro_del_motor)"
# Comprobaciones del registro (infra/respaldos/README.md): que PostgreSQL leyó de verdad la carpeta de cambios y que la línea de tiempo es nueva.
ULTIMO_RESTAURADO="$(printf '%s\n' "$REGISTRO" | sed -n 's/.*restored log file "\([0-9A-F]\{24\}\)" from archive.*/\1/p' | sort | tail -n 1)"
LINEA_NUEVA="$(printf '%s\n' "$REGISTRO" | sed -n 's/.*selected new timeline ID: \([0-9]*\).*/\1/p' | tail -n 1)"
if [[ $SIN_WAL -eq 0 ]]; then
  if [[ "$ULTIMO_RESTAURADO" != "$ULTIMO_SEGMENTO" ]]; then
    falla "PostgreSQL restauró hasta «${ULTIMO_RESTAURADO:-ninguno}» y el último segmento preparado era «${ULTIMO_SEGMENTO:-ninguno}»: no leyó todo el archivo de cambios"
  fi
fi
if [[ -z "$LINEA_NUEVA" || $((10#$LINEA_NUEVA)) -le $((16#$LINEA)) ]]; then
  falla "la línea de tiempo nueva («${LINEA_NUEVA:-ninguna}») no es mayor que la de la copia ($((16#$LINEA))): no se leyó el archivo de cambios o se reutilizó un número"
fi
echo "    Recuperó en $(($(date +%s) - INICIO_RECUPERACION)) s; último segmento restaurado: ${ULTIMO_RESTAURADO:-ninguno}; línea de tiempo nueva: ${LINEA_NUEVA:-?}."

# ---------- 6. Integridad ----------

fase comprobar "6/6 Comprobaciones de integridad"
declare -A RESULTADO=()
for base in $BASES; do
  if [[ "$(sql postgres -c "SELECT count(*) FROM pg_database WHERE datname = '$base'" 2>/dev/null)" != 1 ]]; then
    falla "la base «$base» no existe en el clúster restaurado"
    continue
  fi
  if ! RESULTADO[$base]="$(sql_archivo "$base" 2>&1)"; then
    falla "las comprobaciones SQL de «$base» fallaron: $(printf '%s' "${RESULTADO[$base]}" | head -n 3 | tr '\n' ' ')"
    RESULTADO[$base]=""
  fi
done
valor() { # valor <base> <clave>: lo que sigue a «clave|» en la primera línea que la lleva
  printf '%s\n' "${RESULTADO[$1]:-}" | sed -n "s/^$2|//p" | head -n 1
}
filas() { # filas <base> <esquema.tabla>
  printf '%s\n' "${RESULTADO[$1]:-}" | awk -F'|' -v t="$2" '$1 == "tabla" && $2 == t { print $3; exit }'
}

# pg_amcheck: estructura de los índices y del montón de todas las bases (una copia física de ARM leída en otra arquitectura es justo lo que podría dañarse).
if [[ "$MOTOR" == docker ]]; then
  AMCHECK="$("$DOCKER" exec -u postgres "$CONT" pg_amcheck --all --install-missing 2>&1 </dev/null)"
else
  AMCHECK="$(pg_amcheck -h "$TRABAJO/socket" -U postgres --all --install-missing 2>&1)"
fi
CODIGO_AMCHECK=$?
if [[ $CODIGO_AMCHECK -eq 0 ]]; then
  ESTADO_AMCHECK="ok"
elif grep -qiE 'executable file not found|command not found' <<<"$AMCHECK"; then
  ESTADO_AMCHECK="no disponible"
  aviso "pg_amcheck no está disponible en la imagen: no se verificó la estructura de los índices"
else
  ESTADO_AMCHECK="ERRORES"
  falla "pg_amcheck encontró problemas: $(printf '%s' "$AMCHECK" | head -n 5 | tr '\n' ' ')"
fi
echo "    pg_amcheck: $ESTADO_AMCHECK."

# RPO y RTO.
epoch_sql() { sql postgres -c "SELECT extract(epoch FROM '$1'::timestamptz)::bigint" 2>/dev/null; }
INICIO_COPIA_EPOCH="$(epoch_sql "$INICIO_COPIA")"
EDAD_DE_LA_COPIA=$((REFERENCIA - ${INICIO_COPIA_EPOCH:-$REFERENCIA}))
RPO_MEDIDO=-1
declare -A RPO_BASE=()
for base in $BASES; do
  dato="$(valor "$base" latido)"
  if [[ "$dato" =~ ^([0-9]+)\|([0-9]+)$ ]]; then
    RPO_BASE[$base]=$((REFERENCIA - BASH_REMATCH[1]))
    if [[ ${RPO_BASE[$base]} -lt -120 ]]; then aviso "el latido de «$base» está en el futuro (${RPO_BASE[$base]} s): ¿el reloj de este equipo está en hora?"; RPO_BASE[$base]=0; fi
    [[ ${RPO_BASE[$base]} -ge 0 ]] || RPO_BASE[$base]=0
    [[ ${RPO_BASE[$base]} -le $RPO_MEDIDO ]] || RPO_MEDIDO=${RPO_BASE[$base]}
  else
    RPO_BASE[$base]=""
    aviso "«$base» no tiene latido (plataforma.latido): el RPO no se puede medir por esta base"
  fi
done
if [[ $SIN_WAL -eq 1 ]]; then
  [[ $EDAD_DE_LA_COPIA -le $RPO_SIN_WAL ]] || falla "la copia tiene $EDAD_DE_LA_COPIA s de antigüedad: supera las 24 h de PLA-10 para el respaldo diario"
elif [[ -n "$HASTA" ]]; then
  aviso "con --hasta el archivo de cambios se corta a propósito: el RPO no se evalúa"
elif [[ $RPO_MEDIDO -lt 0 ]]; then
  aviso "sin latido en ninguna base no se evalúa el RPO de 15 minutos"
elif [[ $RPO_MEDIDO -gt $RPO_MAXIMO ]]; then
  falla "el RPO medido es de $RPO_MEDIDO s: supera los 900 s (15 min) de PLA-10 con el archivo de cambios"
fi

# Lo que cada base trae de las tablas clave, y lo que falta.
RESUMEN_CLAVE=""
for par in "ecommerce:$TABLAS_CLAVE_ECOMMERCE" "inventario:$TABLAS_CLAVE_INVENTARIO"; do
  base="${par%%:*}"
  for tabla in ${par#*:}; do
    n="$(filas "$base" "$tabla")"
    if [[ -z "$n" ]]; then
      [[ -z "${RESULTADO[$base]:-}" ]] || aviso "la tabla clave $tabla no existe en «$base»"
      n=ausente
    fi
    RESUMEN_CLAVE+="$base.$tabla=$n "
  done
  nv="$(valor "$base" restricciones_no_validadas)"
  [[ -z "$nv" || "$nv" == 0 ]] || aviso "«$base» tiene $nv restricciones sin validar"
done

# Comparación opcional con la base viva (la salida del mismo SQL, corrida por la persona).
DIFERENCIAS_DE_FILAS=0
TABLAS_COMPARADAS=0
HUELLAS_IGUALES="sin comparar"
DETALLE_COMPARACION=""
if [[ -n "$COMPARAR" ]]; then
  HUELLAS_IGUALES=si
  for base in $BASES; do
    viva="$COMPARAR/$base.txt"
    if [[ "$(valor "$base" huella_del_esquema)" != "$(sed -n 's/^huella_del_esquema|//p' "$viva" | head -n 1)" ]]; then
      HUELLAS_IGUALES=no
      aviso "la huella del esquema de «$base» difiere de la de la base viva (¿hubo un despliegue con migraciones después de la copia?)"
    fi
    while IFS='|' read -r _ tabla n_viva; do
      TABLAS_COMPARADAS=$((TABLAS_COMPARADAS + 1))
      n_rest="$(filas "$base" "$tabla")"
      if [[ "${n_rest:-x}" != "$n_viva" ]]; then
        DIFERENCIAS_DE_FILAS=$((DIFERENCIAS_DE_FILAS + 1))
        DETALLE_COMPARACION+="$base.$tabla: restaurado ${n_rest:-ausente}, viva $n_viva"$'\n'
      fi
    done < <(grep '^tabla|' "$viva")
  done
fi

cerrar_fase
RTO_MEDIDO=$(($(date +%s) - INICIO_TOTAL))
[[ $RTO_MEDIDO -le $RTO_MAXIMO ]] || falla "el RTO medido es de $RTO_MEDIDO s: supera las 4 h de PLA-10"

# ---------- Veredicto e informes ----------

if [[ ${#FALLAS[@]} -gt 0 ]]; then
  VEREDICTO="NO CONVERGE"
elif [[ ${#AVISOS[@]} -gt 0 ]]; then
  VEREDICTO="CONVERGE CON AVISOS"
else
  VEREDICTO="CONVERGE"
fi
MARCA="$(date -u +%Y-%m-%d-%H%M%S)"
fmt() { local s=$1; printf '%dh %02dm %02ds' $((s / 3600)) $((s % 3600 / 60)) $((s % 60)); }

constancia() {
  echo "# Ensayo de restauración (T01) — $(date -u +%Y-%m-%d)"
  echo
  echo "Generado por \`scripts/ensayo-de-restauracion.sh\`: solo contadores, instantes y estados (nada personal, ni sumas, ni identificadores)."
  echo
  echo "| Dato | Valor |"
  echo "| :--- | :--- |"
  echo "| Veredicto | **$VEREDICTO** |"
  echo "| Motor y plataforma | $MOTOR, $PLATAFORMA |"
  echo "| Versión de PostgreSQL | $VERSION_PG |"
  echo "| Copia | del $DIA_COPIA a las $HORA_COPIA UTC, $(tam "$BYTES_COPIA") cifrados, edad al ensayar $(fmt "$EDAD_DE_LA_COPIA") |"
  if [[ $SIN_WAL -eq 1 ]]; then
    echo "| Archivo de cambios | no se usó (vía B: la base queda en el instante de la copia) |"
  else
    echo "| Archivo de cambios | $NUM_SEGMENTOS segmentos de $DESDE a ${ULTIMO_SEGMENTO:-ninguno}, $(tam "$BYTES_WAL") cifrados$( [[ $WAL_INCOMPLETO -eq 1 ]] && echo ', INCOMPLETO' ) |"
  fi
  echo "| Línea de tiempo | de $((16#$LINEA)) a ${LINEA_NUEVA:-?} |"
  for f in "${ORDEN[@]}"; do echo "| Duración, $f | ${DURACION[$f]:-0} s |"; done
  echo "| **RTO medido** (de listar a las comprobaciones; objetivo ≤ 4 h) | **$(fmt "$RTO_MEDIDO")** |"
  if [[ $SIN_WAL -eq 1 ]]; then
    echo "| **RPO medido** (solo la copia; objetivo ≤ 24 h) | **$(fmt "$EDAD_DE_LA_COPIA")** (antigüedad de la copia) |"
  elif [[ $RPO_MEDIDO -ge 0 ]]; then
    echo "| **RPO medido** (con archivo de cambios; objetivo ≤ 15 min) | **$(fmt "$RPO_MEDIDO")** (ecommerce ${RPO_BASE[ecommerce]:-¿?} s, inventario ${RPO_BASE[inventario]:-¿?} s) |"
  else
    echo "| RPO medido | sin latido: no medible |"
  fi
  echo "| pg_amcheck (todas las bases) | $ESTADO_AMCHECK |"
  for base in $BASES; do
    echo "| Esquemas de «$base» | $(valor "$base" esquemas | tr ',' ' ') |"
    echo "| Tablas de usuario / filas en total, «$base» | $(printf '%s\n' "${RESULTADO[$base]:-}" | grep -c '^tabla|') tablas / $(printf '%s\n' "${RESULTADO[$base]:-}" | awk -F'|' '/^tabla\|/ { s += $3 } END { print s + 0 }') filas |"
    echo "| Índices y restricciones sin validar, «$base» | $(valor "$base" indices) / $(valor "$base" restricciones_no_validadas) |"
    echo "| Último pedido (instante, estado), «$base» | $(valor "$base" ultimo_pedido | sed "s/|/ · /") |"
    echo "| Último intento de pago (instante, estado), «$base» | $(valor "$base" ultimo_pago | sed "s/|/ · /") |"
    echo "| Pagos sin resolver, «$base» | $(valor "$base" pagos_sin_resolver) |"
  done
  echo "| Tablas clave (filas) | ${RESUMEN_CLAVE% } |"
  echo "| Comparación con la base viva | huella del esquema igual: $HUELLAS_IGUALES; tablas con diferencia de filas: $DIFERENCIAS_DE_FILAS de $TABLAS_COMPARADAS |"
  echo "| Avisos | ${#AVISOS[@]} |"
  echo "| Fallas | ${#FALLAS[@]} |"
}

informe_local() {
  constancia
  echo
  echo "## Detalle (solo local: no se versiona)"
  echo
  echo "- Copia elegida: \`$COPIA\`"
  [[ ${#AVISOS[@]} -eq 0 ]] || { echo; echo "### Avisos"; printf -- '- %s\n' "${AVISOS[@]}"; }
  [[ ${#FALLAS[@]} -eq 0 ]] || { echo; echo "### Fallas"; printf -- '- %s\n' "${FALLAS[@]}"; }
  [[ -z "$DETALLE_COMPARACION" ]] || { echo; echo "### Diferencias de filas con la base viva"; printf '%s' "$DETALLE_COMPARACION" | sed 's/^/- /'; }
  for base in $BASES; do
    echo
    echo "### Filas por tabla, «$base»"
    printf '%s\n' "${RESULTADO[$base]:-}" | sed -n 's/^tabla|\(.*\)|\(.*\)$/- \1: \2/p'
  done
}

CONSTANCIA="$(constancia)"
informe_local >"$INFORME/$MARCA-T01-informe.md"
if printf '%s' "$CONSTANCIA" | grep -Eq '\b[0-9a-fA-F]{32,}\b|[[:alnum:]._+-]+@[[:alnum:]-]+\.[[:alnum:].-]+'; then
  echo "AVISO: la constancia traería algo que parece una suma, un identificador o un correo; no se escribe. Revisa el informe local." >&2
else
  printf '%s\n' "$CONSTANCIA" >"$INFORME/$MARCA-T01-constancia.md"
fi

echo
echo "=============================================================="
echo " $VEREDICTO"
echo " RTO medido $(fmt "$RTO_MEDIDO") (objetivo ≤ 4 h)."
if [[ $SIN_WAL -eq 1 ]]; then
  echo " RPO medido $(fmt "$EDAD_DE_LA_COPIA") = antigüedad de la copia (objetivo ≤ 24 h)."
elif [[ $RPO_MEDIDO -ge 0 ]]; then
  echo " RPO medido $(fmt "$RPO_MEDIDO") con el archivo de cambios (objetivo ≤ 15 min)."
fi
echo " Tablas clave: ${RESUMEN_CLAVE% }"
echo "=============================================================="
for f in "${FALLAS[@]}"; do echo "FALLA: $f"; done
for a in "${AVISOS[@]}"; do echo "AVISO: $a"; done
echo
echo "Informe local (con el nombre de la copia): $INFORME/$MARCA-T01-informe.md"
echo "Constancia para versionar (solo contadores): $INFORME/$MARCA-T01-constancia.md"
echo "Pasos que quedan a tu cargo: pega la constancia en progress/ensayos/AAAA-MM-DD-T01-restauracion.md, rota el token respaldos-lector (guía §9b.3)"
echo "y comprueba que no quedó nada: docker ps -a, docker volume ls y la carpeta $TRABAJO."
TERMINADO=1
[[ "$VEREDICTO" != "NO CONVERGE" ]]
