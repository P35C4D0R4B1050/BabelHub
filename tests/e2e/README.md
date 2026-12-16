# Pruebas E2E (Playwright)

Recorridos completos sobre la interfaz web del E-commerce que verifican los criterios de aceptación de las specs: búsqueda → compra con recojo → cambio de estado, compra digital → descarga, traslado, ajuste de inventario, etc. Se crean con `ui-screen` y `spec-implement` cuando la Web tenga las pantallas.

Convenciones: un archivo por recorrido, el criterio en el nombre o en una anotación (`AC-XXX-NN`), datos de ejemplo de `docs/07-proceso-de-desarrollo/02-convenciones-tecnicas.md` y ejecución contra el entorno local de `infra/`.

## Cómo ejecutarlas

No se instalan paquetes automáticamente. Cuando la persona responsable lo apruebe:

```bash
cd tests/e2e
npm install
npx playwright install chromium
E2E_BASE_URL=http://localhost:8080 npx playwright test catalogo
```

Variables de datos (los recorridos que las necesitan se omiten si faltan; nunca se inventan datos):

| Variable | Qué es |
| :--- | :--- |
| `E2E_BASE_URL` | URL del E-commerce local de `infra/`. |
| `E2E_OBRA_DOS_EDICIONES` | Título de una obra con impresa (con stock en alguna sucursal) y digital (AC-CAT-07). |
| `E2E_OBRA_IMPRESA_AGOTADA` | Título de una obra con impresa agotada en toda la red y digital disponible (AC-CAT-17). |
| `E2E_ADMIN_URL` | URL del host de gestión (la administración no existe en el host de la tienda). |
| `E2E_ADMIN_STORAGE_STATE` | `storageState` de Playwright con la sesión de un administrador central (las pantallas de acceso son de `web-identidad`). |
| `E2E_ENCARGADO_STORAGE_STATE` | Ídem, de un Encargado de sucursal (debe recibir 403 en `/administracion/obras`). |
| `E2E_CLIENTE_MIXTO_STORAGE_STATE` | `storageState` de un cliente con un impreso con stock y un digital que no posee en el carrito (carrito y checkout, CAR-15). |
| `E2E_CLIENTE_DIGITAL_STORAGE_STATE` | Ídem, con solo libros digitales (AC-CAR-06). |
| `E2E_VISITANTE_STORAGE_STATE` | Visitante con un libro en su carrito (cookie `__Host-bh-carrito`; AC-CAR-13). |
| `E2E_CLIENTE_TRAS_FUSION_STORAGE_STATE` | Cliente recién ingresado con avisos de ajuste sin ver (AC-CAR-22). |

Versiones: `@playwright/test` y `playwright-core` fijados en **1.64.0**, la que usa los navegadores de la caché local (`chromium-1248`, `firefox-1555`); con otra versión Playwright pide otros navegadores y falla al lanzarlos. Node está en `C:\Program Files\nodejs` (si el shell no lo ve: `export PATH="$PATH:/c/Program Files/nodejs"`); `npm install` y `npx playwright test carrito` (sin las variables `E2E_*` los recorridos con datos se omiten).

## Entorno local de punta a punta (T36 de `ecommerce-carrito-checkout`)

Todo en `tests/e2e/entorno/`, solo para desarrollo y sin datos reales (el archivo de entorno se genera con secretos aleatorios en `%LOCALAPPDATA%babelhub-e2eenv`, fuera del repositorio; se cambia con `E2E_ENV_FILE`):

```bash
bash tests/e2e/entorno/preparar-entorno.sh                # PostgreSQL y Redis aislados (proyecto `bhe2e`, puertos 55432 y 56379) y las dos bases migradas (COMP-2)
bash tests/e2e/entorno/arrancar-host.sh inventario &      # http://localhost:8082
bash tests/e2e/entorno/arrancar-host.sh ecommerce &       # http://localhost:8080 (el borde real recibe HTTPS)
cd tests/e2e && E2E_FORWARDED_PROTO=https npx playwright test carrito/humo-del-entorno --project=escritorio --project=telefono --workers=1
```

