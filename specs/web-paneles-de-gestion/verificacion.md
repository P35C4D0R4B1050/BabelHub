---
spec: web-paneles-de-gestion
fecha: 2026-11-28
---

# Verificación — Pantallas de gestión de sucursal, traslados, sucursales y rutas

> La produce la skill `spec-verify` al terminar las tareas. Una spec solo pasa a `Done` si el resultado es **Converge**.

## Resultado: Converge

## 1. Comprobaciones automáticas

| Comprobación | Comando | Resultado |
| :--- | :--- | :--- |
| Compilación sin advertencias | `dotnet build BabelHub.sln -warnaserror` | 0 errores, 0 advertencias |
| Pruebas unitarias | `dotnet test tests/unit/…` | En la batería de la coordinación sobre `196f912a`: E-commerce 5951 y 2553 del Inventario en verde |
| Prueba de arquitectura | `dotnet test tests/architecture` | 301 en verde en la batería; repetida en `8fc366f3`, 301 |
| Integración | Filtros por área (la batería completa la corre la coordinación) | Anfitrión, web, despliegue y restauración: 1842 en verde (tras registrar las pantallas); pantallas, consultas, cliente y composición de los paneles: 274 en verde; web e identidad tras los arreglos de «sin permiso»: 1514, con una falla corregida y repetida en verde; tras cerrar D1, D2 y D4: pantallas, política de textos, acceso, borradores y composición, 383 en verde |
| Batería completa | La de la coordinación sobre `196f912a`, que ya incluye las pantallas y los arreglos de PNL-03 | Herramientas, unitarias y arquitectura en verde; integración 5392 de 5397 con 4 omitidas y 1 falla ajena a la feature (`RegistroDeSupresionesEnObjetosTests…RecorreMasDeUnaPagina…`, almacén de prueba bajo carga, en `progress/hallazgos.md`), que sola pasa (repetida en `8fc366f3`) |
| E2E | `npx playwright test sucursal/paneles` con los dos servicios reales, repetida en `8fc366f3` (con los indicadores ya en el menú) | 17 de 17: recorridos sin guiones, teclado y accesibilidad (axe) en 1280 y 375 px en los dos temas, sin desplazamiento horizontal |
| Specs, planes, tareas y trazabilidad | `dotnet run --project tools/SpecCheck` | Sin errores ni avisos |
| Búsqueda de secretos | `git grep -nIiE "password\s*=|api[_-]?key\s*=|secret\s*=" -- src` | Dos coincidencias que no son secretos (dirección `otpauth` y asignación de una variable) |
| Archivos ajenos al repositorio | `git diff --name-only` | Sin `.env`, archivos digitales ni datos personales |

## 2. Requisito por requisito

