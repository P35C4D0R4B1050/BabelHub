# 2026-12-08 — Asistente de compra (v0.1.8): spec reabierta y plan

## Qué se hizo

- La spec `asistente-compra-ia` volvió a Draft por el nuevo alcance que pidió la persona responsable (botón flotante, recomendaciones por tema y tramas parecidas, ayuda de la tienda, tope de gasto y apagado) y se reaprobó por la puerta delegada el 2026-12-08: 35 requisitos y 34 criterios. Hubo 4 rondas; la cuarta la autorizó la persona, acotada a ASI-17 y ASI-35.
- Decisiones de la persona del 2026-12-08 (spec §7): tope de US$ 2 al día, Haiku 5.5, nueva política de privacidad con nueva aceptación y aviso en el panel, pedidos fuera, solo clientes con sesión, conversación solo en la pestaña, botón oculto en checkout, pago e ingreso, conocimiento general del modelo solo para entender obras ajenas, ayuda redactada por el equipo y aprobada por ella, verificación de persona enlazando a `/asistente`, apagado por variable con reinicio, despliegue en la v0.1.8 y el diseño aprobado sobre la maqueta `prototype/ui-v2/tienda/asistente.html`.
- Investigación de la recuperación: sin embeddings; el catálogo compacto (184 obras) va en un bloque cacheado del prompt. Se descartaron Voyage AI, ONNX local, pgvector y la búsqueda de texto completo (ver D02).
- Se alinearon 20 documentos de `docs/`, se marcó obsoleta la sección 11 de `progress/ajustes-al-implementar.md` y se archivó el plan anterior en `progress/borradores-de-plan/asistente-compra-ia-2026-12-03/`.
- Plan nuevo (D01 a D17) y 25 tareas, aprobado (Planned) por la puerta delegada en 3 rondas.

## Pendiente

- Implementar T01 a T25 (carriles en la cabecera de `tasks.md`).
- La compuerta de activación del adaptador real (D12, B06) es de la persona.
- Nada commiteado; sin push.
