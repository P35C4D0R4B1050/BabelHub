---
spec: web-busqueda-en-listas
---

# Tareas — Búsqueda en listas

> Una tarea es un commit: prueba que falla primero y proyecto compilando.
>
> **Orden:** empieza cuando los carriles de `web-paneles-de-gestion`, `ecommerce-indicadores` y la identidad visual estén fundidos. Primero, en commits propios, T01 y T05 (contratos); luego los carriles en paralelo. T08 necesita T12 y T09 necesita T02; la búsqueda de T11 se entrega después de la auditoría de T10.
>
> **Carriles (sin archivos en común).** **I — Inventario (T01 a T04):** `src/BabelHub.Inventario/` (salvo la copia del catálogo de acciones de `Auditoria`, que es de T10), `src/BabelHub.Shared/`, `docs/03-diseno-de-software/08-contratos-entre-servicios-v1.md`, sus pruebas y las de contratos de `tests/architecture`. **E1 — Venta (T05 a T09):** `Plataforma`, `Web` (salvo `ResolverMenu.cs`), de `Carrito` solo los puertos del requisito previo del plan (si faltaran), `Pedidos`, `Envios`, `Devoluciones`, `Pagos` y el cliente del Inventario, `Infrastructure/Migracion`, los archivos de `Infrastructure/Composicion` de sus módulos (E2 los de los suyos) y `docs/03-diseno-de-software/04-modulos-y-contratos.md` (también las dependencias de E2). **E2 — Cuentas y catálogo (T10 a T14):** `Identidad`, `Catalogo`, `Biblioteca`, `Reclamaciones`, `Carrito` y `Auditoria`. **P — Interfaz (T15 a T21):** `BabelHub.Ecommerce.Api`, `infra/nginx` y `tests/e2e`. Cada carril usa su propia carpeta de pruebas, sin tocar accesorios compartidos; las pruebas de arquitectura afectadas las ajusta quien las afecta, sin debilitarlas. Cada tarea empieza por su prueba unitaria.

## Inventario (carril I)

- [x] T01 [Aplicación] Contrato en `Shared` y `docs/03`: `edicionId`, `numero`, `sucursalCoincidente` y la operación de sugerencia de números (cubre: BUS-16, BUS-21)
- [ ] T02 [Aplicación] Sugerencia de números con alcance, mínimo en servidor, límite propio y prueba de que no resta cupo general (cubre: AC-BUS-21, AC-BUS-22, BUS-21, BUS-22)
- [ ] T03 [Infraestructura] Traslados y ajustes filtrados por ediciones, número y sucursales, con alcance e integración (cubre: AC-BUS-14, AC-BUS-16, AC-BUS-24)
- [ ] T04 [Api] Parámetros y operación en la Api, registro sin consulta e integración (cubre: AC-BUS-23, BUS-23)

## E-commerce, venta (carril E1)

- [x] T05 [Dominio] Texto de búsqueda, número corto y política de límite en `Plataforma`; listas buscables y orden en `Web`; contratos publicados (incluida la ampliación del puerto de gestión del Inventario, con dobles), dependencias en `docs/03` y prueba de arquitectura de que `Carrito` no referencia a `Web` (cubre: AC-BUS-03, AC-BUS-15, AC-BUS-20, BUS-03, BUS-15, BUS-20)
- [ ] T06 [Infraestructura] Listas de Pedidos con líneas visibles y alcance, con integración (cubre: AC-BUS-02, AC-BUS-14, AC-BUS-24, BUS-02, BUS-11, BUS-14, BUS-24)
- [ ] T07 [Infraestructura] Envíos, Devoluciones (título por las líneas de Pedidos) y reembolsos por número de pedido con su columna, con integración (cubre: AC-BUS-01, AC-BUS-14, BUS-01)
- [ ] T08 [Aplicación] Sugerencias: cupo, acceso por lista, tipos, números con alcance, mínimo, máximo y orden; y las listas de gestión compuestas en `Web` (cubre: AC-BUS-01, AC-BUS-08, AC-BUS-16, AC-BUS-19, AC-BUS-21, AC-BUS-24, BUS-08, BUS-19, BUS-21)
- [ ] T09 [Infraestructura] Cliente del Inventario con lo nuevo sin registrar consultas, aviso de más de 50 y servicio no disponible (cubre: AC-BUS-16, AC-BUS-17, BUS-16, BUS-17)

## E-commerce, cuentas y catálogo (carril E2)

- [x] T10 [Aplicación] Auditoría en `Identidad` de cada consulta de clientes por correo, en la misma operación y con fallo cerrado, con su acción en las dos copias del catálogo de `Auditoria` (cubre: AC-BUS-27, AC-BUS-28, BUS-27, BUS-28)
- [x] T11 [Infraestructura] Usuarios por nombre o correo con cursor cifrado y clientes solo exactos, y solicitudes sobre datos (cubre: AC-BUS-11, AC-BUS-12, AC-BUS-13, AC-BUS-27, AC-BUS-28, BUS-12, BUS-13)
- [x] T12 [Infraestructura] Catálogo de la tienda por ISBN y texto único, de administración, ingresos y sugerencias del catálogo (cubre: AC-BUS-01, AC-BUS-08)
- [x] T13 [Infraestructura] Biblioteca sobre las ediciones propias y reclamaciones, conservando auditoría y escrituras de la consulta (cubre: AC-BUS-25, BUS-25)
- [x] T14 [Infraestructura] Costos de envío y alertas (cubre: AC-BUS-01)

## Interfaz (carril P)

- [ ] T15 [Web] Componente común sin guiones: campo, embudo, contador, quitar, vacío y paginación (cubre: AC-BUS-04, AC-BUS-05, AC-BUS-06, AC-BUS-09, BUS-04, BUS-05, BUS-06, BUS-09)
- [ ] T16 [Web] Ruta de sugerencias: límite propio exacto, sesión vencida, sin caché, y guion con teclado (cubre: AC-BUS-07, AC-BUS-10, AC-BUS-19, AC-BUS-22, AC-BUS-26, BUS-07, BUS-10, BUS-26)
- [ ] T17 [Web] Registro sin consulta en la aplicación y en Nginx, con prueba sobre la configuración (cubre: AC-BUS-23, BUS-23)
- [ ] T18 [Web] Listas de la tienda y de la cuenta (cubre: AC-BUS-01, AC-BUS-17)
- [ ] T19 [Web] Listas de sucursal, logística e Inventario (cubre: AC-BUS-01, AC-BUS-16, AC-BUS-24)
- [ ] T20 [Web] Listas de la administración, el embudo de la auditoría sin búsqueda nueva y Usuarios por envío del formulario (cubre: AC-BUS-01, AC-BUS-13, AC-BUS-25)
- [ ] T21 [Pruebas] E2E con y sin guiones, teclado, 375 px, accesibilidad en ambos temas y `ui-review` (cubre: AC-BUS-09, AC-BUS-18, BUS-18)
