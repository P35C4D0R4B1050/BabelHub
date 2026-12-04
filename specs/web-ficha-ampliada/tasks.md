---
spec: web-ficha-ampliada
---

# Tareas — Ficha del libro: pestañas, compra y detalles

- [x] T01 [Dominio] `DatosDeEdicion` con sus límites, rechazo de datos físicos en digitales y campos cambiados (cubre: AC-FIC-02, AC-FIC-03, FIC-02, FIC-03)
- [x] T02 [Aplicación] Alta y edición con los datos adicionales, conservación al editar otra cosa, auditoría y lectura (cubre: AC-FIC-01, AC-FIC-04, FIC-01, FIC-04, FIC-05)
- [x] T03 [Infraestructura] Migración, escritura y lectura, con integración (cubre: AC-FIC-01, FIC-01, FIC-04)
- [x] T04 [Web] Campos en la administración y bloque «Detalles del libro» en la ficha, con integración (cubre: AC-FIC-05, AC-FIC-06, FIC-06, FIC-07, FIC-08, FIC-09)
- [x] T05 [Web · E] Estado de cada edición en `FichaVista`, mapeando solo `EstadoDeDisponibilidadDelCatalogo` y la frescura que ya entrega el catálogo (sin recalcular los 10 minutos), con el texto «Disponible en N sucursales» sin inventar «1 sucursal» cuando no hay stock; prueba primero en `tests/integration/.../Web` con `[Trait("Criterio", "AC-FIC-0X")]` (cubre: AC-FIC-08, AC-FIC-09, FIC-13, FIC-16, FIC-20, FIC-23)
- [x] T06 [Web · E] Pestañas superpuestas con punto, nombre accesible, leyenda por cursor, foco y toque, Escape, pestaña desactivada enfocable y sin el botón de formato junto al precio; prueba de integración primero (incluidas las aserciones sin `style=`, sin manejadores ni guiones en línea y un `?edicion=<script>` sin reflejarse); se ajustan en la misma tarea las pruebas existentes que citan el botón «Impreso» y `href="?edicion="`. Con el conmutador táctil de D13 solo si WebKit no enfoca al tocar. Requiere `web-base` reaprobada (cubre: AC-FIC-07, AC-FIC-08, AC-FIC-11, FIC-10, FIC-11, FIC-12, FIC-14, FIC-15, FIC-21)
- [x] T07 [Web · E] Sin la tabla ni el enlace de disponibilidad por sucursal, detalles de la edición plegados y compra y sinopsis a la vista por estado; prueba de integración primero; se ajustan en la misma tarea las pruebas de AC-CAT-07 que citan la tabla (se conservan las aserciones de disponibilidad por sucursal en el selector y de la consolidada en «Disponible en N sucursales») y las de T04 que buscan «Detalles del libro» (cubre: AC-FIC-09, AC-FIC-10, AC-FIC-12, FIC-17, FIC-18, FIC-19, FIC-22, FIC-24)
- [x] T08 [Pruebas · E] E2E y revisión en el navegador (375 y 1366 píxeles, ambos temas, teclado, axe, contraste, anillo de foco de las pestañas superpuestas, Chromium, WebKit y emulación táctil); actualizar la evidencia de CAT-10 y AC-CAT-07 en `specs/ecommerce-catalogo/verificacion.md`, anotar el ajuste en su `decisiones-de-implementacion.md` y actualizar `docs/06/12-estado-de-la-interfaz.md` (cubre: AC-FIC-06, AC-FIC-07, AC-FIC-08, AC-FIC-10, AC-FIC-11, AC-FIC-12)
