---
spec: web-muestrario-de-portada
---

# Decisiones locales — Muestrario de la portada

| ID | Decisión | Motivo | Alternativa descartada | Enlace |
| :--- | :--- | :--- | :--- | :--- |
| D01 | El Catálogo arma el muestrario completo detrás de un contrato propio. | Las reglas de «ofrecible» y de reparto son del Catálogo y se prueban sin interfaz. | Varias búsquedas desde el controlador (repite reglas y llama más veces al Inventario). | Regla 4, AD02 |
| D02 | Plazos de 1 s para el catálogo y 800 ms para la disponibilidad, menores que los 3 s de la búsqueda. | Dejar margen a la meta de carga de 2,5 s (WEB-21). | Reutilizar el plazo de la búsqueda. | MUE-14, SEG-14 |
| D03 | La selección no se guarda en memoria; la disponibilidad usa la memoria vigente. | Una baja se refleja en la carga siguiente sin invalidaciones. | Memoria de la portada completa. | MUE-11, CAT-12 |
| D04 | Las fallas de la portada se publican en segundo plano, a lo más una vez por motivo y minuto en cada proceso. | Escribir la alerta en la solicitud alargaría la página justo cuando algo falla y multiplicaría escrituras. | Publicar antes de responder; no alertar. | MUE-14, MUE-17, AUD-29, AM50 |
| D05 | Los controles del carrusel los muestra un guion propio; la fila se desplaza sin él. | Sin guiones no queda un control inútil. | Enlaces de ancla, que desplazan la página. | MUE-18, MUE-19 |
