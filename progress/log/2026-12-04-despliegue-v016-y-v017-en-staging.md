# 2026-12-04 — Despliegue de `v0.1.6` y `v0.1.7` en `Staging` (sin cobrar), carril «Guía en vivo»

## Qué se hizo

- **`v0.1.6` (etapa A de la guía §15.8).** Las dos VMs pasaron de `v0.1.5` a `v0.1.6` (`23ca51a4`). Antes: respaldo bajo demanda e `intenciones_pendientes=0`. Migraciones del E-commerce sin errores (15 pasos); la base del Inventario no cambió (7 pasos). Comprobado: `/` da 200, sin «Pagos simulados», ficha con pestañas, portada real en el carrito, dirección en cascada con código postal y el pago cerrado. Caché de Cloudflare purgada.
- **`v0.1.7` (etapa A de la guía §15.9).** Las dos VMs pasaron a `v0.1.7` (`2c65f595`) con `ASPNETCORE_ENVIRONMENT="Staging"` y `BABELHUB__Pagos__Pasarela="ninguna"` (sin credenciales de pago en ninguna). Orden seguida: código en las dos VMs, respaldo, `intenciones_pendientes=0 pedidos=0`, detener tienda y gestión, comprobar secretos, `desplegar.sh inventario`, **publicar los textos legales** y `desplegar.sh ventas --sin evolution-api`.
- **Textos legales publicados** (versiones del archivo de referencia de la etiqueta, leídas en la VM): términos `2026-12-04-bfa5f6f7`, privacidad `2026-12-04-24859938`, reembolso `2026-12-04-1f9c6c4d`. Todas las cuentas deben aceptarlos de nuevo. Los publicó la persona el 2026-12-04, antes de levantar la tienda.
- **Comprobaciones de `v0.1.7`:** `/` 200, `data-bh-pagos-simulados` 0, `/legal/privacidad` nombra a Mercado Pago, pestañas de la ficha presentes, pago cerrado y **correo de verificación real recibido** al crear una cuenta real.
- **Purga de lo de prueba** (`cuenta-de-prueba --purgar`): `1 cuenta(s) de prueba canceladas`, sin errores. Es la primera corrida en la VM.
- **Guía:** nuevas §15.8 (`v0.1.6`) y §15.9 (`v0.1.7` y paso a `Production`) y la subsección «Activar avisos». Digests de `v0.1.7`: `ecommerce@sha256:1ef660e9…01a2`, `inventario@sha256:82c2a67c…cb5`, `postgres@sha256:8163fee8…58d9`.

## Decisiones

- Mercado Pago real va con `v0.1.7` y no con `v0.1.6` (las etiquetas solo avanzan): `v0.1.6` respondería siempre 401 a los avisos por la marca de tiempo en segundos (corregida en `33b9ecaa`).

## Lo que no se comprobó

- Las líneas `respaldos: subido …` de los respaldos previos no se pegaron en el chat (la persona confirmó de palabra que se hicieron).
- El regreso a la versión anterior no se probó.

## Pendiente

- **Etapa B (`Production`)** de la guía §15.9: ensayo de restauración T01 con resultado `Converge`, vigilante externo de `/health/live`, revisión de R2 (2026-12-05 y 2026-12-12), revisión legal y credenciales de producción (las escribe la persona), y la decisión de cobrar sin Safari real.
- Avisos de Mercado Pago (opcionales, tras el primer cobro).
- WhatsApp/n8n/Evolution y el asistente, en versiones posteriores.