- `E2E_FORWARDED_PROTO=https` hace que Playwright envíe `X-Forwarded-Proto: https`: el host local escucha en HTTP y sin esa cabecera las cookies `__Host-` y el antiforgery fallan (el borde real termina el TLS).
- Cada servicio usa **cuentas de base de datos con nombres distintos** (`inventario_acceso`, `inventario_depurador_ajustes`, `inventario_depurador_auditoria` en el Inventario): los roles de PostgreSQL son del clúster y, en una sola instancia, los nombres iguales de los dos servicios (`acceso`, `depurador_auditoria`) se pisan las contraseñas al migrar.
- El host se niega a arrancar con las variables `BABELHUB__Migrador__*` en su entorno (COMP-2); `arrancar-host.sh` las quita.
- Para apagar: `docker compose -p bhe2e -f infra/docker-compose.local.yml --env-file "$LOCALAPPDATA/babelhub-e2e/env" down` (el volumen conserva las bases).

**Estado:** el humo del visitante (carrito vacío, catálogo, cabeceras de seguridad y axe AA) corre en Chromium de escritorio y de teléfono. Los recorridos con compra (`carrito-checkout.spec.ts`) siguen omitidos por faltar: (1) sembrado de catálogo (obras y ediciones) y de inventario (sucursales, fuentes y stock); (2) sesiones de clientes (no hay pantalla de ingreso: es de `web-identidad`) y su `storageState`; (3) el esquema `pedidos` (T28) para confirmar la compra;.

Navegadores (decisión de la persona, `progress/coordinacion.md` §6): **obligatorios** `escritorio` y `telefono` (Chromium) y `webkit` si la caché lo tiene; **Firefox es informativo**: un proyecto opcional que `playwright.config.ts` omite con un aviso si no está en la caché o si el sistema no deja lanzarlo (hoy `firefox.exe` responde «Permission denied»; no se toca la seguridad del sistema). Un fallo solo de Firefox se registra como hallazgo Menor y no reabre bloques cerrados, salvo un defecto real de estándares o accesibilidad que afecte también a los demás. WebKit está instalado en esta máquina (`webkit-2370`, autorizado por la persona) y corre; cada navegador opcional se sondea lanzándolo de verdad (el resultado se guarda en el entorno para los procesos de trabajo). `E2E_SIN_NAVEGADORES_OPCIONALES=1` los omite siempre.

Requisitos previos de los recorridos del carrito: la composición del Carrito en `Program.cs` (`AgregarCarrito`, `AgregarTrabajosDelCarritoEnLaApi`, `UsarLimiteDeCuerpoDelCarrito`), el Inventario y Pagos reales o sus pantallas, y el carrito sembrado en cada `storageState`.

Requisitos previos de los recorridos del catálogo: el CSS compilado (`scripts/construir-estilos.sh`) y la composición del Catálogo en `Program.cs`.

Los `storageState` (cookies de sesión) van en `tests/e2e/.auth/`, que Git ignora: nunca se suben. Los `trace` de Playwright pueden contener cookies; `test-results/` también está ignorado.


### Comprobantes de demostración (`ecommerce-comprobantes` T22)

`pedidos/comprobantes.spec.ts` compra con boleta y con factura, revisa el documento (impresión, teclado, 375 px en el proyecto `telefono`, axe en claro y oscuro) y su verificación pública. Con `E2E_REGISTROS` (las salidas de los hosts, separadas por `;`) comprueba además que no lleven los datos del adquirente ni el código. Cada compra consume stock: `sembrar-datos.sh --limpiar` antes de cada archivo.

Los proyectos de navegador de una misma corrida comparten el stock sembrado (8 unidades en Ayacucho) y las compras de uno pueden dejar sin stock a otro. `bash tests/e2e/entorno/correr-por-navegador.sh pagos pedidos` corre un navegador cada vez y siembra antes de cada uno.

Para un entorno propio, sin tocar el `bhe2e` de otra sesión: `E2E_PROYECTO`, `E2E_ENV_FILE`, `E2E_POSTGRES_PORT`, `E2E_REDIS_PORT` y `E2E_REDIS_CONTADORES_PORT` antes de `preparar-entorno.sh` (los puertos de los hosts son fijos).

### Recorrido de compra y pedido (T36 del carrito y T41 de Pedidos)

`pedidos/compra-y-pedido.spec.ts` compra un libro impreso con recojo, paga con el simulador y comprueba «Mis pedidos», su detalle, la cancelación y que otra cuenta no ve el pedido; corre en Chromium de escritorio y de teléfono y en WebKit (Firefox, informativo, se omite si el sistema no lo deja lanzar). Necesita el host del E-commerce **por HTTPS** (el navegador envía un `Origin` https que debe coincidir con el esquema de la solicitud) y datos sembrados:

