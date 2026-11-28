---
spec: web-paneles-de-gestion
---

# Tareas — Pantallas de gestión

> Una tarea es un commit: prueba que falla primero y proyecto compilando. Antes de empezar, lee `plan.md`, `decisions.md` y `progress/ajustes-al-implementar.md`.
>
> **Orden de arranque:** T01 (contrato) y T09 (contratos del E-commerce) primero, cada una en commit propio y avisando a la coordinación; después los carriles avanzan en paralelo.
>
> **Carriles (sin archivos en común).**
> **I — Inventario (T01 a T08):** `src/BabelHub.Inventario/`, `src/BabelHub.Shared/`, `docs/03-diseno-de-software/08-contratos-entre-servicios-v1.md`, `tests/unit/BabelHub.Inventario.UnitTests`, las pruebas de contratos de `tests/architecture` y las pruebas de integración del Inventario.
> **E — E-commerce (T09 a T16):** `BabelHub.Ecommerce.Domain`, `.Application` (salvo `Web/Interno/ResolverMenu.cs`) y `.Infrastructure`, `docs/03-diseno-de-software/04-modulos-y-contratos.md`, `tests/unit/BabelHub.Ecommerce.UnitTests` (salvo la del menú), las pruebas de arquitectura del E-commerce que sus contratos nuevos afecten (sin debilitarlas) y las pruebas de integración de sus consultas y su cliente.
> **P — Pantallas (T17 a T25):** `BabelHub.Ecommerce.Api` (incluida `AnfitrionDelEcommerce`), `ResolverMenu.cs` y su prueba, las pruebas de integración de las pantallas en una carpeta nueva `Gestion`, las pruebas existentes que afirmen el menú o el destino del encargado y `tests/e2e/sucursal`. Empieza cuando el carril de identidad visual esté fundido; usa dobles de los contratos de T09 mientras falten implementaciones. Los accesorios compartidos de `BabelHub.IntegrationTests` no se modifican: cada carril agrega los suyos.

## Inventario (carril I)

- [x] T01 [Aplicación] Contrato aditivo en `BabelHub.Shared` y `docs/03` (campos con valor por omisión, todos los parámetros de la tabla de `plan.md` §4 y altas de `ajustes.historial` y `traslados.origenes-posibles` en el catálogo v1) (cubre: PNL-09, PNL-12, PNL-17, PNL-19, PNL-28)
- [x] T02 [Dominio] Calculadora de unidades vendidas por fuente y edición usada por la cifra de sucursal y la de edición, con anulados, devueltos y reparto (cubre: AC-PNL-09, PNL-09)
- [x] T03 [Aplicación] Totales de la propia sucursal para el encargado, sin contacto, y rechazo con evento de las ajenas (cubre: AC-PNL-05, PNL-05)
- [x] T04 [Aplicación] Existencias con unidades vendidas por edición y filtro «con físico» (cubre: AC-PNL-06, AC-PNL-07, PNL-06, PNL-07)
- [x] T05 [Aplicación] Historial de ajustes por motivo, nota solo para la administración central y total de pedidos en el rechazo por conteo (cubre: AC-PNL-12, AC-PNL-28, PNL-12, PNL-28)
- [ ] T06 [Aplicación] Traslados por origen y destino con la intersección del alcance del encargado, orden de más antiguos y número visible (cubre: AC-PNL-14, AC-PNL-19, PNL-14, PNL-19, PNL-30)
- [ ] T07 [Infraestructura] Consultas EF de T04 a T06 contra PostgreSQL y revisión de sus planes (cubre: AC-PNL-07, AC-PNL-12, AC-PNL-19)
- [ ] T08 [Api] Parámetros y respuestas de T03 a T06 en la Api, con integración (cubre: AC-PNL-05, AC-PNL-14, AC-PNL-19)

## E-commerce (carril E)

