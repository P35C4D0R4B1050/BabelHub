# Pruebas de carga (k6) — K6-1

Un escenario por atributo de calidad, con su umbral como criterio de paso. Se ejecutan con la imagen oficial `grafana/k6` (no se instala nada en Windows) contra un entorno **local en Docker con los límites de CPU y memoria de VM-INVENTARIO** (`infra/docker-compose.inventario.yml`, `docs/02-arquitectura-de-software/07`). Los resultados quedan en `progress/evidencias/k6/<fecha>/` (un `.md` con los umbrales y un `.json` completo por escenario).

| Escenario | Atributo | Criterio |
| :--- | :--- | :--- |
| [`disponibilidad`](escenarios/disponibilidad.js) | Rendimiento — RNF02, AC-FUE-08 | 50 usuarios concurrentes consultan la disponibilidad: p95 < 500 ms, sin errores |
| [`checkout-confirmacion`](escenarios/checkout-confirmacion.js) | Rendimiento del checkout | Tramo del Inventario (reservar y confirmar), hasta 50 usuarios y 5 compras/s: p95 < 3 s |
| [`sobreventa`](escenarios/sobreventa.js) | Concurrencia — AC01 | 100 usuarios compiten por 10 unidades: exactamente 10 reservas, 90 rechazos `INV-STOCK-INSUFICIENTE` y vendible final 0 |
| [`sobreventa-por-sucursal`](escenarios/sobreventa-por-sucursal.js) | Venta por sucursal — AC-SEL-47, SEL-04 | 100 clientes compiten por 20 unidades de **una** sucursal con 1 a 3 líneas de la misma edición cada uno, mientras otra tiene stock: lo apartado nunca supera el vendible, la otra no se toca, solo 201, 409 o 503 |
| [`tope-por-origen`](escenarios/tope-por-origen.js) | Límite por origen — SEL-19, AC-SEL-19 (S2) | 10 orígenes × 12 cuentas reservan a la vez: exactamente 10 reservas por origen, el resto 429 `INV-LIMITE-EXCEDIDO` con `Retry-After`; un intento posterior del origen lleno sigue rechazado y un origen nuevo reserva. La latencia de la ráfaga se informa, no es umbral (`ORIGENES`, `INTENTOS`) |
| [`limites`](escenarios/limites.js) | Seguridad — límites de uso (API4) | Más de 100 solicitudes/min de un usuario: 429 con `Retry-After`; otro usuario no se ve afectado |
| [`resiliencia`](escenarios/resiliencia.js) | Disponibilidad — RNF03 | PostgreSQL pausado 25 s: el proceso sigue vivo, las operaciones fallan con 503 uniforme (nunca 500) y el servicio se recupera solo |
| [`rampa`](escenarios/rampa.js) | Escalabilidad (perfil de estrés, pausa de 0,5 s: evidencia de límite y degradación) | 50 → 100 → 250 → 500 → 1000 → 2000 usuarios virtuales por niveles, con p95 y errores por nivel (el techo medido del entorno acotado) |
| [`perfil-realista`](escenarios/perfil-realista.js) | Capacidad realista (RNF02) | 100 a 2 000 sesiones de lectores concurrentes (pausa de 5 a 30 s, media 15 s; 75 % catálogo, 18 % detalle, 5 % carrito, 2 % checkout) con el dimensionamiento fijo de producción: por nivel, p95 < 500 ms (disponibilidad), p95 < 3 s (reservar + confirmar) y < 1 % de errores; la curva de sesiones sostenibles **La corrida debe durar menos de 14 minutos**: las credenciales de cliente de la carga caducan a los 14 (el Inventario no admite más de 15); para más niveles, repartirlos en corridas (`NIVELES=2000 SEGUNDOS_FINAL=240` es una corrida de ≈ 5 min). |
| [`checkout-con-asistente`](escenarios/checkout-con-asistente.js) | Aislamiento del asistente — AC-ASI-19, ASI-20 (contra la **tienda**, ver abajo) | Checkout de la tienda (carrito y pantalla del checkout, 5/s, 30 compradores) primero solo y luego con 50 clientes consultando al asistente con el simulado lento: p95 con el asistente < 3 s y ≤ max(1 s, 5 × base), sin errores del checkout, ninguna consulta pasa de 35 s y los cupos llenos responden «ocupado» |

`disponibilidad-inventario.js` (raíz) es el script original de T25 de `inventario-fuentes`; los escenarios de `escenarios/` lo reemplazan en la evidencia.

## Cómo se ejecuta

```bash
bash tests/load/entorno/preparar-carga.sh          # secretos aleatorios, certificado, PostgreSQL + Inventario con límites, base migrada, servidor de claves
bash tests/load/ejecutar.sh disponibilidad         # o checkout-confirmacion | sobreventa | limites | resiliencia | rampa
bash tests/load/entorno/ajustar-limites.sh 0.6 0.4 # opcional: otros límites de CPU (Inventario, PostgreSQL) para medir su efecto
bash tests/load/entorno/bajar-carga.sh             # apagar (con -v borra la base)
```

Desde la venta por sucursal los escenarios que reservan declaran la sucursal en cada línea. Para medir en una máquina que ya tiene otro entorno de carga, usa un proyecto, una carpeta y unos puertos propios: `CARGA_PROYECTO` (nombre del proyecto de Docker y de sus contenedores, `bhcarga` por omisión), `CARGA_IMAGEN` (etiqueta de la imagen del Inventario), `CARGA_CARPETA` y, escritos de antemano en su archivo `env`, `POSTGRES_PORT` y `CARGA_PUERTO`.

