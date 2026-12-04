# Relevo de la integración v0.1.6

Rama `claude/v016-integracion-49d62d` (cortada de `main` en `ae6f9fe7`, v0.1.5). Sin `push`, sin etiqueta `v0.1.6` (la crea la persona) y **sin fusionar en `main`**. Última actualización: 2026-12-04. Las fusiones están hechas; los cambios de esta sesión (CHANGELOG, hallazgos, este relevo, AM56 y tres comentarios) quedan **sin commit** hasta que la persona confirme.

## Qué se integró y en qué orden

1. `claude/ubigeo-v016-cf2f78` (dirección en cascada región → provincia → distrito con código postal, `tools/GeografiaPeru`, `NOTICE`, migraciones compatibles). Ya traía los dos commits de `claude/region-lista-732946`: no se duplicó.
2. `claude/ficha-v016-a39382` (ficha con pestañas y la edición de `AGENTS.md` §6, en su commit propio, intacta).
3. `claude/carrito-portada-v016-ca5d08` (portada real en las líneas del carrito).
4. `claude/mercadopago-v016-78c35a` (Mercado Pago reemplaza a Culqi; spec `ecommerce-pagos` Approved y plan Planned).
5. `cherry-pick` de `4200be75`, `317db4ef` y `1aa468e0` de `claude/affectionate-leavitt-151490` (retención de `almacen.sh` y guía).

Orden elegido: primero lo que más archivos comparte con el resto (ubigeo, que incluye Región), luego las ramas pequeñas y, al final, Mercado Pago, que es la más grande y choca con ubigeo en Pagos. No se integraron `whatsapp-v017` ni `asistente-v017`.

## Conflictos y cómo se resolvieron

- **Bitácoras** (`CHANGELOG.md`, `aprobaciones.md`, `hallazgos.md`): se conservaron ambos lados. En `aprobaciones.md` las filas de Mercado Pago quedan después de las de ubigeo, así que la última fila de `ecommerce-pagos` (spec y plan) es la suya. `specs/TRACEABILITY.md` se regeneró con `SpecCheck --write-matrix`.
- **`ecommerce-pagos` (spec, plan, tareas):** ubigeo solo había añadido un paréntesis aclaratorio a PAG-27, PAG-30 y AC-PAG-23 y una sección «Dirección en cascada» con T70 a T72 (numeración que choca con T70 de Mercado Pago). Se tomó el texto aprobado de Mercado Pago **íntegro**, así sus huellas siguen vigentes (`SpecCheck` 0 errores, 0 avisos). El comportamiento de ubigeo queda cubierto por CAR-54 (define «dirección de entrega» para todo el sistema) y la parte de Pagos se documentó en `specs/ecommerce-pagos/decisiones-de-implementacion.md`. El código de ubigeo en Pagos se fusionó sin conflictos.
- **`docs/05-seguridad/04-privacidad…`:** se conservó la fila del operador logístico de ubigeo (con distrito, provincia, región y código postal) y la fila de Mercado Pago (sin la de Culqi).
- **`tests/e2e/entorno/arrancar-host.sh`:** versión de Mercado Pago (los mismos puertos propios más `E2E_ENV_ADICIONAL`).
- **`specs/ecommerce-catalogo/decisiones-de-implementacion.md`:** se conservó la sección de la ficha y la fila T05 de la portada.
- Auto-fusionaron sin conflicto, con revisión: `bh.js` (conviven el manejo de portada rota y la leyenda de pestañas), `ModelosDelCarrito.cs`, `DoblesDelCarrito.cs`, `ContratosDePagos.cs`, `DefinicionDePagos.cs`, `RepositorioDePagosPostgres.cs`.
- **Corregido tras la revisión:** el identificador **AM54 estaba duplicado** (la cascada de ubigeo y el script de Mercado Pago); la amenaza de la cascada pasa a **AM56** y se mueve al final de la tabla. Tres comentarios de CAR-55 ya no dicen que las regiones salen de las sucursales.

## Resultados (sobre la rama integrada)