- [x] T09 [Aplicación] Publicar los contratos nuevos (interfaces y modelos de `Plataforma`, `Catalogo`, `Pedidos` y `Web`) con dobles que fallan cerrado, y declararlos en `docs/03` §1.1 (cubre: PNL-04, PNL-23)
- [ ] T10 [Dominio] Plantillas de borrador de `plan.md` §6 con sus campos, sin contacto (cubre: AC-PNL-26, PNL-26)
- [ ] T11 [Aplicación] `IEdicionesParaLaGestion`: rol comprobado en la Aplicación del Catálogo con prueba unitaria, y su consulta (buscar con dadas de baja, tope de 50 y describir) con integración (cubre: AC-PNL-08, PNL-08, PNL-17)
- [ ] T12 [Aplicación] `IPedidosParaPanelesDeSucursal`: pedidos de recojo por preparar y números visibles sin eventos, con su consulta e integración (cubre: AC-PNL-04, AC-PNL-28, PNL-04, PNL-28)
- [ ] T13 [Infraestructura] `HttpClienteDeGestionDelInventario` con token del usuario, plazo, cortacircuitos, sin reintentar escrituras sin clave y rechazo, límite y respuesta perdida distinguidos (cubre: AC-PNL-23, AC-PNL-24, PNL-23, PNL-24)
- [ ] T14 [Aplicación] Composición del resumen, alertas con su tope y su orden, e inventario con búsqueda por lotes y falla por bloque (cubre: AC-PNL-04, AC-PNL-06, AC-PNL-08, AC-PNL-23, PNL-04, PNL-06, PNL-27, PNL-07)
- [ ] T15 [Aplicación] Composición de ajustes y traslados: alcance antes de llamar, tabla de permisos, acciones ofrecidas, responsable sin nombre, destino forjado y un solo evento (cubre: AC-PNL-03, AC-PNL-13, AC-PNL-15, AC-PNL-23, PNL-03, PNL-13, PNL-15)
- [ ] T16 [Aplicación] Composición de sucursales (encargado, «sin encargado» o «no disponible», total de la red y presupuesto de llamadas) y rutas (cubre: AC-PNL-20, AC-PNL-23, PNL-20)

## Pantallas (carril P)

- [ ] T17 [Web] Menú por rol, destino del encargado y `GET /sucursal`, con pasos obligatorios primero (cubre: AC-PNL-01, AC-PNL-02, PNL-01, PNL-02)
- [ ] T18 [Web] Resumen con alertas y estados (cubre: AC-PNL-04, AC-PNL-06, AC-PNL-23)
- [ ] T19 [Web] Inventario de sucursal y de administración con búsqueda, filtro y páginas (cubre: AC-PNL-07, AC-PNL-08)
- [ ] T20 [Web] Formulario de ajuste con la clave de `plan.md` §5, rechazos, pedidos que reservan y respuesta perdida (cubre: AC-PNL-10, AC-PNL-11, AC-PNL-18, AC-PNL-24, AC-PNL-28, PNL-10, PNL-11, PNL-18, PNL-24)
- [ ] T21 [Web] Historial de ajustes (cubre: AC-PNL-12, AC-PNL-13)
- [ ] T22 [Web] Traslados de la sucursal, solicitud en dos pasos y acciones (cubre: AC-PNL-14, AC-PNL-15, AC-PNL-16, AC-PNL-17, AC-PNL-23, AC-PNL-24, PNL-16, PNL-17, PNL-29)
- [ ] T23 [Web] Traslados de la red para logística y administración, con guía y demorados (cubre: AC-PNL-19, AC-PNL-23, AC-PNL-29)
- [ ] T24 [Web] Sucursales, fuente de recepción y rutas, con 20 fuentes (cubre: AC-PNL-20, AC-PNL-21, AC-PNL-22, AC-PNL-23, AC-PNL-24, AC-PNL-29, PNL-21, PNL-22)
- [ ] T25 [Pruebas] Permisos con envíos forjados, centinelas en registros, direcciones y borrador (recuperación y sin cruce entre recursos), alertas, dadas de baja y cambio de sucursal; E2E sin guiones, teclado, 375 px y accesibilidad en ambos temas, y `ui-review` (cubre: AC-PNL-02, AC-PNL-03, AC-PNL-25, AC-PNL-26, PNL-25)
