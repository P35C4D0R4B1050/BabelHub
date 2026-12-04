# Infraestructura

| Ruta | Estado | Contenido |
| :--- | :--- | :--- |
| `docker-compose.local.yml` | Disponible | Una instancia PostgreSQL con una base y un rol por servicio (`ecommerce` e `inventario`) y Redis para desarrollo local. Los servicios .NET y la Web se suman con sus Dockerfiles. |
| `postgres/init/` | Disponible | Crea las bases y los roles la primera vez que arranca el volumen (AD03). |
| `postgres/Dockerfile` | Disponible | PostgreSQL con `zstd`, `age` y `rclone` (cliente S3) para el archivado de cambios y el respaldo (D06, D10, D25), multi-arquitectura y sin privilegios. |
| `postgres/servidor/` | Disponible | TLS de PostgreSQL de VM-INVENTARIO (AM24): `pg_hba.conf` (solo `hostssl` con `scram-sha-256` hacia `ecommerce`, `inventario` y `evolution`; lo demás se rechaza) e `iniciar.sh` (el `entrypoint` del Compose: copia el certificado y la clave del servidor, secretos de solo lectura emitidos por la CA privada, a la memoria del contenedor con los permisos 0600 que exige PostgreSQL y arranca el servidor; sin certificado no arranca). Ambos van dentro de la imagen. El Compose local de desarrollo (`docker-compose.local.yml`, solo `127.0.0.1`) no usa TLS. Los clientes piden `SSL Mode=VerifyFull` (Evolution: `sslmode=require` + `sslaccept=strict` + `sslcert=`); `scripts/desplegar.sh` lo exige y `scripts/ensayo-local.sh` lo prueba (paso 6b). |
| `almacen/` | Disponible | Contenedores, credenciales y retención de los dos almacenes: Oracle (libros, portadas y registro de supresiones) y, en `r2/`, Cloudflare R2 (respaldos; provisional) (PLA-16, PLA-35, PLA-38, PLA-44). Se aplican y se comprueban con `scripts/almacen.sh` (`r2-…` para R2), en el equipo de la persona responsable. |
| `postgres/respaldos/`, `respaldos/` | Disponible | Los scripts de archivado de cambios y respaldo diario, comprimidos con `zstd` y cifrados con `age`, que van dentro de la imagen de PostgreSQL (`archivar-wal.sh`, `respaldar.sh`) y cómo se usan y programan (`respaldos/README.md`); el respaldo bajo demanda es `scripts/respaldar-ahora.sh`. |
| `secretos-requeridos.txt` | Disponible | Los nombres de las claves obligatorias de cada archivo de secretos de una VM (sin valores). Lo lee `scripts/desplegar.sh <vm>`, que despliega una VM con un solo comando y no continúa si falta algo (PLA-04). Incluye `ASPNETCORE_ENVIRONMENT` (`Staging` para la tienda en revisión, sin pasarela «ninguna» o con la simulada; `Production` con Mercado Pago: `desplegar.sh` comprueba que el entorno, la pasarela y el ambiente sean coherentes y que estén las credenciales, PAG-34 y PAG-62) y los datos de contacto de la tienda `BABELHUB__Contacto__*` (datos personales: solo en los archivos de secretos, nunca en el repositorio). |
| `../.github/workflows/lanzamiento.yml` | Disponible | Publica las imágenes propias (`ecommerce`, `inventario`, `postgres`) para `linux/amd64` y `linux/arm64` en GHCR por una etiqueta `v*` y muestra el digest de cada una para `IMAGEN_<SERVICIO>` (DD-57). |
| `../scripts/generar-secretos.sh`, `../scripts/ensayo-local.sh` | Disponible | El primero crea los archivos de secretos de cada VM, la CA privada y el par de `age` en una carpeta nueva (DD-59; `--entorno staging|production`, por defecto `staging`); el segundo ensaya todo el despliegue en tu equipo con secretos de mentira. Guía: `docs/07-proceso-de-desarrollo/08-guia-primer-despliegue.md`. |
| `scripts/vm-aux/`, `vm-aux/` | En curso | Scripts de VM-AUX con credenciales mínimas y desde fuera de la VM de datos (T24, T25): comprobación de respaldos y de atraso del archivado con aviso por correo, sellos horarios y copia diaria del registro de supresiones, ancla semanal, vigilancia de la retención y latido externo; la programación y el README están en `vm-aux/`. El endurecimiento de la propia VM-AUX llega con T26. |
| `excepciones-de-arquitectura.json` | Disponible | Registro de las imágenes de terceros que no existen para una arquitectura en la que corren (PLA-03); hoy vacío. |
| `nginx/nginx.conf` | Disponible | La entrada de VM-VENTAS (AD14, DD-101, DD-102): enrutamiento por host, límites por la IP real que entrega `cloudflared` desde su dirección fija y gestión solo hacia la réplica de VM-INVENTARIO. Comprime solo los archivos fijos (estilos, guiones y SVG de `/css`, `/js`, `/lib` e `/img`); ninguna página ni respuesta de la API (BREACH). |
| `n8n/` | Pendiente | Flujos de n8n exportados (AD16), con la spec `transversal-notificaciones`. |
| `scripts/desplegar.sh` (migración) | Disponible | En VM-INVENTARIO, antes de levantar los servicios, levanta PostgreSQL y ejecuta `migrar` en la imagen de cada servicio (`inventario` y `ecommerce-gestion`): crea los roles de esquema, aplica los esquemas de los módulos y crea o rota las cuentas de conexión (COMP-2). La cuenta propietaria viene de `migrador.env` (`BABELHUB__Migrador__Inventario__Propietaria` y `BABELHUB__Migrador__Ecommerce__Propietaria`), que solo existe en esa VM y nunca en los archivos de los servicios. VM-VENTAS no migra: usa la base de la VM de datos. |
| `docker-compose.ventas.yml`, `docker-compose.inventario.yml` | Disponible | Un Compose por VM de Oracle (PLA-26, PLA-27; dos VMs desde el 2026-11-25, DD-100: la entrada va en `ventas`): versiones y `digest` fijos, usuario sin privilegios, capacidades descartadas, límites, `healthcheck`, `read_only` (con las excepciones de Evolution API registradas en `x-excepciones`) y solo los secretos de esa VM, desde `BABELHUB_SECRETOS`. Las imágenes propias llegan por `IMAGEN_<SERVICIO>` con su `digest` (las fija el flujo de lanzamiento). VM-AUX (aplazada) no usa Compose. |