Variables opcionales de `ejecutar.sh`: `FALLOS_DE_CACHE` (solo `perfil-realista`: fracción de las consultas consultivas que llega al Inventario, modelo de la caché del E-commerce, DD-54; 1 = sin caché), `PANEL=1` (exporta además el panel web integrado de k6 como `<escenario>-panel.html`), `DURACION`, `RITMO` (compras por segundo), `UNIDADES`, `COMPETIDORES`, `NIVELES`, `SEGUNDOS_POR_NIVEL`, `PENSAR_S` (pausa de cada usuario entre solicitudes; 0,5 s por omisión, `0` mide el peor caso) y `CARGA_FECHA` (carpeta de resultados) y, al levantar el entorno, `CARGA_REFERENCIAS_S` (memoria de referencias del Inventario, 5 s por omisión, DD-51; 0 la apaga).

**Requisitos:** Windows con Docker Desktop y Git Bash (los scripts usan `cygpath` y `docker`), Node (para emitir las credenciales de prueba) y .NET (migrar la base). En Linux o macOS habría que cambiar `cygpath -m` por la ruta directa.

### Checkout con el asistente cargado (`ejecutar-tienda.sh`)

El entorno de `entorno/` solo levanta el Inventario, así que `checkout-con-asistente` mide la **tienda** local de las pruebas E2E con su propio script: sesiones del sembrador de desarrollo (solo Development) y el proveedor simulado lento del asistente (la llave real nunca se usa en carga).

```bash
bash tests/e2e/entorno/preparar-entorno.sh && bash tests/e2e/entorno/sembrar-datos.sh
bash tests/e2e/entorno/arrancar-host.sh inventario &
# Un archivo fuera del repositorio con BABELHUB__Asistente__Adaptador='Simulado', BABELHUB__Asistente__Simulado__Modo='Lento' y BABELHUB__Asistente__Simulado__DemoraEnSegundos='40':
E2E_TLS=1 E2E_ENV_ADICIONAL=<ese archivo> bash tests/e2e/entorno/arrancar-host.sh ecommerce &
bash tests/load/ejecutar-tienda.sh checkout-con-asistente
```

Con otro proyecto y otros puertos (por ejemplo, si otra sesión corre E2E a la vez) se pasan `E2E_ENV_FILE` y `E2E_PUERTO_HTTPS` tanto al anfitrión como a `ejecutar-tienda.sh`. Variables del escenario: `CLIENTES_DEL_ASISTENTE` (50), `COMPRADORES` (30), `RITMO` (5 compras/s), `SEGUNDOS_BASE` (40), `SEGUNDOS_CON_ASISTENTE` (90), `PAUSA_DEL_ASISTENTE_S` (8: así cada cliente queda bajo su límite por minuto; sin pausa su origen acumula rechazos y la tienda le pide la verificación de persona, que es AC-ASI-33 y no lo que se mide aquí) y `DEPURAR=1` (muestra en la consola las respuestas que no esperaba). Cada corrida usa orígenes al azar de los rangos de documentación, y el resumen deja fuera los datos de la preparación (cookies y tokens de las sesiones de prueba).

## Cómo funciona el entorno (`entorno/`)

- **Fuera del repositorio:** los secretos son aleatorios, de esta máquina y viven en una carpeta hermana del repositorio (`…/babelhub-carga`; Docker Desktop no comparte `C:\Users\…\AppData`). El escáner de secretos no ve nada. Nada de esto es un dato real.
- **Sin Identidad real:** `servidor-de-claves.mjs` hace de Identidad solo en este entorno (comparte la red del contenedor del Inventario porque este acepta HTTP solo hacia la propia máquina): genera una clave ES256 efímera, publica su JWKS y las revocaciones, y emite credenciales de usuario de 14 minutos (un administrador y 2 200 clientes). El Inventario las verifica con su verificador real.
- **Credenciales de servicio** (cabecera `X-Credencial-De-Servicio`, más la de origen y el origen reenviado de un cliente distinto por usuario virtual) salen del archivo de entorno y se pasan a k6 por variables, nunca por la línea de comandos ni por los resultados.
- **Siembra** (`lib/comun.js`, `setup()` de cada escenario): por la propia Api, con el token del administrador: una fuente de recepción, ediciones nuevas y su mercadería en cada corrida (el stock inicial es exacto).
- La Api exige HTTPS entre servicios: Kestrel usa un certificado autofirmado y k6 corre con `insecureSkipTLSVerify`.

El contenedor del Inventario corre con `ASPNETCORE_ENVIRONMENT=Development` (como el entorno E2E): sirve el documento OpenAPI y permite HTTP hacia el E-commerce; **no** es una medición de `Production`, cuyo comportamiento de arranque seguro (modos y adaptadores reales) no entra en la carga.

## Alcance y límites de lo medido

- Se mide el **Inventario** (el servicio que concentra la concurrencia de stock); el tramo del E-commerce del checkout (carrito, pedido) se medirá cuando su Web esté completa. La pasarela no entra (RNF).
- La máquina de desarrollo no es la VM ARM de 1 OCPU: los números absolutos son de **esta** máquina con los límites de contenedor declarados; lo que demuestran son los umbrales, la ausencia de sobreventa, el 429/503 uniformes y el **techo relativo** (DOC-1). k6 corre en la misma máquina que el entorno y compite con él por CPU.
- Una corrida limpia exige la máquina en reposo (sin otras pruebas de integración ni E2E a la vez).