| Requisito | Evidencia en código | Criterio y prueba | Estado |
| :--- | :--- | :--- | :--- |
| PNL-01 | `src/…/BabelHub.Ecommerce.Api/Web/InicioDeLaGestion.cs:13`, `src/…/BabelHub.Ecommerce.Api/Web/CierreDelIngresoWeb.cs:23` | AC-PNL-01 · `DestinoDelEncargadoTests.cs`, `RaizDeLaGestionTests.cs`, `paneles-de-gestion.spec.ts` | Cumple |
| PNL-02 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/ResolverMenu.cs:7` | AC-PNL-02 · `MenuDeNavegacionTests.cs`, `PermisosDeLasPantallasTests.cs` | Cumple |
| PNL-03 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/ComunesDeLaGestion.cs:39`, `src/…/BabelHub.Ecommerce.Api/Gestion/SinPermisoDeGestion.cs:16`, `src/…/BabelHub.Ecommerce.Api/Web/FiltroDeAccesoDeLaInterfaz.cs:62` | AC-PNL-03 · `AjustesDeLaGestionTests.cs`, `ResumenEInventarioDeLaGestionTests.cs`, `PermisosDeLasPantallasTests.cs`, `ResumenDeSucursalPantallaTests.cs`, `paneles-de-gestion.spec.ts` y 3 más | Cumple |
| PNL-04 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/ResumenDeSucursalDeLaGestion.cs:10` | AC-PNL-04 · `PanelesDeSucursalDePedidosTests.cs`, `ResumenEInventarioDeLaGestionTests.cs`, `ResumenDeSucursalPantallaTests.cs`, `PedidosPorSucursalPostgresTests.cs`, `paneles-de-gestion.spec.ts`, `ContratosDeLosPanelesDeGestionTests.cs` | Cumple |
| PNL-05 | `src/…/BabelHub.Inventario.Application/Fuentes/Interno/ConsultasDeFuente.cs:12` | AC-PNL-05 · `ConsultasDeFuenteTests.cs`, `ApiDeLosPanelesTests.cs` | Cumple |
| PNL-06 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/ResumenDeSucursalDeLaGestion.cs:10`, `src/…/BabelHub.Ecommerce.Api/Areas/Sucursal/Views/ResumenDeSucursal/Index.cshtml` | AC-PNL-06 · `ResumenEInventarioDeLaGestionTests.cs`, `ConsultasDeFuenteTests.cs`, `ResumenDeSucursalPantallaTests.cs`, `ApiDeLosPanelesTests.cs` y 1 más | Cumple |
| PNL-07 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/InventarioDeLaGestion.cs:9`, `src/…/BabelHub.Ecommerce.Api/Views/Gestion/Inventario.cshtml` | AC-PNL-07 · `ConsultasDeFuenteTests.cs`, `InventarioPantallaTests.cs`, `ApiDeLosPanelesTests.cs` y 1 más | Cumple |
| PNL-08 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/InventarioDeLaGestion.cs:9` | AC-PNL-08 · `EdicionesParaLaGestionTests.cs`, `ResumenEInventarioDeLaGestionTests.cs`, `LecturasDelCatalogoPostgresTests.cs`, `InventarioPantallaTests.cs`, `paneles-de-gestion.spec.ts` | Cumple |
| PNL-09 | `src/…/BabelHub.Inventario.Domain/Fuentes/UnidadesVendidas.cs:14` | AC-PNL-09 · `CalculadoraDeUnidadesVendidasTests.cs`, `ConsultasDeFuenteTests.cs`, `ConsultasDeLosPanelesPostgresTests.cs`, `ContratosDeFuentesYTitularesTests.cs` | Cumple |
| PNL-10 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/AjustesDeLaGestion.cs:13`, `src/…/BabelHub.Ecommerce.Api/Gestion/ControladorDeAjustes.cs:86` | AC-PNL-10 · `AjustesDeLaGestionTests.cs`, `AjustePantallaTests.cs`, `paneles-de-gestion.spec.ts` | Cumple |
| PNL-11 | `src/…/BabelHub.Ecommerce.Api/Gestion/ControladorDeAjustes.cs:86`, `src/…/BabelHub.Ecommerce.Api/Views/Gestion/Ajuste.cshtml` | AC-PNL-11 · `AjustesDeLaGestionTests.cs`, `AjustePantallaTests.cs`, `HttpClienteDeGestionDelInventarioTests.cs`, `paneles-de-gestion.spec.ts` | Cumple |
| PNL-12 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/AjustesDeLaGestion.cs:13`, `src/…/BabelHub.Ecommerce.Api/Views/Gestion/HistorialDeAjustes.cshtml` | AC-PNL-12 · `IngresosReingresosEHistorialTests.cs`, `HistorialDeAjustesPantallaTests.cs`, `ApiDeLosPanelesTests.cs`, `paneles-de-gestion.spec.ts`, `ContratosDeAjustesTrasladosYEventosTests.cs` y 1 más | Cumple |
| PNL-13 | `src/…/BabelHub.Ecommerce.Api/Gestion/ControladorDeAjustes.cs:61` | AC-PNL-13 · `AjustesDeLaGestionTests.cs`, `HistorialDeAjustesPantallaTests.cs` | Cumple |
| PNL-14 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/TrasladosDeLaGestion.cs:10`, `src/…/BabelHub.Ecommerce.Api/Views/Gestion/TrasladosDeSucursal.cshtml` | AC-PNL-14 · `TrasladosDeLaGestionTests.cs`, `ConsultarTrasladosTests.cs`, `TrasladosDeSucursalPantallaTests.cs`, `ApiDeLosPanelesTests.cs`, `paneles-de-gestion.spec.ts`, `ContratosDeAjustesTrasladosYEventosTests.cs` y 1 más | Cumple |
| PNL-15 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/TrasladosDeLaGestion.cs:10`, `src/…/BabelHub.Ecommerce.Api/Gestion/ControladorDeTraslados.cs:61` | AC-PNL-15 · `TrasladosDeLaGestionTests.cs`, `TrasladosDeSucursalPantallaTests.cs` | Cumple |
| PNL-16 | `src/…/BabelHub.Ecommerce.Api/Gestion/ControladorDeTraslados.cs:61`, `src/…/BabelHub.Ecommerce.Api/Views/Gestion/ResultadoDeTraslado.cshtml` | AC-PNL-16 · `TrasladosDeLaGestionTests.cs`, `TrasladosDeSucursalPantallaTests.cs`, `paneles-de-gestion.spec.ts` | Cumple |
| PNL-17 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/TrasladosDeLaGestion.cs:10`, `src/…/BabelHub.Ecommerce.Api/Views/Gestion/SolicitudDeTraslado.cshtml` | AC-PNL-17 · `TrasladosDeLaGestionTests.cs`, `TrasladosDeLaRedPantallaTests.cs`, `TrasladosDeSucursalPantallaTests.cs`, `paneles-de-gestion.spec.ts`, `ContratosDeAjustesTrasladosYEventosTests.cs` | Cumple |
| PNL-18 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/AjustesDeLaGestion.cs:13`, `src/…/BabelHub.Ecommerce.Api/Gestion/ControladorDeAjustes.cs:86` | AC-PNL-18 · `AjustesDeLaGestionTests.cs`, `AjustePantallaTests.cs` | Cumple |
| PNL-19 | `src/…/BabelHub.Ecommerce.Api/Areas/Admin/Controllers/TrasladosDeAdministracionController.cs:15`, `src/…/BabelHub.Ecommerce.Api/Areas/Sucursal/Controllers/TrasladosDeLogisticaController.cs:12`, `src/…/BabelHub.Ecommerce.Api/Views/Gestion/TrasladosDeLaRed.cshtml` | AC-PNL-19 · `TrasladosDeLaGestionTests.cs`, `ConsultarTrasladosTests.cs`, `TrasladosDeLaRedPantallaTests.cs`, `ApiDeLosPanelesTests.cs`, `paneles-de-gestion.spec.ts`, `ContratosDeAjustesTrasladosYEventosTests.cs` y 1 más | Cumple |
| PNL-20 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/SucursalesDeLaGestion.cs:10`, `src/…/BabelHub.Ecommerce.Api/Areas/Admin/Views/Sucursales/Index.cshtml` | AC-PNL-20 · `SucursalesYRutasDeLaGestionTests.cs`, `SucursalesYRutasPantallaTests.cs`, `paneles-de-gestion.spec.ts` | Cumple |
| PNL-21 | `src/…/BabelHub.Ecommerce.Api/Areas/Admin/Controllers/SucursalesController.cs:79` | AC-PNL-21 · `SucursalesYRutasDeLaGestionTests.cs`, `SucursalesYRutasPantallaTests.cs`, `paneles-de-gestion.spec.ts` | Cumple |
| PNL-22 | `src/…/BabelHub.Ecommerce.Api/Areas/Admin/Controllers/RutasController.cs:43` | AC-PNL-22 · `SucursalesYRutasDeLaGestionTests.cs`, `SucursalesYRutasPantallaTests.cs`, `paneles-de-gestion.spec.ts` | Cumple |
| PNL-23 | `src/…/BabelHub.Ecommerce.Infrastructure/Plataforma/HttpClienteDeGestionDelInventario.cs:22`, `src/…/BabelHub.Ecommerce.Api/Gestion/ElementosDeGestion.cs:49` | AC-PNL-23 · `AjustesDeLaGestionTests.cs`, `ResumenEInventarioDeLaGestionTests.cs`, `ComposicionDeLasPantallasDeGestionEnElHostTests.cs`, `InventarioPantallaTests.cs`, `ContratosDeLosPanelesDeGestionTests.cs` y 7 más | Cumple |
| PNL-24 | `src/…/BabelHub.Ecommerce.Infrastructure/Plataforma/HttpClienteDeGestionDelInventario.cs:22`, `src/…/BabelHub.Ecommerce.Api/Views/Gestion/_AvisoDeEscritura.cshtml` | AC-PNL-24 · `AjustesDeLaGestionTests.cs`, `SucursalesYRutasDeLaGestionTests.cs`, `AjustePantallaTests.cs`, `SucursalesYRutasPantallaTests.cs` y 3 más | Cumple |
| PNL-25 | `src/…/BabelHub.Ecommerce.Api/Gestion/ControladorDeGestion.cs:17` | AC-PNL-25 · `PermisosDeLasPantallasTests.cs`, `paneles-de-gestion.spec.ts` | Cumple |
| PNL-26 | `src/…/BabelHub.Ecommerce.Domain/Web/BorradorDePantalla.cs:28`, `src/…/BabelHub.Ecommerce.Api/Areas/Admin/Controllers/SucursalesController.cs:24` | AC-PNL-26 · `BorradorDePantallaTests.cs`, `BorradoresYPrivacidadDeLasPantallasTests.cs`, `ReglasDeContratosTests.cs`, `ContratosDeLosPanelesDeGestionTests.cs` | Cumple |
| PNL-27 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/ResumenDeSucursalDeLaGestion.cs:10` | AC-PNL-06 · `ResumenEInventarioDeLaGestionTests.cs`, `ConsultasDeFuenteTests.cs`, `ResumenDeSucursalPantallaTests.cs`, `ApiDeLosPanelesTests.cs` y 1 más | Cumple |
| PNL-28 | `src/…/BabelHub.Ecommerce.Application/Web/Interno/AjustesDeLaGestion.cs:13`, `src/…/BabelHub.Ecommerce.Api/Views/Gestion/Ajuste.cshtml` | AC-PNL-28 · `PanelesDeSucursalDePedidosTests.cs`, `AjustesDeLaGestionTests.cs`, `AjustePantallaTests.cs`, `ApiDeLosPanelesTests.cs`, `ContratosDeAjustesTrasladosYEventosTests.cs` y 3 más | Cumple |
| PNL-29 | `src/…/BabelHub.Ecommerce.Api/Gestion/ControladorDeTraslados.cs:61`, `src/…/BabelHub.Ecommerce.Api/Areas/Admin/Controllers/SucursalesController.cs:79` | AC-PNL-29 · `SucursalesYRutasDeLaGestionTests.cs`, `TrasladosDeLaGestionTests.cs`, `SucursalesYRutasPantallaTests.cs`, `TrasladosDeLaRedPantallaTests.cs`, `paneles-de-gestion.spec.ts` y 1 más | Cumple |
| PNL-30 | `src/…/BabelHub.Ecommerce.Api/Views/Gestion/_Traslado.cshtml` | AC-PNL-14 · `TrasladosDeLaGestionTests.cs`, `ConsultarTrasladosTests.cs`, `TrasladosDeSucursalPantallaTests.cs`, `ApiDeLosPanelesTests.cs`, `paneles-de-gestion.spec.ts`, `ContratosDeAjustesTrasladosYEventosTests.cs` y 1 más | Cumple |

