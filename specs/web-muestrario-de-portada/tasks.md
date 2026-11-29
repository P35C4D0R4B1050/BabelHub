---
spec: web-muestrario-de-portada
---

# Tareas — Muestrario de la portada

> Una tarea es un commit: prueba que falla primero y proyecto compilando.
>
> **Carriles:** **E — E-commerce** (T01 a T03; `Catalogo` en Dominio, Aplicación e Infraestructura, el catálogo de motivos de alerta de `Auditoria`, `docs/03-diseno-de-software/04-modulos-y-contratos.md` y sus pruebas). **P — Pantalla** (T04 y T05; `Areas/Tienda` de la Api y E2E), cuando el carril de identidad visual esté fundido. No toca el Inventario.

- [x] T01 [Dominio] Reglas de obra ofrecible, serie y reparto de destacado, estante, nuevos y al instante, con empates y listas cortas (cubre: AC-MUE-01, AC-MUE-02, AC-MUE-03, MUE-01, MUE-02, MUE-03, MUE-04)
- [x] T02 [Aplicación] `IMuestrarioDeLaPortada` con plazos, a lo más una consulta de disponibilidad, estados vacío y no disponible, y registro de fallas con los dos motivos nuevos catalogados, publicados fuera de la respuesta y acotados por minuto, probados con el almacén de alertas lento y contra el publicador real (cubre: AC-MUE-08, AC-MUE-15, AC-MUE-16, AC-MUE-17, MUE-10, MUE-15, MUE-16, MUE-17)
- [x] T03 [Infraestructura] Consultas de las 50 obras ofrecibles más recientes (orden, empate y tope) y de categorías normalizadas con su número, con integración (cubre: AC-MUE-01, AC-MUE-04, AC-MUE-09, MUE-01, MUE-05, MUE-11)
- [x] T04 [Web] Portada con las secciones, la tarjeta con precio, colecciones, enlaces, vacío y aviso con reintento (cubre: AC-MUE-04, AC-MUE-05, AC-MUE-06, AC-MUE-07, AC-MUE-08, AC-MUE-10, AC-MUE-17, MUE-06, MUE-07, MUE-08, MUE-09, MUE-12)
- [x] T05 [Pruebas] E2E de accesibilidad y sin guiones, y medición de carga con 200 obras e Inventario lento, contando las solicitudes de la primera visita probando el límite de visitante (SEG-18) con su espera y que una primera visita a la portada seguida del catálogo no recibe rechazo (si lo recibe, se escala el hallazgo abierto de las portadas) (cubre: AC-MUE-11, AC-MUE-12, MUE-13, MUE-14)
- [ ] T06 [Aplicación y Web] Reparto de 8 obras por sección, probado primero, filas con desplazamiento horizontal y controles anterior y siguiente, repitiendo la accesibilidad y la medición de carga y comprobando que la primera visita seguida del catálogo no recibe rechazo (cubre: AC-MUE-11, AC-MUE-12, AC-MUE-02, AC-MUE-03, AC-MUE-18, MUE-03, MUE-04, MUE-15, MUE-18, MUE-19)
