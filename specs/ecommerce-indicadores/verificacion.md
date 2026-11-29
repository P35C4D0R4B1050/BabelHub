---
spec: ecommerce-indicadores
fecha: 2026-11-28
---

# Verificación — Indicadores

## Resultado: Converge

## 1. Comprobaciones automáticas

| Comprobación | Comando | Resultado |
| :--- | :--- | :--- |
| Compilación sin advertencias | `dotnet build BabelHub.sln -warnaserror` | 0 errores, 0 avisos en `8fc366f3`. |
| Pruebas | `dotnet test` (dirigidas) | En `8fc366f3`: unitarias del E-commerce 5952/5952; integración de `Web`, `Gestion`, indicadores y las cifras de Pagos, Pedidos e Inventario 1247 de 1248 (la restante, una aserción mal escrita, corregida) y, tras corregirla, `Gestion` e indicadores 154/154. |
| Prueba de arquitectura | `dotnet test tests/architecture` | 301/301. |
| Batería completa | La de la coordinación sobre `528cf6db`, que ya incluye las pantallas y los arreglos de las revisiones | En verde (unitarias 8751, arquitectura 302, SpecCheck 23, cobertura 31 e integración) salvo dos fallas del entorno ajenas a la feature (`NginxDelBordeTests` con otra corrida a la vez y la del almacén de objetos bajo carga), que repetidas pasan (48 de 48); anotadas en `progress/hallazgos.md`. |
| E2E | `tests/e2e/administracion/indicadores.spec.ts` | 11/11 en `8fc366f3` contra los dos servicios reales en un entorno aislado. |
| Specs, planes, tareas y trazabilidad | `dotnet run --project tools/SpecCheck` | 29 specs, 0 avisos. |
| Búsqueda de secretos | `git grep -nIiE "password\s*=\|api[_-]?key\s*=\|secret\s*=" -- src` | 2 coincidencias, las mismas que había antes de esta feature. |

## 2. Requisito por requisito

Rutas de código bajo `src/BabelHub.Ecommerce/`. App = `BabelHub.Ecommerce.Application/Web/Interno/`, Dom = `BabelHub.Ecommerce.Domain/Web/`, Api = `BabelHub.Ecommerce.Api/`.

