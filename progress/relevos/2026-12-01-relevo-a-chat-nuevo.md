# Relevo de la coordinación a un chat nuevo (2026-12-01)

Léelo junto con `AGENTS.md` y la memoria del proyecto. Sustituye, como estado vigente, a `coordinador.md` y a `progress/coordinacion.md` §5.

## 1. Estado publicado

| Qué | Estado |
| :--- | :--- |
| `main` (local y GitHub) | `ae6f9fe7`, etiqueta `v0.1.5`; lanzamiento 46271381617 terminado con éxito |
| Tienda | La persona la desplegó con `v0.1.5` (`https://babel-hub.shop`, gestión en `https://gestion.babel-hub.shop`) |
| Carga de stock | **Completa.** Comprobado el 2026-12-01 en el catálogo público: 184 obras, todas «En N sucursales», ninguna agotada |
| Versiones previas | `v0.1.4` publicada y reemplazada. El lanzamiento de `v0.1.3` (46109092197) sigue en espera: cancelarlo, no aprobarlo |

**Al desplegar:** purgar la caché de Cloudflare ya no es imprescindible desde `v0.1.5` (los archivos fijos llevan versión), pero la guía §15.7 manda dar de baja las obras de ejemplo, copiar portadas y cargar catálogo y stock.

## 2. Sesiones y ramas

Ninguna sesión está trabajando; no hay nada que forzar. Las de `v0.1.4` y `v0.1.5` terminaron.

| Sesión o rama | Qué queda |
| :--- | :--- |
| «Guía en vivo» `local_49bd6f45-4a3c-4f69-b5c1-a11239098077` | Lleva todo el despliegue. Su última pregunta (el registro del stock) ya no hace falta: la tienda muestra el stock completo. Su rama `claude/affectionate-leavitt-151490` tiene 3 commits sin integrar (ensayo de R2, política del almacén y un arreglo de `scripts/almacen.sh`, del 26 y 27-11): revisar y llevar a `main` |
| `claude/mercado-pago` | Investigación de la pasarela, DD-212 y DD-213, y este relevo. Sin subir |
| `claude/cierre-boletas-7a0129` (`888995eb`) | Número de comprobante (DD-203) preparado, sin aprobar ni programar; deja `identidad-seguridad` en `Draft`: no fundirlo sin retomarlo |
| Worktrees `pantallas-paneles-8432b2` y `sleepy-haslett-3c1587` | Cambios sin confirmar ya rehechos en las sesiones de cierre; descartables solo con permiso de la persona |
| Checkout principal `D:\Trabajo\BabelHub` | Rama antigua `claude/evidencias-sprint2`, con `.claude/launch.json` modificado y `prototype/v/` sin seguimiento (no tocar). Para trabajar, crear un worktree desde `main` o desde `claude/mercado-pago` |
| PR abiertos | Solo de Dependabot (varios con saltos mayores: .NET 11, PostgreSQL 19, n8n 2): no fundir sin revisar |

## 3. Pendiente, en orden recomendado

1. **Región en el checkout (grave, antes de usar la compra).** El campo solo acepta `lima`, `arequipa`, `la-libertad`, `cusco`, `piura` o `ayacucho`, en minúsculas. Propuesta: lista desplegable de las regiones con despacho. La persona pidió además valorar cascada región, provincia y distrito, y direcciones guardadas (datos personales: política de privacidad nueva); recomendación: juntas, después. No ha decidido.
2. **Mercado Pago** (`docs/02-arquitectura-de-software/08-investigacion-pasarela-mercado-pago.md`, DD-212 y DD-213): primero una prueba corta (permisos CSP, Yape en el Payment Brick, consulta de un pago por referencia propia); después reabrir `ecommerce-pagos`, planificar y programar. Revisar AD17 y RC04.
3. **Frase de libros digitales (COM-09):** la portada dice que se venden y no hay ninguno.
4. Verificar y cerrar las specs de `v0.1.5` que siguen `InProgress`.
5. Número de comprobante (DD-203) y reaplicación de supresiones al restaurar un respaldo (hallazgo Importante heredado).
6. Hallazgos abiertos en `progress/hallazgos.md`; revisión visual de la aplicación por la persona; etiqueta `sprint-2` nunca confirmada.

## 4. Cómo trabaja esta persona

- Español y conciso; preguntas cortas con opciones y recomendación.
- Nunca `push`, etiquetas ni publicar sin que lo pida («verifica y publica»). Publicar: rama, PR, CI en verde, `git push origin <sha>:refs/heads/main`, etiqueta anotada; el lanzamiento pide dos aprobaciones suyas.
- Si aprueba un prototipo o un diseño, confirmarlo antes de implementar.
- Cuida el uso semanal (se renueva los miércoles a las 02:00, hora local); sesiones nuevas y pequeñas gastan mucho menos que una larga.
- No tocar el proyecto CETPRO ni contenedores `bhcarga-*`. Docker lo abre la persona.
- Ningún secreto ni credencial en chats, repositorio o registros. Las credenciales de prueba de Mercado Pago ya las tiene ella: van en variables de entorno locales y en los secretos de las VMs.
