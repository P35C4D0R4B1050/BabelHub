---
spec: ecommerce-comprobantes
fecha: 2026-11-28
---

# Verificación — Boletas y facturas de demostración con código QR

## Resultado: Converge

Batería completa de la coordinación (2026-11-28, `dotnet test BabelHub.sln --filter "Categoria!=Lanzamiento&Categoria!=Guiones"` sobre `610f12c5`): unitarias 6310 y 2580, arquitectura 307, SpecCheck 23, cobertura 31 e integración 5786 de 5793 (4 omitidas) con 3 fallos: la copia de `ContratosDeAlertas.cs` del Inventario, corregida en `3f90d04f`, y dos pruebas sensibles a la carga; repetidas las tres clases, 39 de 39. Las categorías `Guiones` y `Lanzamiento` corren en la integración continua antes de publicar (DD-154). Lo que sigue describe el cierre previo a esa corrida.

Todo lo revisado cumple; falta **solo** la batería completa (`dotnet test BabelHub.sln`), que en este cierre ejecuta la coordinación (DD-202). La spec sigue en `InProgress` hasta que esa corrida pase.

## 1. Comprobaciones automáticas

| Comprobación | Comando | Resultado |
| :--- | :--- | :--- |
| Compilación sin advertencias | `dotnet build BabelHub.sln -warnaserror` | Correcta, 0 advertencias (en `e5635493`). |
| Pruebas | `dotnet test BabelHub.sln` | **Batería completa no ejecutada.** Unitarias E-commerce 6301 e Inventario 2580 en verde. Integración dirigida: Web, Carrito, Pagos, Pedidos, Devoluciones, Envíos y Gestión 2431 de 2435 (4 omitidas) y 1 fallo corregido; Api, Identidad y Plataforma 1279 de 1281 y 2 fallos corregidos (repetidos en verde). |
| Prueba de arquitectura | `dotnet test tests/architecture` | 307 en verde. |
| E2E | `npx playwright test` (entorno propio `bhcpb`) | `pedidos/comprobantes`, `compra-y-pedido`, `compra-digital`, `dos-sucursales`, `gestion-de-pedidos`, `pagos/pago` y `base/accesibilidad-del-recorrido` en verde en escritorio y 375 px, con el stock sembrado antes de cada archivo. Sin WebKit ni Firefox. |
| Specs, planes, tareas y trazabilidad | `dotnet run --project tools/SpecCheck` | 29 specs, 0 avisos. |
| Búsqueda de secretos | `git grep -nIiE "password\s*=\|api[_-]?key\s*=\|secret\s*=" -- src` | Dos coincidencias anteriores a esta spec, ninguna es un secreto (la dirección `otpauth` y una asignación desde una variable). |
| Archivos y datos | `git diff --name-only` | Sin `.env`, archivos digitales ni datos personales; los datos de las pruebas son ficticios. |

## 2. Requisito por requisito

