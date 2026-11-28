---
spec: web-muestrario-de-portada
---

# Tareas — Muestrario de la portada

> Una tarea es un commit: prueba que falla primero y proyecto compilando.
>
> **Carriles:** **E — E-commerce** (T01 a T03; solo `Catalogo` en Dominio, Aplicación e Infraestructura y sus pruebas). **P — Pantalla** (T04 y T05; `Areas/Tienda` de la Api y E2E), cuando el carril de identidad visual esté fundido. No toca el Inventario.

- [ ] T01 [Dominio] Reglas de obra ofrecible, serie y reparto de destacado, estante, nuevos y al instante, con empates y listas cortas (cubre: AC-MUE-01, AC-MUE-02, AC-MUE-03, MUE-01, MUE-02, MUE-03, MUE-04)
- [ ] T02 [Aplicación] `IMuestrarioDeLaPortada` con plazos, una sola consulta de disponibilidad, estados vacío y no disponible, y registro de fallas (cubre: AC-MUE-08, AC-MUE-15, AC-MUE-16, AC-MUE-17, MUE-10, MUE-15, MUE-16, MUE-17)
- [ ] T03 [Infraestructura] Consultas de las 50 obras ofrecibles más recientes y de categorías con su número, con integración (cubre: AC-MUE-04, AC-MUE-09, MUE-05, MUE-11)
- [ ] T04 [Web] Portada con las secciones, la tarjeta con precio, colecciones, enlaces, vacío y aviso con reintento (cubre: AC-MUE-05, AC-MUE-06, AC-MUE-07, AC-MUE-10, MUE-06, MUE-07, MUE-08, MUE-09, MUE-12)
- [ ] T05 [Pruebas] E2E de accesibilidad y sin guiones, y medición de carga con 200 obras e Inventario lento, contando las solicitudes de la primera visita (cubre: AC-MUE-11, AC-MUE-12, MUE-13, MUE-14)
