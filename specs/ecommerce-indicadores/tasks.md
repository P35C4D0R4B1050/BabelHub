---
spec: ecommerce-indicadores
---

# Tareas — Indicadores

> Una tarea es un commit: prueba que falla primero y proyecto compilando.
>
> **Carriles (sin archivos en común).** **I — Inventario (T01 y T02):** `src/BabelHub.Inventario/`, `src/BabelHub.Shared/`, `docs/03-diseno-de-software/08-contratos-entre-servicios-v1.md`, sus pruebas y las de contratos de `tests/architecture`. **E — E-commerce (T03 a T12):** Dominio, Aplicación (salvo `Web/Interno/ResolverMenu.cs`) e Infraestructura del E-commerce, `docs/03-diseno-de-software/04-modulos-y-contratos.md`, sus pruebas (salvo la del menú) y las de arquitectura que sus contratos afecten, sin debilitarlas. **P — Pantallas (T13 y T14):** `BabelHub.Ecommerce.Api`, `ResolverMenu.cs` y su prueba, una carpeta nueva `Indicadores` de pruebas de integración (sin tocar los accesorios compartidos) y `tests/e2e/administracion`. Cada carril empieza cuando el homónimo de `web-paneles-de-gestion` esté fundido. Primero T02 (publica el contrato en `Shared`) y T03; T10 va después de fundir T02.

## Inventario (carril I)

- [x] T01 [Dominio] Agrupación de traslados por estado, origen y destino (cubre: AC-KPI-10, KPI-10)
- [x] T02 [Api] `inventario.traslados.resumen`: contrato en `Shared` y `docs/03`, caso de uso con roles y rango, consulta, índice si hace falta, ruta publicada e integración; stock por fuente comprobado para ambos roles (cubre: AC-KPI-02, AC-KPI-09, AC-KPI-10, KPI-02, KPI-09)

## E-commerce (carril E)

- [x] T03 [Aplicación] Publicar `ICifrasDeCobros`, `ICifrasDeReembolsos`, `ICifrasDeVentas`, `IIndicadores` y el método del resumen en `IClienteDeGestionDelInventario`, con dobles que fallan cerrado, y declarar las dependencias en `docs/03` §1.1 (cubre: KPI-01)
- [x] T04 [Dominio] Atribución por sucursal, sumas por formato y estado por sucursal reutilizando las reglas vigentes de Pedidos (cubre: AC-KPI-04, AC-KPI-05, AC-KPI-07, AC-KPI-20, KPI-04, KPI-05, KPI-07, KPI-20)
- [x] T05 [Dominio] Periodo en días de Lima, ranking de títulos y reparto de reembolsos, con un cobro sobrante de un pedido existente en la fila «sin pedido» y las filas sumando el total (cubre: AC-KPI-03, AC-KPI-08, AC-KPI-11, AC-KPI-24, KPI-03, KPI-08, KPI-11, KPI-24)
- [x] T06 [Dominio] Archivo de cifras con filas de encabezado, neutralización y nombre seguro (cubre: AC-KPI-14, AC-KPI-15, KPI-14, KPI-15)
- [x] T07 [Infraestructura] `ICifrasDeCobros` e `ICifrasDeReembolsos` con rol en la Aplicación de Pagos, prueba directa de un solo evento, consultas con la marca de compensación (incluido un cobro sobrante), índices e integración (cubre: AC-KPI-02, AC-KPI-04, AC-KPI-11, KPI-02)
- [x] T08 [Infraestructura] `ICifrasDeVentas`: ventas y ediciones de los cobros, y clasificación de líneas, con alcance en la Aplicación de Pedidos, prueba directa, índices e integración (cubre: AC-KPI-02, AC-KPI-04, AC-KPI-05, AC-KPI-08, KPI-02)
- [x] T09 [Infraestructura] Pedidos por estado del periodo con alcance e integración (cubre: AC-KPI-02, AC-KPI-07)
- [x] T10 [Infraestructura] El adaptador del Inventario implementa el resumen de traslados, con integración (cubre: AC-KPI-10)
- [x] T11 [Aplicación] Composición de los seis grupos: alcance con un solo evento, plazo, fallas por grupo, lista de sucursales ausente, ceros, datos inválidos, títulos por lotes con más de 50 ediciones, cobros del encargado solo hacia las ventas de su sucursal, stock y traslados, sin contacto de notificación (cubre: AC-KPI-02, AC-KPI-08, AC-KPI-09, AC-KPI-10, AC-KPI-12, AC-KPI-13, AC-KPI-21, AC-KPI-22, AC-KPI-23, KPI-12, KPI-13, KPI-21, KPI-22, KPI-23)
- [ ] T12 [Aplicación] Descarga con auditoría previa, acción en el catálogo de auditoría y sin datos personales (cubre: AC-KPI-16, AC-KPI-17, AC-KPI-18, KPI-16, KPI-17, KPI-18)

## Pantallas (carril P)

- [ ] T13 [Web] Pantalla, menú, rutas con su política y parámetros estrictos, descarga y cabeceras (cubre: AC-KPI-01, AC-KPI-02, AC-KPI-14, AC-KPI-17, AC-KPI-22, KPI-01)
- [ ] T14 [Pruebas] E2E de administración y encargado, descargas abiertas como texto, sin guiones, teclado, 375 px, accesibilidad y `ui-review` (cubre: AC-KPI-01, AC-KPI-14, AC-KPI-19, KPI-19)