Reglas (ver `docs/02-arquitectura-de-software/02-decisiones-arquitectonicas.md` y `docs/07-proceso-de-desarrollo/02-convenciones-tecnicas.md`): imágenes multi-arquitectura, usuario sin privilegios, `healthcheck`, límites de memoria y puertos de bases de datos solo en `127.0.0.1` en local. Los secretos viven en `.env` (ignorado por Git); se versiona `.env.example`.

**Migrar las bases en local** (COMP-2): con el Compose local arriba, las cuentas del servicio (`BABELHUB__<Servicio>__Base__…`) y la cuenta propietaria en el entorno:

```bash
read -rs -p "Contraseña de la cuenta administradora: " ADMIN && echo
export BABELHUB__Migrador__Ecommerce__Propietaria="Host=localhost;Database=ecommerce;Username=postgres;Password=$ADMIN"; unset ADMIN
dotnet run --project src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api -- migrar   # y lo mismo con Inventario y su variable
unset BABELHUB__Migrador__Ecommerce__Propietaria
```

**Cuentas de conexión:** cada servicio solo migra cuentas cuyo nombre empieza por el suyo (`ecommerce_acceso`, `ecommerce_depurador_auditoria`, `inventario_acceso`…) porque los roles son del clúster y, con las dos bases en una instancia, un mismo nombre en los dos servicios se pisa la contraseña; el migrador lo exige y deja el `CONNECT` de cada base solo para sus cuentas. Ajusta los usuarios de `BABELHUB__<Servicio>__Base__…` y de las cadenas de `postgres.env` antes de migrar.

Es idempotente (repetirlo es seguro y solo rota las contraseñas), falla cerrado nombrando la variable o el rol que falta y no imprime ninguna clave. La cuenta propietaria debe ser de administración (crea roles y extensiones) y distinta de las del servicio.

```bash
cp .env.example .env
docker compose -f infra/docker-compose.local.yml --env-file .env up -d
```

## Contacto del comercio y versión de los textos legales (web-informacion-del-comercio)

**Contacto.** El teléfono, el correo y la dirección que muestra la tienda (el pie de toda página y `/contacto`) **no están en el repositorio**: salen de `BABELHUB__Contacto__Telefono`, `BABELHUB__Contacto__Correo` y `BABELHUB__Contacto__Direccion` en `ecommerce.env` y `ecommerce-gestion.env` (no son secretos). `scripts/generar-secretos.sh` los deja como `CAMBIAR` y `scripts/desplegar.sh` se niega a desplegar con un `CAMBIAR`: quien despliega escribe los valores reales **entre comillas dobles** y sin `$` (Compose lo interpola aun entre comillas), `"`, `#` (Compose lo toma como comentario sin comillas) ni barra invertida. El correo debe ser una dirección de atención al cliente, no la cuenta que envía los avisos. Si falta uno, o su formato no es válido, el servicio **no arranca** y el error nombra la variable (nunca el valor); solo `Development` y `Test` usan valores ficticios. La restauración y el ensayo reutilizan el mismo `ecommerce.env`, así que ya llevan las tres variables. **Comprobación del nombre del entorno:** los Compose de despliegue fijan `ASPNETCORE_ENVIRONMENT: Production`; un servicio de producción que mostrara `999 000 000` o `contacto@ejemplo.test` estaría mal nombrado.

