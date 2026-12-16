# Relevo: textos de la v0.1.8 (T17, T18 y T23 de `asistente-compra-ia`)

Rama `claude/ecstatic-goodall-1ac191`. Fecha: 2026-12-16. Sin `push` ni commit: los textos esperan la aprobación de la persona responsable (T17 y T18 la exigen; un relevo de la coordinación no cuenta como aprobación). T23 está hecha.

## Qué hay

| Pieza | Dónde | Estado |
| :--- | :--- | :--- |
| Ayuda del asistente (T17) | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Infrastructure/Asistente/Ayuda/ayuda-del-asistente.md` | Borrador para aprobar. Versión `2026-12-16-6fb272b1`. Nueve secciones con su pantalla, sin plazos ni cifras propias. Formato acordado con el carril de T13: título, `Publicada: AAAA-MM-DD`, y por sección `## [id] Título`, `Pantalla: /ruta` y párrafos. La referencia fijada la guarda T13 en `tests/integration/BabelHub.IntegrationTests/Asistente/AyudaDelAsistenteTests.cs` (clase `VersionDeReferenciaDeLaAyuda`, hoy `2026-12-16-6fb272b1`; recurso `BabelHub.Ecommerce.Asistente.ayuda-del-asistente.md`). Sus pruebas exigen secciones con `/legal/cambios-y-devoluciones` y `/legal/privacidad`, y que `[devoluciones]` nombre «Cambios y devoluciones». |
| Política de privacidad (T18, D15) | `Web/Textos/privacidad.txt` | Borrador para aprobar. Versión `2026-12-16-3c72e111`. Apartados 6 (avisos por correo y WhatsApp) y 7 (asistente) nuevos; apartado 5 corregido (los avisos de pago no llevan importe ni enlace); 11 y 13 actualizados. |
| Términos y «Cambios y devoluciones» | `Web/Textos/terminos.txt`, `reembolso.txt` | Solo formato (títulos pegados al párrafo anterior); contenido idéntico. Versiones `2026-12-16-d8526627` y `2026-12-16-07e34888`. |
| Prueba de AC-ASI-29 | `tests/integration/.../Web/PoliticaDePrivacidadDeLaV018Tests.cs` | Verde. Más una prueba de AC-COM-12 en `ContenidoLegalDeLaTiendaTests` que impide volver a pegar títulos. |
| Publicación | Bloque para la guía de despliegue, entregado al carril de despliegue (nota `guia-publicar-textos-v018.md` de la carpeta de notas de la coordinación) | Los tres textos se publican juntos en `identidad.versiones_de_textos` antes de levantar la tienda, con la orden de §15.9, paso 6 b, y los valores de `versiones-de-referencia-de-textos.json`. Esta rama solo cambia §15.2 de la guía (T23). |
| Documentación (T23) | `docs/` (01, 02, 03, 04, 05) e `infra/` (comentarios) | Hecha. Apagado de emergencia en `docs/05-seguridad/07` §6.2. |

## Decisiones tomadas con la opción recomendada (piloto automático de la persona, 2026-12-16)

1. **Términos y reembolso**: se corrigió el formato en la misma publicación (una sola aceptación). Su último apartado sigue diciendo «la primera que nombra a Mercado Pago»: no se tocó el contenido.
2. **Teléfono remitente de WhatsApp**: la política dice que «puede conservar los mensajes enviados» (veraz hoy). Activar los mensajes temporales es una acción de operación que queda para la persona.
3. **País de Anthropic**: la política dice que guarda en EE. UU. y puede procesar en otros países (`inference_geo` por defecto). Fijarlo en `us` (+10 %) queda como decisión de la persona (D07).
4. **Número ajeno que recibe avisos**: se remite a los datos de contacto del pie (la única vía que tiene alguien sin cuenta).

## Pendiente para la persona

- Aprobar o corregir la ayuda y la política (si cambia un cuerpo, cambia su huella: actualizar `versiones-de-referencia-de-textos.json` y la constante de T13).
- Revisión legal y hechos de Anthropic a volver a contrastar: filas del 2026-12-16 en `progress/hallazgos.md`.
- La rama no incorpora todavía `main` (`a8484b44`, WhatsApp): `main` toca la guía, `infra/docker-compose.ventas.yml` y `progress/hallazgos.md`, que aquí tienen cambios sin commit. Fusionar después del commit.