| Requisito | Evidencia en código | Criterio y prueba | Estado |
| :--- | :--- | :--- | :--- |
| KPI-01 | Api `Areas/Admin/Controllers/IndicadoresDeAdministracionController.cs`, `Areas/Sucursal/Controllers/IndicadoresDeSucursalController.cs`; menú en App `ResolverMenu.cs` | AC-KPI-01 · `IndicadoresPantallaTests`, `MenuDeNavegacionTests`, E2E | Cumple |
| KPI-02 | App `IndicadoresDeLaWeb.cs:93` (permiso antes de llamar a nadie); rutas con `[ParametroDeSucursal]` | AC-KPI-02 · `IndicadoresDeLaWebTests`, pruebas de cada módulo y del Inventario, `ContratosDeLosIndicadoresTests`, `AccesoConLaCanalizacionRealTests`, E2E | Cumple |
| KPI-03 | Dom `PeriodoDeIndicadores.cs:32` | AC-KPI-03 · `ReglasDeLosIndicadoresTests` | Cumple |
| KPI-04, KPI-05, KPI-20 | App `IndicadoresDeLaWeb.cs:223` y las cifras de Pagos y Pedidos | AC-KPI-04, 05, 20 · `CifrasDeVentasTests`, `CifrasDeVentasDeLaAplicacionTests`, `PedidosPorSucursalPostgresTests` | Cumple (ver §3) |
| KPI-07 | App `IndicadoresDeLaWeb.cs:252` | AC-KPI-07 · `CifrasDeVentasTests`, `PedidosPorSucursalPostgresTests` | Cumple |
| KPI-08 | Dom `RankingDeTitulos.cs:15` | AC-KPI-08 · `ReglasDeLosIndicadoresTests`, `IndicadoresDeLaWebTests` | Cumple |
| KPI-09, KPI-10 | App `IndicadoresDeLaWeb.cs:283` y `:318`; resumen de traslados del Inventario | AC-KPI-09, 10 · `ResumenDeTrasladosTests`, `ApiDelResumenDeTrasladosTests`, `IndicadoresDeLaWebTests` | Cumple |
| KPI-11, KPI-24 | Dom `RepartoDeReembolsos.cs:32` y `:68` | AC-KPI-11, 24 · `ReglasDeLosIndicadoresTests`, `RepositoriosDePagosPostgresTests` | Cumple |
| KPI-12, KPI-21 | App `IndicadoresDeLaWeb.cs:143` y `:187`; Api `Views/Gestion/Indicadores.cshtml` | AC-KPI-12, 21 · `IndicadoresDeLaWebTests`, `IndicadoresPantallaTests` | Cumple |
| KPI-13 | App (ceros por sucursal); la vista dice «Sin movimiento en el periodo.» | AC-KPI-13 · `IndicadoresDeLaWebTests`, `IndicadoresPantallaTests` | Cumple |
| KPI-14, KPI-18 | App `DescargaDeIndicadoresDeLaWeb.cs:21`; Api `Gestion/ControladorDeIndicadores.cs` | AC-KPI-14, 18 · `IndicadoresDeLaWebTests`, `IndicadoresPantallaTests`, E2E | Cumple |
| KPI-15 | Dom `ArchivoDeCifras.cs` | AC-KPI-15 · `ArchivoDeCifrasTests` | Cumple |
| KPI-16 | App `DescargaDeIndicadoresDeLaWeb.cs:78` (sin registro no hay archivo) | AC-KPI-16 · `IndicadoresDeLaWebTests` | Cumple |
| KPI-17 | Sin identificadores en el contrato; `no-store` y `nosniff` en Api `ControladorDeIndicadores.cs:76` | AC-KPI-17 · `IndicadoresDeLaWebTests`, `IndicadoresPantallaTests` | Cumple |
| KPI-22 | App `IndicadoresDeLaWeb.cs:110`; parámetros estrictos en Api | AC-KPI-22 · `IndicadoresDeLaWebTests`, `IndicadoresPantallaTests` | Cumple |
| KPI-23 | App `IndicadoresDeLaWeb.cs:136`; tope en Infrastructure `Web/AlcanceDeCalculoPorGrupo.cs` | AC-KPI-23 · `IndicadoresDeLaWebTests`, `AlcanceDeCalculoPorGrupoTests`, `IndicadoresConPedidosRealesTests` | Cumple |
| KPI-19 | Api `Views/Gestion/Indicadores.cshtml` (tablas; barras de adorno ocultas) | AC-KPI-19 · `IndicadoresPantallaTests`, E2E sin guiones, teclado, 1280 y 375 px, dos temas, axe | Cumple |

Casos límite de la sección 6: el límite de uso con su espera está probado; «un título dado de baja sigue contando» sale del título copiado en la venta y «un encargado que cambia de sucursal ve solo la actual» del alcance de la sesión (`web-base`), ninguno con prueba propia de indicadores.

Revisiones en contexto aislado de las pantallas (sobre `05197912`): arquitectura sin Bloqueantes ni Importantes; seguridad con un Importante (un encargado que pedía otra sucursal por la consulta recibía «dato inválido» sin acceso denegado), corregido en `8fc366f3` junto con «Reintentar», el selector sin la lista y la etiqueta «Recibido en la sucursal» del archivo. Los arreglos no se volvieron a pasar por los revisores. El servidor se revisó en su carril, sin Bloqueantes ni Importantes.

`ui-review`: capturas del E2E (administración y encargado, dos temas, 1280 y 375 px) contra `prototype/ui-v3`: cifras en tabla con barras de adorno; el contrato no entrega la serie diaria del prototipo. En 375 px las tablas anchas se desplazan dentro de su región.

## 3. Diferencias encontradas

- La batería completa con las pantallas: ejecutada en `528cf6db` (arriba).
- El «costo de envío» de KPI-20 (envío de los pedidos pagados en el periodo con alguna línea sin anular), confirmado por la persona responsable el 2026-11-28 (DD-201).
- Dos casos límite se cumplen por construcción y sin prueba propia: el título sale copiado de la venta (el Catálogo no se consulta) y la sucursal del encargado es la de su sesión (AC-KPI-02).
- Menores registrados en `progress/hallazgos.md`.

## 4. Conclusión

Converge: los requisitos cumplen con prueba, la batería completa y las E2E cubren las pantallas y no quedan diferencias abiertas; los Menores siguen en `progress/hallazgos.md`.