| Comprobación | Resultado |
| :--- | :--- |
| `dotnet build BabelHub.sln -warnaserror` | 0 avisos, 0 errores (también tras los últimos cambios) |
| `SpecCheck` | 30 specs, 0 errores, 0 avisos |
| Unitarias | E-commerce 6 458, Inventario 2 580, geografía 9 (+31 de CoverageCheck y 23 de SpecCheck), todas en verde |
| Arquitectura | 307 de 307 |
| Integración completa (Docker, Testcontainers) | 6 458 correctas, 8 omitidas, 2 fallos del Inventario que pasan solos (11 de 11): `UnParametroMalEscritoSeExplicaSinRepetirSuValor` (el `traceId` aleatorio contiene «abc») y `VeinteSugerenciasNoRestanCupoGeneral…` (429 que no llegó bajo carga). Ninguna rama toca ese código; registrado en `hallazgos.md` |
| E2E (entorno propio `bhinteg016`, hosts 9543/9544/9182; ya apagado) | Cascada 15/15; `carrito-sembrado` 39/39; `compra-y-pedido` 9/9; `dos-sucursales` 3/3; `comprobantes` 6 (3 omitidas); `aviso-de-simulacion` 9/9; `carrito-fusion` 3/3; ficha 26 (4 omitidas con motivo); `catalogo-publico` 15; `humo` 9/9 en limpio; Mercado Pago simulado 7 por proyecto (escritorio, teléfono y WebKit, 1 omitida); pago con el simulador 8 (24 omitidas) |
| E2E con fallos | `gestion-de-pedidos` en WebKit agota los 30 s (dos corridas), y varios casos de `pago` y `pago-mercadopago` fallaron una vez por el stock de Ayacucho compartido; con una siembra por proyecto pasan. Detalle en `hallazgos.md` |
| Revisión visual (Playwright con capturas, claro y oscuro, escritorio y 375 px) | Ficha con pestañas, carrito y checkout con la cascada y la atribución: sin desborde horizontal; la portada del carrito muestra el marcador porque el entorno no sembró portadas |
| `arch-reviewer` y `security-reviewer` | Sin Bloqueantes; un Importante (AM54 duplicado), corregido; los Menores van a `hallazgos.md` |

## Lo no comprobado

- **Portada real del carrito sobre la rama integrada:** el entorno no tenía el almacén de objetos con portadas (la rama de la portada ya la comprobó sobre `/carrito` real en su entorno propio).
- Safari real y lector de pantalla real (WebKit de Playwright sí). Firefox no inicia en este equipo.
- Mercado Pago contra la sandbox real (se omiten 6 pruebas sin credenciales; el carril ya cerró T65 con lo comprobado) y el Brick real con la CSP obligatoria.
- `spec-verify` de las specs reabiertas (`ecommerce-pagos`, carrito, pedidos, envíos, `web-base`) y la batería de `Guiones` del flujo `operacion.yml`.
- No se corrió `dotnet test` de toda la solución en un solo comando: se corrieron por separado unitarias, arquitectura e integración.

## Pendientes para el despliegue y decisiones de la persona

1. **Aviso real de Mercado Pago (S8):** URL pública HTTPS y el secreto de webhooks (`BABELHUB__Integraciones__mercadopago__Secreto`); no fijarlo en Production hasta cerrar S8.
2. **Safari real** (Brick y fichas con pestañas).
3. **Textos legales de PAG-63** antes de `Production` (y declarar la transferencia internacional a un tercero, Ley N.° 29733).
4. **`AGENTS.md` §8** (mapa del repositorio) y **RF04/RF15 de `docs/01`** (cobertura nacional, cascada y código postal): las decide la persona; el carril de ubigeo los dejó señalados.
5. **Licencia del catálogo derivado** (`progress/hallazgos.md`, T70): confirmar la redistribución con atribución CC BY 4.0 a codigopostal.pe, MTC y GeoNames y decidir si se nombra al INEI en `NOTICE`, en el pie de `/checkout` y en el JSON (hoy no figura). `NOTICE` no viaja en la imagen Docker.
6. Despliegue desde `v0.1.5`: migraciones antes de la aplicación y **sin intenciones de pago pendientes** (Carrito §12.6); las variables de Mercado Pago ya figuran en `infra/secretos-requeridos.txt` (PAG-62). **La guía de despliegue no tiene aún una sección «Actualizar a `v0.1.6`»** (la última es §15.7, `v0.1.5`): falta escribirla con los pasos de migración, Mercado Pago y el catálogo geográfico.
7. Menores abiertos de las revisiones (`hallazgos.md`, filas del 2026-12-04).

## Trampas del entorno E2E (para quien repita)

- El proyecto Docker `bhinteg` ya existía con un volumen del 2026-11-28 y otra contraseña: se usó `bhinteg016`; no se tocó el volumen viejo.
- Una siembra por archivo **y por proyecto** (el stock de Ayacucho son 8 unidades); `humo-del-entorno` y las compras fallan con 429 tras muchas corridas del mismo origen.
- La ficha exige `E2E_FICHA_SEMBRADA=1`; Mercado Pago simulado exige `E2E_PASARELA=mercadopago` y reiniciar el host de la tienda con `E2E_ENV_ADICIONAL` (`mercadopago-falso.sh`).
- Los `node_modules` de `tests/e2e` se copiaron del worktree de Mercado Pago (mismo `package-lock.json`; Git los ignora).
