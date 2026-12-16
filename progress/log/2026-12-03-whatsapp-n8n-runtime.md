# 2026-12-03 — Avisos por WhatsApp: runtime real de n8n y Evolution (carril WhatsApp v0.1.7)

- **Hallazgo de partida:** el módulo `transversal-notificaciones` ya estaba construido y verificado (Converge salvo S1); la tarea suponía pasar a la API oficial de Meta, pero la persona decidió mantener n8n + Evolution API (opciones gratuitas, AD16). No se cambió spec, plan ni código de los servicios.
- **Hecho:** prueba del runtime real (n8n 1.121.3 y Evolution 2.3.7 fijados en el Compose, Docker propio `bhwapp`, puertos 15678 y 18081, contenedores retirados al terminar): rechazos 401/400, envío, duplicado sin reenvío, estado `entregado` firmado verificado y `fallido` firmado con Evolution sin número.
- **Corregido:** el flujo no se importaba por la línea de órdenes (faltaban `id` y `versionId`); prueba nueva. README de n8n y guía §15.3 con los pasos reales (crear la instancia `babelhub`, QR, importar, activar) y `infra/n8n/probar-aviso.sh`.
- **No comprobado:** envío real a WhatsApp con un número vinculado (QR) y el flujo de extremo a extremo con el E-commerce real; los hace la persona (B07).
