# Relevo: textos legales con Mercado Pago (PAG-63, AC-PAG-55)

Rama `claude/nervous-greider-86a672`. Fecha: 2026-12-04. Sin `push`. Primero se commiteó un borrador con 25 marcas (`dcd7a661`); después la persona decidió lo suyo, `main` (`9345eed8`) se fusionó en la rama y se quitaron todas las marcas. **Los textos no llevan marcas, pero la revisión por un abogado sigue pendiente** (`progress/hallazgos.md`, filas del 2026-12-04). No se cambió ninguna spec ni `AGENTS.md`, y `ecommerce-pagos` no pasa a Done.

## Qué cambia respecto de `main`

| Archivo | Cambio |
| :--- | :--- |
| `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Infrastructure/Web/Textos/privacidad.txt` | Apartado «5. Tu pago con Mercado Pago» (procesador, datos que se le envían, datos que van directo del navegador, huella y telemetría del SDK, lo que BabelHub **no** guarda), plazos de los datos de pago, derechos ante Mercado Pago, cookies de terceros, transferencia internacional (Ley N.° 29733) y aceptación de las cuentas existentes. 11 apartados. |
| `…/Textos/terminos.txt` | «Compras y pagos» con Mercado Pago (tarjeta o Yape, cobro único en soles y una cuota, pago pendiente 30 min, aprobado tarde, cobro en verificación); recomendación sobre el medio de pago; remite a privacidad; aceptación de las cuentas existentes. |
| `…/Textos/reembolso.txt` | «4. Cancelaciones y anulaciones de un pedido» y «5. Cómo se devuelve el dinero» (por Mercado Pago, mismo medio, «puede tardar hasta 10 días hábiles»; pendiente si no hay saldo o pasaron 90 días, PAG-65). Los plazos de Devoluciones no cambian. |
| `tests/integration/BabelHub.IntegrationTests/Web/versiones-de-referencia-de-textos.json` | `terminos` `2026-12-04-bfa5f6f7`, `privacidad` `2026-12-04-24859938`, `reembolso` `2026-12-04-1f9c6c4d`. Cambian con cada edición de un cuerpo (la prueba de AC-COM-13 dice la huella). |
| `docs/07-proceso-de-desarrollo/08-guia-primer-despliegue.md` | §15.8 (fila «Textos legales», etapa B punto 2 y bloque «Publicar los textos legales con Mercado Pago» con la comprobación de marcas y la orden SQL de las tres versiones) y §15.1, punto 1 ter. |
| `progress/hallazgos.md` | Dos filas: revisión legal pendiente (dueño: persona responsable; antes de cobrar en Production) y datos del comercio. |

## Decisiones de la persona (2026-12-04)

- Datos del comercio: **no se escriben** en los textos; remiten al pie y a Contacto (`BABELHUB__Contacto__*`). Es un proyecto académico: solo se pueden aportar datos personales (nombre del titular, correo y domicilio o ciudad de contacto; RUC solo si lo hubiera).
- Reembolso: se indica un plazo, «puede tardar hasta 10 días hábiles desde que lo pedimos a Mercado Pago» (no verificado con Mercado Pago ni con los bancos).
- Datos de pago: se conservan **dos años** (como el pedido), luego se separan de la persona.
- Medio de pago: solo una **recomendación** («te recomendamos pagar solo con…»), no una condición.
- Sin enlaces a los términos de Mercado Pago (se nombran y se remite a su sitio); basta aceptar la política para la transferencia internacional (sin casilla propia: una casilla exigiría reabrir la spec de pagos).
- Fecha de vigencia: no se escribe en el texto; la fija `vigente_desde` al publicar la versión (orden de la guía).

## Redacción neutra en lo que solo un abogado puede decidir

Los textos no afirman la sociedad ni el país de Mercado Pago, su plazo de conservación, lo que guarda su SDK (dicen solo «puede guardar»), la inscripción del banco de datos, la Autoridad Nacional de Protección de Datos Personales, la jurisdicción ni un plazo máximo de reembolso, ni prometen una alternativa cuando Mercado Pago no puede devolver el dinero (dicen solo que la administración se comunica contigo). Todo eso está listado en `progress/hallazgos.md`.

## Trampas

1. **Los textos viajan dentro de la imagen.** La imagen que cobre debe llevar estos cuerpos y la versión en la base debe ser la del archivo de referencia (orden SQL de la guía, **antes** de desplegar la tienda); si no, el cuerpo mostrado y la versión informada por Identidad no coinciden (COM-15).
2. Al editar un cuerpo, la prueba de AC-COM-13 falla y da la huella nueva: la huella es el SHA-256 de los bytes con saltos `LF` (`sha256sum`, 8 primeros caracteres) y va en el archivo de referencia.
3. `prototype/ui-v2/tienda/legal.html` ya nombraba a Mercado Pago con otra redacción; es prototipo y no se tocó.
4. `docs/05-seguridad/04-privacidad-y-datos-personales.md` sigue diciendo «a confirmar» en retención y ubicación de Mercado Pago hasta que el abogado revise.