**Versión de los textos legales.** El cuerpo de los términos, la privacidad y «Cambios y devoluciones» vive en el repositorio y su versión en la base (`identidad.versiones_de_textos`, una fila, `id = 1`), que **ningún arranque siembra** y que la cuenta de la aplicación solo lee. Cada vez que cambia un cuerpo hay que fijar su versión nueva, y la versión de referencia de cada texto está en `tests/integration/BabelHub.IntegrationTests/Web/versiones-de-referencia-de-textos.json` (la forma es `AAAA-MM-DD-<8 hex de la huella del cuerpo>`; una prueba falla si el cuerpo cambia sin cambiar esa versión). Orden en un despliegue: `desplegar inventario` (migra y levanta), este paso con la cuenta propietaria de la base del E-commerce (la del modo migrar, nunca la de la aplicación; sin pasar la contraseña por la línea de comandos), `desplegar ventas` (que incluye la entrada). En una actualización hay una ventana corta con el cuerpo nuevo y la versión vieja, riesgo aceptado (COM-15). Quien lo ejecuta anota en la bitácora de despliegue quién y cuándo, porque obliga a todos a aceptar los textos de nuevo:

```sql
BEGIN;
INSERT INTO identidad.versiones_de_textos (id, terminos, privacidad, reembolso, vigente_desde)
VALUES (1, '<versión de terminos del archivo de referencia>', '<versión de privacidad>', '<versión de reembolso>', '<AAAA-MM-DD>')
ON CONFLICT (id) DO UPDATE SET terminos = EXCLUDED.terminos, privacidad = EXCLUDED.privacidad,
  reembolso = EXCLUDED.reembolso, vigente_desde = EXCLUDED.vigente_desde;
SELECT terminos, privacidad, reembolso, vigente_desde FROM identidad.versiones_de_textos;  -- exactamente una fila
COMMIT;
```

Ejecutar con `psql -v ON_ERROR_STOP=1` y comprobar que afecta exactamente una fila.

**Dirección de la tienda para los comprobantes (CPB-13).** Las carpetas de secretos generadas antes necesitan, en `ecommerce.env` y `ecommerce-gestion.env`, `BABELHUB__Comercio__UrlDeLaTienda="https://<dominio de la tienda>"` antes de desplegar esta versión: sin ella el E-commerce no arranca y `desplegar.sh` la reclama. `BABELHUB__Comercio__RazonSocial` y `…__Ruc` son opcionales. Una vez anonimizado un comprobante a pedido, el registro de supresiones guarda una entrada que la imagen anterior no reconoce y que le impide abrir tras una restauración.

**Comprobantes de demostración (`ecommerce-comprobantes`, CPB-28).** La versión que empieza a pedir los datos de la boleta o factura trae un cuerpo nuevo de la política de privacidad. En ese despliegue se fija en `privacidad` la versión nueva del archivo de referencia, con `vigente_desde` de ese día, **antes** de `desplegar ventas`, para que ningún cliente llegue al paso de datos con la política anterior; `terminos` y `reembolso` se escriben con sus versiones del mismo archivo. Después, comprobar en `/privacidad` que se lee el apartado «Tu boleta o factura de demostración» con esa versión, y que el siguiente ingreso o pago pide aceptarla. Si se vuelve a la imagen anterior, se restituye también la fila anterior de `identidad.versiones_de_textos` y, antes de levantarla y con la aplicación detenida, se vacían con la cuenta propietaria los datos del comprobante: la imagen anterior no los escribe y las restricciones de esas columnas rechazarían completar, cerrar o cancelar las compras que los conservaran.

```sql
BEGIN;
UPDATE pagos.intenciones SET comprobante_tipo = NULL, comprobante_nombre = NULL, comprobante_documento = NULL, comprobante_numero = NULL,
  comprobante_ruc = NULL, comprobante_razon_social = NULL, comprobante_direccion = NULL WHERE comprobante_tipo IS NOT NULL;
UPDATE carrito.checkouts SET comprobante_tipo = NULL, comprobante_nombre = NULL, comprobante_documento = NULL, comprobante_numero = NULL,
  comprobante_ruc = NULL, comprobante_razon_social = NULL, comprobante_direccion = NULL WHERE comprobante_tipo IS NOT NULL;
COMMIT;
```

