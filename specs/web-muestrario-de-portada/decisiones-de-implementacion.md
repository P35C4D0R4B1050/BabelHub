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