Casos límite de la spec (§5 y §6): sucursal nueva elegible al momento (`SucursalesYRutasDeLaGestionTests`), Catálogo caído (`InventarioPantallaTests`), encargado que cambia de sucursal y edición dada de baja en la elección de libro (`TrasladosDeLaGestionTests`), orden y enlaces de las alertas (`ResumenEInventarioDeLaGestionTests`, `ResumenDeSucursalPantallaTests`). La revisión de la sesión en cada pantalla (WEB-45) y la pérdida de sesión al cambiar de rol (WEB-32) son de `web-base` e `identidad-seguridad`.

Revisiones en contexto aislado sobre las pantallas: arquitectura sin Bloqueantes ni Importantes; seguridad con un Importante (dos accesos denegados por un rechazo), corregido en `9718be8b` y `4e28db26`. Los Menores están en `progress/hallazgos.md`.

`ui-review`: revisadas capturas del E2E (resumen, inventario, traslados y sucursales) contra el sistema de diseño; sin diferencias que corregir. En 375 px la tabla del inventario se desplaza dentro de su región, no la página.

## 3. Diferencias encontradas

| # | Diferencia | Qué se hizo |
| :--- | :--- | :--- |
| D1 | PNL-03: pedir algo ajeno con un dato de más o mal formado respondía 400 o 404 sin registrar acceso denegado. | Corregido: la Presentación pregunta el alcance a la Aplicación (`IAlcanceDeGestion`) antes de contestar que el dato está mal. |
| D2 | PNL-03: un visitante iba al ingreso sin evento `sin-sesion`. | Corregido en las pantallas de gestión: un evento por intento, también con la sesión vencida. |
| D3 | La batería completa no se había ejecutado en este carril. | Ejecutada por la coordinación sobre `196f912a`; su única falla es ajena y sola pasa. |
| D4 | WEB-25: en el host real la política de textos pendientes llevaba al ingreso antes de conservar lo escrito, así que en las pantallas de gestión no se guardaba nada al vencer la sesión (las pruebas usaban un anfitrión sin esa política). | Corregido y probado con la política montada (`AccesoConLaCanalizacionRealTests`). |

## 4. Conclusión

Converge: los requisitos cumplen, la batería completa y las E2E cubren las pantallas y no quedan diferencias abiertas; los Menores siguen en `progress/hallazgos.md`.
