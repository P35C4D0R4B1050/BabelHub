# Relevo: borrador de textos legales con Mercado Pago (PAG-63, AC-PAG-55)

Rama `claude/nervous-greider-86a672` (cortada de la integración de la v0.1.6). Fecha: 2026-12-04. Sin `push`. **Es un borrador**: la redacción final es decisión de la persona responsable y la revisión legal necesita abogado. No se cambió ninguna spec ni `AGENTS.md`, y `ecommerce-pagos` no pasa a Done.

## Qué cambia

| Archivo | Cambio |
| :--- | :--- |
| `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Infrastructure/Web/Textos/privacidad.txt` | Apartado nuevo «5. Tu pago con Mercado Pago» (procesador, datos que se le envían, datos que van directo del navegador, huella y telemetría del SDK, lo que BabelHub **no** guarda); plazos de los datos de pago; derechos ante Mercado Pago; cookies de terceros; transferencia internacional (Ley N.° 29733); aceptación de las cuentas existentes. Renumerado a 11 apartados; «la pasarela» pasa a «Mercado Pago» y desaparece «Cuando se habilite el pago en línea». |
| `…/Textos/terminos.txt` | «Compras y pagos» con Mercado Pago (tarjeta o Yape, cobro único en soles y una cuota, pago pendiente 30 min, aprobado tarde, cobro en verificación); titular del medio de pago; remite a privacidad; aceptación de las cuentas existentes. Desaparece «El pago en línea se habilitará próximamente». |
| `…/Textos/reembolso.txt` | Apartados nuevos «4. Cancelaciones y anulaciones de un pedido» (PED-17, PED-22, PED-27, PAG-15, PAG-20) y «5. Cómo se devuelve el dinero» (por Mercado Pago, mismo medio; pendiente si no hay saldo o pasaron 90 días, PAG-65; nota de anulación). Los plazos de Devoluciones no cambian. |
| `tests/integration/BabelHub.IntegrationTests/Web/versiones-de-referencia-de-textos.json` | Versiones nuevas: `terminos` `2026-12-04-cae8eba8`, `privacidad` `2026-12-04-0b23c5a7`, `reembolso` `2026-12-04-6b8172ea`. **Cambian con cada edición de un cuerpo** (la prueba de AC-COM-13 dice la huella nueva). |
| `docs/07-proceso-de-desarrollo/08-guia-primer-despliegue.md` | §15.8: fila «Textos legales» (ya no «el código no cambia la versión»), etapa B punto 2 y un bloque nuevo «Publicar los textos legales con Mercado Pago» (comprobar que no quedan marcas, fijar versiones, la orden SQL con las tres versiones y lo que la app hace sola); §15.1, punto 1 ter. |

## Cómo se pide de nuevo la aceptación (lo que la app ya hace)

No hay código nuevo. Al subir `identidad.versiones_de_textos` (orden de la guía): al ingresar o renovar la sesión se pide aceptar (IDE-43, WEB-41); hasta aceptar, la cuenta ve su cuenta y sus pedidos, pero no inicia pagos ni hace cambios sensibles (IDE-58, CAR-36, PAG-31); y el checkout guarda versión y fecha aceptadas (CAR-22). PAG-37 no fuerza la versión (solo siembra una base vacía). Los textos lo cuentan en su último apartado.

## Marcas por resolver (25)

`[DECISIÓN DE LA PERSONA]` = negocio o redacción; `[REVISIÓN LEGAL]` = abogado. Buscar con:

```bash
grep -n -E '\[(DECISIÓN DE LA PERSONA|REVISIÓN LEGAL)' src/BabelHub.Ecommerce/BabelHub.Ecommerce.Infrastructure/Web/Textos/*.txt
```

| Texto | Decisión de la persona | Revisión legal |
| :--- | :--- | :--- |
| Privacidad | Razón social, RUC y domicilio del titular del banco de datos; enlazar los términos y la política de Mercado Pago; confirmar los dos años de los datos de pago; si la aceptación basta o hace falta una casilla propia antes de pagar; fecha de vigencia | Inscripción del banco de datos; sociedad, país y rol (encargado o responsable) de Mercado Pago; su plazo de conservación y base legal; obligación contable o tributaria de conservar más; cómo se ejercen los derechos ante Mercado Pago y la Autoridad Nacional de Protección de Datos Personales; qué guarda el SDK en el navegador (cookies); países de tratamiento, nivel adecuado, base (consentimiento o ejecución) y declaración del flujo transfronterizo |
| Términos | Razón social, RUC y domicilio del comercio; condición de titular del medio de pago; plazo para un pago en verificación; fecha de vigencia | Si el Código del Consumidor exige mostrar los datos del comercio aquí; aceptación de los términos de Mercado Pago; jurisdicción de controversias |
| Reembolso | Mantener la anulación de un impreso no recogido y su plazo; plazo de acreditación (o sin promesa); alternativa cuando Mercado Pago no puede devolver; fecha de vigencia | Plazo máximo de reembolso en la norma del consumidor; validez de la alternativa |

## Lo que no se afirma porque no está confirmado

Retención y país de Mercado Pago, cookies o almacenamiento del SDK, rol de Mercado Pago, plazo de acreditación del reembolso y los datos de la sociedad del comercio. Los textos lo dicen así o lo dejan marcado; no se inventó ningún dato.

## Trampas para quien lo termine

1. **Los textos viajan dentro de la imagen.** Con las marcas puestas, cualquier imagen que incluya estos cuerpos las **muestra a los clientes** en `/privacidad`, `/terminos` y `/reembolso`, y la versión en la base seguiría siendo la anterior (COM-15). Por eso esta rama **no debe fusionarse** en lo que se etiqueta como `v0.1.6` hasta que las marcas estén resueltas; si la etiqueta ya existe, la etapa B de Mercado Pago usa la siguiente.
2. Resueltas las marcas, la prueba de AC-COM-13 falla: fija las versiones nuevas (`AAAA-MM-DD-<huella>`) en el archivo de referencia. La huella es el SHA-256 de los bytes del archivo con saltos `LF` (`sha256sum`, 8 primeros caracteres).
3. Los textos de `prototype/ui-v2/tienda/legal.html` ya nombran a Mercado Pago con otra redacción; el prototipo no es de producción y no se tocó.
4. `docs/05-seguridad/04-privacidad-y-datos-personales.md` sigue diciendo «a confirmar» en retención y ubicación de Mercado Pago: se cierra cuando la persona y el abogado confirmen lo marcado.
