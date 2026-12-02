# Decisiones de implementación — web-ficha-ampliada

> Las decisiones del plan (`decisions.md`) no se editan sin perder su aprobación; lo que se decide al implementar va aquí.

| ID | Decisión | Motivo |
| :--- | :--- | :--- |
| I01 | El nombre accesible de cada pestaña va en `aria-label` (formato y estado, que empieza por el rótulo visible: WCAG 2.5.3) y no en un texto oculto. Las tres variantes tienen rol de enlace (D09), así que el atributo está permitido. | Con el texto oculto dentro de elementos con flex, Chromium compone el nombre con espacios sobrantes («Libro físico , con stock»); con `aria-label` el nombre es exactamente el de FIC-15. Corrige el detalle de D09. |
| I02 | Se quitó el aviso global «La disponibilidad puede estar desactualizada porque no pudimos consultar el inventario» de la ficha. | El aviso por edición de la impresa (FIC-23) ya lo dice dentro de la sección de compra; el global lo duplicaba y empujaba la compra bajo el pliegue (FIC-19). |
| I03 | La prueba de teclado de las pestañas no corre en WebKit de escritorio: Safari no lleva el foco a los enlaces con Tab salvo que se active la opción del sistema. | Es un comportamiento del navegador, no de la ficha; la lista manual de teclado (L4) lo cubre con Chromium. |