```bash
bash tests/e2e/entorno/preparar-entorno.sh                          # una vez: bases migradas
E2E_TLS=1 bash tests/e2e/entorno/arrancar-host.sh ecommerce &       # https://localhost:8443 (y http://localhost:8080 para que el Inventario lea las claves de verificación)
bash tests/e2e/entorno/arrancar-host.sh inventario &                # arrancar DESPUÉS del E-commerce: si el Inventario arranca antes, su primera lectura de claves de verificación falla y rechaza (401) las reservas
bash tests/e2e/entorno/sembrar-datos.sh --limpiar                   # datos ficticios (3 obras, 3 sucursales, stock) y estado transaccional limpio, antes de cada corrida
cd tests/e2e && source "$LOCALAPPDATA/babelhub-e2e/env" && E2E_BASE_URL=https://localhost:8443 npx playwright test pedidos/compra-y-pedido --workers=1
```

- Las pantallas del personal (`pedidos/gestion-de-pedidos.spec.ts`) necesitan además el host de la gestión sobre la misma base: `E2E_TLS=1 E2E_HOST=gestion bash tests/e2e/entorno/arrancar-host.sh ecommerce &` (https://localhost:8444; `E2E_GESTION_URL` lo cambia). Sus sesiones salen del sembrador de ese host (`encargado` con el código de su sucursal, `logistica`, `administrador`).
- **Una siembra por archivo y por proyecto:** cada checkout reserva una unidad y el stock de Ayacucho es de 8; con las reservas de los recorridos anteriores, el pedido siguiente se sirve desde Lima y su línea queda «esperando traslado», así que `gestion-de-pedidos` no puede prepararla. Corre `sembrar-datos.sh --limpiar` antes de cada archivo (`carrito/carrito-sembrado`, `pedidos/compra-y-pedido`, `pedidos/gestion-de-pedidos`) y de cada proyecto (`escritorio`, `telefono`, `webkit`).
- La tienda (8443) y la gestión (8444) comparten el nombre de host `localhost` y, con él, las cookies (también la `__Host-bh-antiforgery`): solo ocurre en este entorno local; en producción son dominios distintos.
- `E2E_TLS=1` usa el certificado de desarrollo de .NET (`dotnet dev-certs https`); Playwright lo acepta con `ignoreHTTPSErrors`.
- `BABELHUB__Seguridad__ServicioSinHttps=true` (solo `Development`; el archivo de entorno lo trae) deja que los dos servicios se llamen por HTTP local; nunca se enciende en producción.
- `BABELHUB__Ecommerce__ProxiesConocidos=127.0.0.1,::1` hace que el host confíe en `X-Origen-Cliente` desde la propia máquina: cada recorrido llega desde su propio origen (el Inventario limita las reservas a 10 por hora por origen, SEL-19) y `sembrar-datos.sh --limpiar` vacía los contadores de límites y las reservas.
- El libro se agrega como lo hace una persona: se abre la ficha y se envía su formulario (`agregarAlCarrito`, `pedidos/ayudas.ts`); ningún recorrido arma el `POST /carrito/lineas` a mano.

### Recorrido de la biblioteca digital (T25 de `ecommerce-biblioteca-digital`)

`biblioteca/biblioteca.spec.ts` compra el libro digital de la obra ficticia «El zorro y el cóndor del Ande» (checkout 100 % digital), paga con el simulador y comprueba «Mi biblioteca» («0 de 5 descargas usadas», formato, aviso de cinco minutos, axe AA), la descarga (302 al almacén con `no-store` y sin cuerpo, por teclado; la descarga se cuenta), la ayuda de lista cerrada y que otra cuenta no ve el libro ni puede pedir ayuda sobre él (404). Corre en Chromium de escritorio y de teléfono y en WebKit con el mismo entorno que el recorrido de pedidos (`sembrar-datos.sh --limpiar` antes de cada corrida):

```bash
cd tests/e2e && source "$LOCALAPPDATA/babelhub-e2e/env" && E2E_BASE_URL=https://localhost:8443 npx playwright test biblioteca/biblioteca --workers=1
# con la administración (un segundo host con BABELHUB__Web__Host=gestion): E2E_ADMIN_URL=https://localhost:8444
```

- Sin `Almacen:Biblioteca:*` el host entrega **contenido sintético en memoria** (URL `.invalid`): el recorrido comprueba la redirección y el conteo, nunca el archivo; la descarga real contra un almacén S3 está en `tests/integration/.../Biblioteca/DescargaConAlmacenRealTests`.
- La CSP real solo abre `form-action` al almacén si `BABELHUB__Web__OrigenDelAlmacen` coincide con el endpoint de `Almacen:Biblioteca:`; en el entorno local no se configura y el navegador no sigue la redirección (el recorrido observa la respuesta `302`, no la navegación).

## Sembrador de sesiones (solo desarrollo)

`POST /desarrollo/sesion` en el host del E-commerce crea una cuenta con el correo verificado y la hace ingresar **por el camino real** (el ingreso, el segundo factor del personal con su secreto TOTP y la sesión web); devuelve el `storageState` de Playwright con la cookie `__Host-bh-tienda` (cliente) o `__Host-bh-gestion` (personal). La cabecera `X-Usuario-Id` trae el identificador de la cuenta creada. Cada llamada crea una cuenta nueva con correo `e2e-<rol>-<hex>@example.test` y contraseña aleatoria que no se devuelve (o la que elija la prueba con el campo `contrasena`, para ingresar luego por la pantalla real; se valida con la política y nunca se repite; la respuesta trae el correo en `X-Correo-Sembrado`).

```bash
source "$LOCALAPPDATA/babelhub-e2e/env"   # trae BABELHUB__Sembrador__Clave
curl -s -X POST http://localhost:8080/desarrollo/sesion -H "X-Sembrador-De-Desarrollo: $BABELHUB__Sembrador__Clave" -H "Content-Type: application/json" -d '{"rol":"cliente"}' > .auth/cliente.json
curl -s -X POST http://localhost:8080/desarrollo/sesion -H "X-Sembrador-De-Desarrollo: $BABELHUB__Sembrador__Clave" -H "Content-Type: application/json" -d '{"rol":"encargado","sucursal":"ayacucho"}' > .auth/encargado.json
```

- Roles: `cliente`, `encargado` (con `sucursal`: el **código** de la sucursal, convertido al identificador canónico de `IdentificadorDeSucursal`), `logistica` y `administrador`. El cliente solo existe en el host de la tienda y el personal solo en el de la gestión: una instancia sirve un host (`BABELHUB__Web__Host`); para sembrar personal se levanta otra con `gestion`.
- **No existe en producción, ni siquiera por configuración**: (1) el código está bajo `#if DEBUG` y la imagen se publica en `Release`, así que el endpoint no está en el binario; (2) solo se registra con `ASPNETCORE_ENVIRONMENT=Development`; (3) solo atiende conexiones de la propia máquina (loopback); (4) exige la cabecera `X-Sembrador-De-Desarrollo` con la clave aleatoria `BABELHUB__Sembrador__Clave` (la genera `preparar-entorno.sh` en el archivo de entorno; sin ella el endpoint ni se mapea). El host solo atiende conexiones con origen y destino loopback hacia `localhost`, `127.0.0.1` o `[::1]`: un túnel o una reasignación de DNS no pasan. Lo que falla responde 404 sin pista (sin leer el cuerpo). `arrancar-host.sh` ya arranca en Debug y Development. Una prueba (`SembradorDeSesionesTests`) comprueba cada cerrojo.
- Requisitos: las bases migradas (COMP-2) y una fila en `identidad.versiones_de_textos` (`terminos`, `privacidad` y `reembolso` vigentes; el sembrado de la operación aún no la crea). Si no hay clave de firma activa, el sembrador crea la primera, como haría la operación.
- El navegador acepta la cookie `__Host-` solo sobre HTTPS: con el host local en HTTP, Playwright manda `X-Forwarded-Proto: https` (`E2E_FORWARDED_PROTO=https`).
- Los archivos resultantes van en `tests/e2e/.auth/` (ignorado por Git): son sesiones vivas.

### Portada con el muestrario (T05 de `web-muestrario-de-portada`)

`catalogo/portada.spec.ts` recorre la portada sin guiones, con teclado, con movimiento reducido, a 375 y 1280 px en ambos temas y sin imágenes; prueba el límite de un visitante (SEG-18) y mide WEB-21 en el percentil 75 con 200 obras y el Inventario lento. **Reemplaza el catálogo del entorno**: usa uno propio (otro proyecto de Compose, otro archivo de entorno y puertos libres), nunca el compartido.

```bash
E2E_PROYECTO=<proyecto> E2E_ENV_FILE=<archivo> E2E_PUERTO_S3=9490 bash tests/e2e/entorno/sembrar-portada.sh --reemplazar-catalogo   # 200 obras y sus portadas en un S3 local
PUERTO=<puerto del Inventario> DEMORA_MS=5000 node tests/e2e/entorno/inventario-lento.mjs &
E2E_PROYECTO=<proyecto> bash tests/e2e/entorno/arrancar-borde.sh 8091 <puerto HTTP de la tienda>                                   # el Nginx real delante; la tienda permite el host «localhost»
cd tests/e2e && E2E_BASE_URL=http://localhost:8091 E2E_FORWARDED_PROTO=https E2E_PORTADA=1 E2E_PORTADA_INVENTARIO_LENTO=1 \
  npx playwright test catalogo/portada --project=escritorio --project=telefono --workers=1
```

- El archivo de entorno del proyecto propio apunta `BABELHUB__Almacen__Catalogo__Endpoint` al S3 local (`http://localhost:9490/`, región `us-east-1`).
- La medición va detrás del borde real (infra/nginx/nginx.conf), que comprime los archivos fijos; sin compresión (CSS de 198 kB) el LCP de laboratorio sale en unos 2,9 s.
- Para WebKit se usa el host por HTTPS (sus cookies seguras no viajan por HTTP); la medición de rendimiento es solo de Chromium.

### Pago con Mercado Pago sin credenciales reales (T66 de `ecommerce-pagos`)

`pagos/pago-mercadopago.spec.ts` (AC-PAG-01, AC-PAG-47, AC-PAG-48) prueba `/checkout/pago` con el Card Payment Brick y el formulario de Yape: CSP obligatoria sin violaciones, `script-src` sin `unsafe-inline` ni `unsafe-eval`, el script de la pasarela solo en esa ruta, campos de Yape sin `name`, cuerpo del POST sin el OTP, el SDK que no carga y el Brick que falla. **No usa ninguna credencial real**: el host arranca con credenciales inventadas con la forma correcta y Playwright intercepta `https://sdk.mercadopago.com/js/v2` con un SDK falso. Se omite sin `E2E_PASARELA=mercadopago`.

```bash
E2E_ENV_ADICIONAL="$LOCALAPPDATA/babelhub-e2e/mercadopago-falso.env" bash tests/e2e/entorno/mercadopago-falso.sh    # escribe credenciales FALSAS fuera del repositorio
E2E_ENV_ADICIONAL="$LOCALAPPDATA/babelhub-e2e/mercadopago-falso.env" E2E_TLS=1 bash tests/e2e/entorno/arrancar-host.sh ecommerce &   # pasarela=mercadopago, ambiente=pruebas
bash tests/e2e/entorno/sembrar-datos.sh --limpiar
cd tests/e2e && source "$LOCALAPPDATA/babelhub-e2e/env" && E2E_PASARELA=mercadopago E2E_BASE_URL=https://localhost:8443 npx playwright test pagos/pago-mercadopago --workers=1
```

- El cobro real no se completa: la tienda llama a `api.mercadopago.com` con el Access Token inventado (hoy el adaptador no admite otra URL base), la pasarela responde 401, el adaptador cierra el cobro con el ambiente `pruebas` y la tienda muestra «No se pudo completar el pago… No se te cobró nada» con la salida de volver a pagar. La prueba verifica esa respuesta (303 a «Estado de tu pago», sin traza, token ni credenciales).
- `arrancar-host.sh` acepta `E2E_PUERTO_HTTPS`, `E2E_PUERTO_HTTP`, `E2E_PUERTO_GESTION` y `E2E_PUERTO_INVENTARIO` para un entorno propio sin chocar con otra sesión (junto con `E2E_PROYECTO`, `E2E_ENV_FILE` y los puertos de `preparar-entorno.sh`; las direcciones entre servicios del archivo de entorno deben apuntar a esos puertos).
- Con `E2E_CAPTURAS=<carpeta>` la última prueba guarda capturas de la pantalla en claro, oscuro, 1280 y 375 px (el Brick es el falso: no documenta el Brick real). Las de la revisión de T66 están en `progress/evidencias/pago-mercadopago/`.
