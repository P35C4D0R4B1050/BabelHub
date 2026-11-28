---
spec: web-muestrario-de-portada
---

# Decisiones de implementación — Muestrario de la portada

Complementan [`decisions.md`](decisions.md), que forma parte de la huella del plan aprobado.

| Tarea | Decisión | Motivo |
| :--- | :--- | :--- |
| T02 | Los dos motivos de alerta se agregan también a `BabelHub.Shared` (`MotivosDeAlertaDeAuditoria`) y a la copia del catálogo del Inventario. El plan §2 decía «Shared: nada». | Las pruebas de contrato de cada servicio exigen que el catálogo y la lista compartida coincidan, y `CopiasDeAdaptadoresTests`, que ambas copias sean idénticas. |
| T02 | La lectura de la portada es un puerto propio (`ILecturasDeLaPortada`), aparte de `ILecturasDelCatalogo`. | El plan lo permite y no obliga a cambiar los demás consumidores del puerto existente. |
| T02 | El registro de fallas (`IRegistroDeFallasDeLaPortada`) acota a la vez el registro técnico y la alerta, y publica sin el contexto de ejecución de la solicitud. | D04 y hallazgos del 2026-11-28: no heredar su transacción, su actor ni su cancelación; la entrada del registro sí hereda el `traceId`. |
| T03 | Sin índice ni migración: `EXPLAIN ANALYZE` de la serie y de las categorías da menos de 1 ms con 200 obras y unos 17 ms y 26 ms con 10 000 (lectura secuencial y ordenación). | Plan §3: el índice solo si el plan de consulta lo pide. |
| T04 | La celda de un libro pasa a una vista parcial (`_CeldaDeObra`) que usan el catálogo y la portada; en la portada el título es de nivel 3. | La tarjeta de la portada es la del catálogo, con el mismo precio y disponibilidad (MUE-06). |
| T04 | El subtítulo de «Disponibles al instante» es «Libros digitales en venta e impresos con stock confirmado.» en lugar del texto del prototipo («Sin esperar despacho…»). | La spec §5 prohíbe prometer entrega inmediata o sin envío para un impreso. |
| T04 | Las colecciones muestran su nombre y su número de obras, sin los textos descriptivos del prototipo. | No hay de dónde sacarlos sin curaduría (DD-178) y no se inventan. |
| T04 | Con alguna impresa de las tarjetas sin respuesta actual, la portada muestra el mismo aviso que el catálogo. | MUE-10: la disponibilidad se muestra según CAT-12. |
| T04 | Un solo juego de textos y botones en el héroe (el prototipo los repite para el teléfono). | Evita enlaces duplicados; el orden del documento es título, destacado, acciones y estante. |
