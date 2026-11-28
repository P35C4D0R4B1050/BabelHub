---
spec: web-muestrario-de-portada
fecha: 2026-11-28
---

# Verificación — Muestrario automático de la portada

## Resultado: Converge

Los requisitos de la spec cumplen, la revisión de seguridad en contexto aislado no halló nada Bloqueante ni Importante y la batería completa de la rama integrada pasó, con una sola falla ajena a esta feature.

Código verificado: rama `claude/great-davinci-62299a` en `2f3f8c00`, integrada en `claude/v014`; la batería completa corrió sobre `196f912a`, y desde entonces `claude/v014` no cambió código, pruebas ni infraestructura. Verificó quien implementó; `security-reviewer` revisó en contexto aislado.

## 1. Comprobaciones automáticas

| Comprobación | Comando | Resultado |
| :--- | :--- | :--- |
| Compilación sin advertencias | `dotnet build BabelHub.sln -warnaserror` | Correcta |
| Pruebas unitarias | `dotnet test tests/unit/…` | E-commerce 5810/5810; Inventario 2528/2528 |
| Integración afectada y pantallas | `dotnet test tests/integration/…` filtrado a Web, Catálogo, Api (incluye el borde Nginx), Carrito, Pedidos, Devoluciones, paneles y copias de adaptadores | 2207/2207 |
| Batería completa | `dotnet test BabelHub.sln --filter "Categoria!=Lanzamiento&Categoria!=Guiones"` | La corrió la coordinación sobre `196f912a`: integración 5392/5393 y lo demás en verde. La única falla, `RegistroDeSupresionesEnObjetosTests` (almacén de objetos de prueba no disponible bajo carga), pasa sola y está en `progress/hallazgos.md` |
| Prueba de arquitectura | `dotnet test tests/architecture` | 291/291 |
| Specs, planes, tareas y trazabilidad | `dotnet run --project tools/SpecCheck` | Correcta en la rama integrada con la matriz regenerada (`8ea049a7`). Tras este cierre solo queda por regenerar `specs/TRACEABILITY.md`, que hace la coordinación |
| Búsqueda de secretos | `git grep -nIiE "password\s*=\|api[_-]?key\s*=\|secret\s*=" -- src` | 2 coincidencias anteriores, ninguna en archivos de esta feature |
| Archivos del cambio | `git diff --stat` de la rama | Sin `.env`, archivos digitales ni datos personales; los datos de prueba son ficticios |
| E2E | `tests/e2e/catalogo/portada.spec.ts`: 200 obras, Inventario que tarda 5 s y el Nginx real delante | Los 22 casos de escritorio y teléfono pasan; tres fallaron en la primera corrida por conexiones sueltas de Docker al equipo (502 o plazo de conexión) y pasaron al repetirlos. La accesibilidad en WebKit se corrió antes de las últimas correcciones, sin teclado |

## 2. Requisito por requisito

Rutas de código relativas a `src/BabelHub.Ecommerce/`. `Serie` = `BabelHub.Ecommerce.Domain/Catalogo/SerieDeLaPortada.cs`; `Caso` = `…Application/Catalogo/Interno/MuestrarioDeLaPortadaDeLaAplicacion.cs`; `Lecturas` = `…Infrastructure/Catalogo/LecturasDelCatalogoPostgres.cs`; `Vista` = `…Api/Areas/Tienda/Views/Inicio/Index.cshtml`; `Inicio` = `…Api/Areas/Tienda/Controllers/InicioController.cs`. Pruebas: `U` unitarias de `Catalogo`, `I` integración, `E` `tests/e2e/catalogo/portada.spec.ts`.

