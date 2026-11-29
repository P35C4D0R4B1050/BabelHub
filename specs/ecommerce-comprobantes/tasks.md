---
spec: ecommerce-comprobantes
---

# Tareas — Comprobantes

> Una tarea es un commit: prueba que falla primero y proyecto compilando.
>
> **Orden:** empieza cuando los carriles de `web-paneles-de-gestion`, `ecommerce-indicadores`, `web-busqueda-en-listas` y la identidad visual estén fundidos. T01 y T02 van primero y solas; luego E1, E2 y P; T21 y T22 al final, con todo fundido. T09 necesita T12 y T14 para la compra completa; T17 y T18 necesitan T07 y T08, y T17 la dirección de la tienda que lee T09.
>
> **Carriles (sin archivos en común).** **E1 — Documentos (T03 a T10):** `Pedidos`, `Plataforma`, `Identidad` y `Auditoria` en Dominio, Aplicación e Infraestructura, con sus archivos de `Infrastructure/Composicion` y migraciones, y sus pruebas. **E2 — Compra (T11 a T15):** `Carrito` y `Pagos` en las mismas capas, con sus archivos de composición, el texto de privacidad, `docs/05-seguridad/04-privacidad-y-datos-personales.md`, `infra/README.md` y sus pruebas. **P — Interfaz (T16 a T20):** `BabelHub.Ecommerce.Api`, `infra/nginx`, `infra/secretos-requeridos.txt` y sus generadores, `docs/05-seguridad/07-operacion-segura.md`, `infra/almacen/politicas.md` y `tests/e2e`. Cada carril usa su propia carpeta de pruebas.

## Antes de los carriles

- [x] T01 [Dominio] Datos del adquirente y emisor con sus reglas, importe en letras e IGV en cero (cubre: AC-CPB-02, AC-CPB-08, AC-CPB-25, CPB-02, CPB-08, CPB-25)
- [x] T02 [Aplicación] Todos los contratos entre módulos de `plan.md` §4, con dobles que fallan cerrado, y sus dependencias en `docs/03` §1.1 (cubre: CPB-01, CPB-12, CPB-31)

## Documentos (carril E1)

- [x] T03 [Dominio] Comprobante, nota y sus filas, series, estado, tope de notas, anonimización y quién puede ver (cubre: AC-CPB-07, AC-CPB-12, AC-CPB-19, CPB-07, CPB-12, CPB-20)
- [x] T04 [Dominio] Entrada «anonimización de comprobante» del registro de supresiones, con su clave, su suma y su verificación (cubre: AC-CPB-31, CPB-31)
- [x] T05 [Aplicación] Emisión dentro de la confirmación con auditoría, falla por excepción y compra anterior sin documento; y la implementación de `IReglasDelComprobante` en `Pedidos` con su composición (cubre: AC-CPB-02, AC-CPB-04, AC-CPB-06, AC-CPB-21, CPB-02, CPB-04, CPB-06, CPB-21)
- [x] T06 [Aplicación] Trabajo de notas: reembolsos sin nota, pendientes, reintento, alerta y consulta para la administración (cubre: AC-CPB-19, AC-CPB-26, CPB-19, CPB-26)
- [x] T07 [Aplicación] Ver documentos y verificar por código: alcance, rechazo uniforme, auditoría y presupuesto del personal (cubre: AC-CPB-12, AC-CPB-14, AC-CPB-16, AC-CPB-29, CPB-14, CPB-16, CPB-29)
- [x] T08 [Aplicación] Anonimizar por cancelación, plazo y a pedido, con auditoría, registro de supresiones, reaplicación (documento ausente incluido), paso de restauración, alerta y el contrato de lectura de la solicitud en `Identidad` (cubre: AC-CPB-18, AC-CPB-30, AC-CPB-31, CPB-18, CPB-30, CPB-31)
- [x] T09 [Infraestructura] Tablas, permisos, contador por serie, repositorios y emisor y dirección de la tienda desde el entorno, con 50 pagos simultáneos y arranque rechazado (cubre: AC-CPB-04, AC-CPB-05, AC-CPB-07, AC-CPB-09, AC-CPB-25, CPB-05, CPB-09)
- [x] T10 [Infraestructura] Adaptador del registro, trabajos de fondo, composición y restauración probada de las tres anonimizaciones (cubre: AC-CPB-18, AC-CPB-26, AC-CPB-30, AC-CPB-31)

## Compra (carril E2)

- [x] T11 [Dominio] Datos del comprobante en el checkout y la intención, congelado y reglas de eliminación propias, que conservan los datos ante un rechazo con reintento (cubre: AC-CPB-27)
- [x] T12 [Aplicación] Pedir y validar por el puerto, congelar sin ir a la pasarela, entregar en la confirmación y `IReembolsosCompletados` (cubre: AC-CPB-03, CPB-03)
- [x] T13 [Aplicación] Eliminación en todos los casos de CPB-27, con y sin contacto y con el tope de 30 días, sin ejecutar la cancelación si falla; el reintento aprobado tras un rechazo conserva los datos (cubre: AC-CPB-27, CPB-27)
- [x] T14 [Infraestructura] Columnas, migración con la marca de compra anterior puesta una sola vez (probada con dos migraciones seguidas), consultas de depuración y reembolsos completados, con integración (cubre: AC-CPB-03, AC-CPB-23, AC-CPB-27)
- [x] T15 [Infraestructura] Versión nueva de la política de privacidad, su publicación y el inventario, ARCO y borrador (cubre: AC-CPB-28, CPB-28)

## Interfaz (carril P)

- [ ] T16 [Web] Paso de datos con boleta o factura sin guiones, errores sin repetir valores y borrador (cubre: AC-CPB-01, AC-CPB-02, CPB-01)
- [ ] T17 [Web] Documento imprimible con QR y leyenda, enlaces desde cada detalle de pedido y «sin comprobante» (cubre: AC-CPB-10, AC-CPB-11, AC-CPB-13, CPB-10, CPB-11, CPB-13)
- [ ] T18 [Web] Notas pendientes y acción de anonimizar en la solicitud sobre datos (cubre: AC-CPB-26, AC-CPB-31)
- [ ] T19 [Web] Verificación pública, titular con sesión, cabeceras y límites (cubre: AC-CPB-14, AC-CPB-15, AC-CPB-16, CPB-15)
- [ ] T20 [Web] Código fuera de registros y Nginx, y configuración de la dirección de la tienda y del emisor (cubre: AC-CPB-17, CPB-17)

## Cierre (con todo fundido)

- [ ] T21 [Aplicación] Exigir los datos al crear la intención y la emisión en toda compra nueva (cubre: AC-CPB-06, AC-CPB-23, CPB-23)
- [ ] T22 [Pruebas] Centinelas de los datos del adquirente y del código, y E2E de compra con boleta y factura, impresión, teclado, 375 px, accesibilidad y `ui-review` (cubre: AC-CPB-01, AC-CPB-11, AC-CPB-17, AC-CPB-22, AC-CPB-24, CPB-22, CPB-24)