| Requisito | Evidencia en código | Criterio y prueba | Estado |
| :--- | :--- | :--- | :--- |
| CPB-01 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Areas/Tienda/Controllers/CheckoutController.cs:405`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Areas/Tienda/Controllers/CheckoutVista.cs:71` | AC-CPB-01 · `PantallasDelCheckoutTests.cs`, `RegistrarComprobanteTests.cs`, `tests/e2e/pedidos/comprobantes.spec.ts` | Cumple |
| CPB-02 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Areas/Tienda/Controllers/CheckoutController.cs:244`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Carrito/ContratoDelComprobante.cs:22` | AC-CPB-02 · `PantallasDelCheckoutTests.cs`, `PasarAlPagoTests.cs`, `PrepararPasoAlPagoTests.cs` | Cumple |
| CPB-03 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pagos/ContratosDePagos.cs:224`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Domain/Pagos/ComprobanteDeIntencion.cs:13` | AC-CPB-03 · `ComprobanteEnPagosPostgresTests.cs`, `PasarAlPagoTests.cs`, `ComprobanteDeIntencionTests.cs` | Cumple |
| CPB-27 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Carrito/Interno/RegistrarComprobante.cs:29`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Carrito/Interno/TrabajosDeFondoDelCarrito.cs:117` | AC-CPB-27 · `RepositoriosDelCarritoPostgresTests.cs`, `ComprobanteEnPagosPostgresTests.cs`, `ComprobanteDelCheckoutTests.cs` | Cumple |
| CPB-28 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Infrastructure/Web/Textos/privacidad.txt` | AC-CPB-28 · `PoliticaDePrivacidadDelComprobanteTests.cs`, `AceptacionesTests.cs` | Cumple |
| CPB-04 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pagos/Interno/CompletarCompra.cs:137`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/Interno/ConfirmarCompra.cs:17` | AC-CPB-04 · `ComprobantesPostgresTests.cs`, `EmisionDeComprobantesTests.cs` | Cumple |
| CPB-05 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/Interno/PuertosDeComprobantes.cs:9`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Domain/Pedidos/Comprobante.cs:6` | AC-CPB-05 · `ComprobantesPostgresTests.cs` | Cumple |
| CPB-06 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/Interno/ConfirmarCompra.cs:17`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/Interno/ConfirmarCompra.cs:48` | AC-CPB-06 · `EmisionDeComprobantesTests.cs` | Cumple |
| CPB-07 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/Interno/PuertosDeComprobantes.cs:72`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Domain/Pedidos/Comprobante.cs:113` | AC-CPB-07 · `ComprobantesPostgresTests.cs`, `ComprobanteYNotaTests.cs` | Cumple |
| CPB-08 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Domain/Pedidos/ImportesDelDocumento.cs:4` | AC-CPB-08 · `ImportesDelDocumentoTests.cs` | Cumple |
| CPB-09 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/Interno/PuertosDeComprobantes.cs:72`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Domain/Pedidos/EmisorDelComprobante.cs:14` | AC-CPB-09 · `ComprobantesPostgresTests.cs` | Cumple |
| CPB-25 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Domain/Pedidos/EmisorDelComprobante.cs:3`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Domain/Pedidos/EmisorDelComprobante.cs:14` | AC-CPB-25 · `AnfitrionDelEcommerceTests.cs`, `ComprobantesPostgresTests.cs`, `AdquirenteYEmisorDelComprobanteTests.cs` | Cumple |
| CPB-10 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Views/Comprobantes/Documento.cshtml:6`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Views/Comprobantes/Verificacion.cshtml:6` | AC-CPB-10 · `PantallasDePedidosTests.cs`, `PantallaDeVerificacionDeComprobantesTests.cs` | Cumple |
| CPB-11 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Pedidos/PantallasDeComprobantes.cs:19`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Pedidos/PantallasDePedidos.cs:533` | AC-CPB-11 · `PantallasDePedidosTests.cs`, `tests/e2e/pedidos/comprobantes.spec.ts` | Cumple |
| CPB-12 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Pedidos/PantallasDePedidos.cs:107`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/ContratosDeComprobantes.cs:97` | AC-CPB-12 · `PantallasDePedidosTests.cs`, `ComprobanteYNotaTests.cs`, `ConsultasDeComprobantesTests.cs` | Cumple |
| CPB-29 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Auditoria/AccionesAuditables.Operaciones.cs:53`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/ContratosDeComprobantes.cs:106` | AC-CPB-29 · `ConsultasDeComprobantesTests.cs` | Cumple |
| CPB-13 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Views/Comprobantes/Documento.cshtml:6`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/Interno/PuertosDeComprobantes.cs:57` | AC-CPB-13 · `PantallasDePedidosTests.cs`, `CodigoDeVerificacionFueraDeRegistrosTests.cs` | Cumple |
| CPB-14 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Areas/Tienda/Controllers/VerificacionDeComprobantesController.cs:11`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Areas/Tienda/Controllers/VerificacionDeComprobantesController.cs:21` | AC-CPB-14 · `PantallaDeVerificacionDeComprobantesTests.cs`, `ConsultasDeComprobantesTests.cs`, `tests/e2e/pedidos/comprobantes.spec.ts` | Cumple |
| CPB-15 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Areas/Tienda/Controllers/VerificacionDeComprobantesController.cs:11`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/ContratosDeComprobantes.cs:83` | AC-CPB-15 · `PantallaDeVerificacionDeComprobantesTests.cs` | Cumple |
| CPB-16 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Areas/Tienda/Controllers/VerificacionDeComprobantesController.cs:22`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/ContratosDeComprobantes.cs:109` | AC-CPB-16 · `PantallaDeVerificacionDeComprobantesTests.cs`, `ConsultasDeComprobantesTests.cs` | Cumple |
| CPB-17 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Areas/Tienda/Controllers/VerificacionDeComprobantesController.cs:22`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Pedidos/PantallasDeComprobantes.cs:19` | AC-CPB-17 · `NginxDelBordeTests.cs`, `CodigoDeVerificacionFueraDeRegistrosTests.cs`, `PantallaDeVerificacionDeComprobantesTests.cs`, `tests/e2e/pedidos/comprobantes.spec.ts` | Cumple |
| CPB-18 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Auditoria/AccionesAuditables.Operaciones.cs:59`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/Interno/AnonimizacionDeComprobantes.cs:53` | AC-CPB-18 · `ComprobantesPostgresTests.cs`, `AnonimizacionDeComprobantesTests.cs`, `ComprobanteYNotaTests.cs` | Cumple |
| CPB-30 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Auditoria/AccionesAuditables.Operaciones.cs:59`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Auditoria/Interno/AlertasDeAuditoria.cs:163` | AC-CPB-30 · `ComprobantesPostgresTests.cs`, `AnonimizacionDeComprobantesTests.cs`, `ReaplicacionDeSupresionesTests.cs` | Cumple (ver 3.1) |
| CPB-31 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Areas/Admin/Controllers/SolicitudesDeDatosController.cs:33`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Areas/Admin/Controllers/SolicitudesDeDatosController.cs:98` | AC-CPB-31 · `ComprobantesPostgresTests.cs`, `RegistroDeSupresionesEnObjetosTests.cs`, `PantallasDeUsuariosYSolicitudesTests.cs` | Cumple (ver 3.1) |
| CPB-19 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/Interno/NotasDeAnulacion.cs:12`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Domain/Pedidos/Comprobante.cs:321` | AC-CPB-19 · `ComprobanteEnPagosPostgresTests.cs`, `ComprobanteEnLaCompraTests.cs`, `ComprobanteYNotaTests.cs` | Cumple |
| CPB-20 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/ContratosDeComprobantes.cs:18`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Domain/Pedidos/Comprobante.cs:222` | AC-CPB-19 · `ComprobanteEnPagosPostgresTests.cs`, `ComprobanteEnLaCompraTests.cs`, `ComprobanteYNotaTests.cs` | Cumple |
| CPB-26 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Areas/Admin/Views/AdministracionDePedidos/NotasPendientes.cshtml:3`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Pedidos/PantallasDeComprobantes.cs:29` | AC-CPB-26 · `PantallasDePedidosTests.cs`, `NotasDeAnulacionTests.cs` | Cumple |
| CPB-21 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Auditoria/AccionesAuditables.Operaciones.cs:50`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/Interno/EmisionDeComprobantes.cs:13` | AC-CPB-21 · `EmisionDeComprobantesTests.cs` | Cumple |
| CPB-22 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Carrito/ContratoDelComprobante.cs:34`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Pedidos/ContratosDeComprobantes.cs:37` | AC-CPB-22 · `ContratosDeComprobantesPendientesTests.cs`, `PagosYPedidosRealesTests.cs`, `tests/e2e/pedidos/comprobantes.spec.ts` | Cumple |
| CPB-23 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Pedidos/PantallasDeComprobantes.cs:12`, `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Application/Carrito/Interno/PrepararPasoAlPago.cs:127` | AC-CPB-23 · `ComprobanteEnPagosPostgresTests.cs`, `ComprobanteEnLaCompraTests.cs`, `EmisionDeComprobantesTests.cs` | Cumple |
| CPB-24 | `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Views/Comprobantes/Documento.cshtml`, `.../Verificacion.cshtml`, `.../Areas/Tienda/Views/Checkout/Index.cshtml` | AC-CPB-24 · `PantallasDePedidosTests.cs`, `tests/e2e/pedidos/comprobantes.spec.ts` | Cumple |

Casos límite (spec §6): la compra cerrada sin aprobar, el pago compensado, el cobro sobrante, el reembolso de un pedido sin comprobante y la tienda sin pasarela se prueban en `ComprobantesPostgresTests`, `NotasDeAnulacionTests`, `ComprobanteEnPagosPostgresTests` y las pruebas de Pagos.

## 3. Diferencias encontradas

1. **Heredado, de `transversal-plataforma` (abierto en `progress/hallazgos.md`, 2026-11-21):** ningún anfitrión ejecuta los pasos de restauración, tampoco la reaplicación del registro de supresiones. `Pedidos` registra su paso de depuración y su aplicador de la anonimización a pedido, y ambos se prueban sobre PostgreSQL; hasta que la plataforma orqueste la restauración, una restauración real no los aplica sola.
2. **Corregidas en el cierre:** formularios en las páginas sin referente (el navegador habría enviado `Origin: null` y fallaba el cierre de sesión); la exigencia de los datos se repite con el checkout bloqueado; la etiqueta «RUC» repetida sin RUC configurado; la plantilla de la ruta registrable copiada al Inventario.
3. **Menores abiertos** (`progress/hallazgos.md`): el `return 403` del servidor de gestión de Nginx corre antes de la `location` del código; `rol_pedidos` puede insertar filas en un documento emitido (exige un defecto de la aplicación).
4. **De más respecto de la spec:** `IComprobantesDelPedido.ListarParaElDetalle`, para pintar el detalle sin registrar denegaciones (decisión de T17). No se construyó la lista de comprobantes del prototipo: la spec la excluye.

## 4. Conclusión

El código y las pruebas dirigidas cubren los 31 requisitos; la spec puede pasar a `Done` cuando la coordinación ejecute `dotnet test BabelHub.sln` sin fallos y cambie el resultado de este informe. Despliegue: `ecommerce.env` y `ecommerce-gestion.env` ya generados necesitan `BABELHUB__Comercio__UrlDeLaTienda` (`infra/README.md`).