| Requisito | Evidencia en código | Criterio y prueba | Estado |
| :--- | :--- | :--- | :--- |
| MUE-01 | `Serie:31`, `Lecturas:103` | AC-MUE-01 · U `SerieDeLaPortadaTests`, I `LecturasDeLaPortadaPostgresTests` | Cumple |
| MUE-02 | `Serie:50`, `Vista:15,36` | AC-MUE-02 · U `SerieDeLaPortadaTests`, I `PantallaDeInicioTests`, I (orden y empate en la base) | Cumple |
| MUE-03 | `Serie:50`, `Vista:63` | AC-MUE-02 · U `SerieDeLaPortadaTests` | Cumple |
| MUE-04 | `Serie:50`, `Caso:90` | AC-MUE-03 · U `SerieDeLaPortadaTests` | Cumple |
| MUE-15 | `Serie:19,37`, `Caso:114` | AC-MUE-15 · U `MuestrarioDeLaPortadaTests` (una sola consulta de 50) | Cumple |
| MUE-05 | `Lecturas:121`, `Caso:102`, `Inicio:60` | AC-MUE-04 · I base y pantalla, U orden, E abre una colección | Cumple |
| MUE-06 | `…Views/Shared/_CeldaDeObra.cshtml` | AC-MUE-05 · I `PantallaDeInicioTests` | Cumple |
| MUE-07 | `Vista:66,82` | AC-MUE-04 · I pantalla, E «Todos los digitales» | Cumple |
| MUE-08 | `Vista` (cada sección condicionada) | AC-MUE-06 · I pantalla, U listas cortas | Cumple |
| MUE-16 | `Caso:78`, `Inicio:50` | AC-MUE-16 · U y I pantalla | Cumple |
| MUE-09 | `Caso:73`, `Inicio:47` | AC-MUE-07 · I pantalla con catálogo caído y lento, y su recuperación | Cumple |
| MUE-17 | `Caso:72,87`, `…Infrastructure/Catalogo/RegistroDeFallasDeLaPortada.cs:19` | AC-MUE-17 · I `RegistroDeFallasDeLaPortadaTests`, pantalla, y alerta guardada con la composición real (`ComposicionDelCatalogoTests`) | Cumple |
| MUE-10 | `Caso:87,90`, `Inicio:62` | AC-MUE-08 · U y I | Cumple |
| MUE-11 | `Caso:133`, `Inicio:44`, sin memoria de la selección | AC-MUE-09 · U edición que no se ofrece, I lectura siguiente tras vencer y dar de baja | Cumple |
| MUE-12 | Contrato sin parámetro de persona (`IMuestrarioDeLaPortada`) | AC-MUE-10 · I misma selección con y sin sesión de cliente, sin cookies nuevas | Cumple |
| MUE-13 | `Vista`, `…Api/Web/Estilos/app.css` | AC-MUE-11 · E sin guiones, teclado, movimiento reducido, 375 y 1280 px, dos temas, imagen caída, axe sin críticos ni serios; I sin guiones ni estilos en línea | Cumple |
| MUE-14 | `Caso:38`, `Inicio:40`, `…Infrastructure/Web/ListaDeSucursalesConUltimaConocida.cs`, `infra/nginx/nginx.conf` | AC-MUE-12 · E percentil 75 de 8 visitas detrás del borde real: LCP 1,94 s en escritorio y 2,09 s en teléfono; CLS 0,002; INP ≤ 88 ms | Cumple |

Casos límite (§6): menos obras que las secciones (U y AC-MUE-06) e imagen que no carga (E): probados.

Reglas de §5: stock confirmado con la respuesta reutilizada dentro de su vigencia, número de la colección, subtítulo sin promesa de entrega inmediata y precios del catálogo: cumplen. Límites de SEG-18: probado (E, la solicitud 61 se rechaza con `Retry-After`, muestra la pantalla de WEB-24 y vuelve al pasar): cumple.

Reglas transversales: capas y referencias (arquitectura en verde); página pública sin alcance por sucursal; solo lecturas, sin auditoría de operaciones; fallas simultáneas acotadas (200 registros concurrentes dan una publicación por motivo); estados vacío y no disponible; paridad con `tienda-inicio.html` revisada en capturas a 1280 px (claro) y 375 px (oscuro).

## 3. Diferencias encontradas

| # | Diferencia | Qué se hizo |
| :--- | :--- | :--- |
| 1 | MUE-14: sin compresión en el borde el LCP salía en 2,9 a 3,0 s y las demás pantallas esperaban unos 10 s la lista de sucursales. | Corregido: espera de disponibilidad de 500 ms (R04), destacado sin entrada transparente, lista de sucursales con espera de 1 s y consulta en segundo plano, y Nginx comprimiendo solo los archivos fijos. Falta confirmarlo en el despliegue real. |
| 2 | §5: al superar el límite de visitante, el navegador recibía el `application/problem+json` en crudo. | Corregido: pantalla en español con el motivo, la espera y el reintento; integraciones y htmx siguen en JSON. |
| 3 | `security-reviewer` (Menor): una dirección que solo normalizada parecía un archivo podía salir comprimida. | Corregido en Nginx, con prueba. |
| 4 | `security-reviewer` (Menor): los errores que responde Nginx salían sin cabeceras de seguridad. | Corregido, con prueba. |
| 5 | `security-reviewer` (Menor): con el Inventario lento y sin lista conocida, un encargado legítimo recibía denegación registrada. | Corregido: los permisos esperan la primera lista, con prueba. |
| 6 | Cambios que la spec no pide: aviso de disponibilidad dudosa (CAT-12), celda compartida con el catálogo, etiqueta de disponibilidad en varias líneas y motivos de alerta también en `Shared` y en el Inventario. | Anotados en `decisiones-de-implementacion.md`. |
| 7 | Observado: alguna lectura del catálogo superó 1 s en ráfagas de 60 cargas en el equipo de desarrollo. | Hallazgo Menor para la prueba de carga. |

## 4. Conclusión

Converge: los 17 requisitos cumplen con prueba que los ejercita y las diferencias encontradas están corregidas. Quedan, fuera de la convergencia y registrados en `progress/hallazgos.md`, confirmar la compresión del borde en el despliegue real y medir en la prueba de carga el plazo de 1 s del catálogo.
