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
| T05 | La espera de la disponibilidad baja de 800 a 500 ms (D02). Con 800 ms, el percentil 75 de 8 visitas en escritorio dio 2,59 s; con 500 ms, 2,03 s en escritorio y 2,26 s en teléfono. | Mitigación R04 del plan; 500 ms coincide con el p95 de RNF02. |
| T05 | La portada ya no pide la lista de sucursales al armar la página (`ContextoDePagina`, parámetro `conSucursales`). | No la usa y, con el Inventario lento, la página esperaba unos 10 s (MUE-14). |
| T05 | El libro destacado entra sin transparencia y la disponibilidad de una celda puede ocupar varias líneas (`app.css`). | La animación desde opacidad 0 retrasaba el LCP 1,5 s; la etiqueta «No se puede confirmar ahora» causaba desplazamiento horizontal a 375 px. |
| T05 | AC-MUE-12 se mide en el percentil 75, con el servidor caliente y compresión en el borde (`entorno/borde-con-compresion.mjs`). Sin compresión, por HTTP o HTTPS locales, el LCP sale entre 2,9 y 3,0 s: **no cumple** en esa condición. | WEB-21 es percentil 75 y el diseño comprime en el borde; `infra/nginx` todavía no la configura (hallazgo). |
| T05 | Primera visita a la portada y luego al catálogo: 37 solicitudes (21 portadas), sin rechazo; no se escala el hallazgo del cupo por portada. La solicitud 61 de un origen en un minuto se rechaza con su espera. | SEG-18, plan §6. |
| Cierre | El rechazo por límite se pinta con una página fija (sin sesión, menú ni guiones) para quien navega; el punto de extensión `IPantallaDeLimite` va en `ManejoDeErrores.cs` de ambos servicios. | WEB-24 con el mínimo trabajo justo cuando hay que ahorrarlo; las dos copias del archivo deben ser idénticas. |
| Cierre | Una página espera a lo más 1 s la lista de sucursales (la consulta sigue en segundo plano); un permiso del personal sin ninguna lista conocida espera a la consulta. | WEB-21 sin negar a un encargado legítimo mientras la lista carga (revisión de seguridad). |
| Cierre | Nginx comprime solo las direcciones que, tal como llegan, son de un archivo de `/css`, `/js`, `/lib` o `/img`; sus errores los responde él con cabeceras de seguridad. | BREACH: ninguna página ni respuesta de la API se comprime. |
