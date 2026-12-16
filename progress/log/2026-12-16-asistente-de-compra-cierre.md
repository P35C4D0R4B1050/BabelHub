# 2026-12-16 — Asistente de compra: pruebas finales y verificación (`asistente-compra-ia` → Done)

Carril del asistente, rama `claude/vibrant-bhaskara-0da75e`, en piloto automático por encargo de la persona responsable (vía la sesión coordinadora). Sin push.

## Qué se hizo

- **T19 y T20** (`e65b8835`, `8fc76cd6`, `3f8faf47`): integración HTTP de `POST /asistente/consultas` con PostgreSQL migrado y el almacén de contadores con la ACL real (rol, textos, antifalsificación, marca de sesión, límites, tope, apagado, verificación de persona, siembra del texto sin rastro en el servidor) y AC-ASI-19 en proceso con 50 consultas a la vez. Se corrigieron las causas de intermitencia (conexiones de PostgreSQL por anfitrión y contadores compartidos), sin debilitar las pruebas.
- **T21** (`13c41a3b`, `d4ad6d4f`, `f124b057`): E2E del panel con Playwright en escritorio, teléfono y WebKit (60/60) y `ui-review` en claro, oscuro y teléfono; pruebas de integración que trazan AC-ASI-26, 27, 28 y 34. La comprobación de CSP usa el evento `securitypolicyviolation`; en WebKit se ignora solo la violación que el motor da para todo `<select>` nativo (hallazgo Menor de web-base), con prueba de sensibilidad y sin relajar la CSP.
- **T22** (`290b1c3a`, `1e98c7ff`, `bd2789f2`): evaluación de 20 preguntas contra la API real (cinco corridas, llave solo en el entorno del proceso) en `specs/asistente-compra-ia/evaluacion-manual.md`. Corrigió tres defectos (ASI-31 decidido por el servidor, etiquetas de la ayuda tomadas por títulos ajenos, frases de las instrucciones que el detector de filtración descartaba) y agregó la regla del título incompleto (caso límite de §6). Costo medido: 163 µUS$ por consulta con la caché caliente.
- **T24** (`0714c9a4`): escenario k6 `checkout-con-asistente` contra la tienda local con el simulado lento (`tests/load/ejecutar-tienda.sh`): p95 del checkout 125 ms sin y 168 ms con 50 clientes del asistente, 0 % de errores; evidencia en `progress/evidencias/k6/2026-12-16-asistente/` sin cookies ni tokens.
- **Revisión de seguridad** de los cambios desde `f0ddca1e`: «Cumple con observaciones»; sus 3 Menores corregidos en `4a4c9838`.
- **Verificación:** `specs/asistente-compra-ia/verificacion.md` con **Converge**; la spec pasa a `Done`. Batería como la de `ci.yml` en verde sobre `4a4c9838` (Ecommerce unitarias 6796, Inventario 2591, integración 6064, arquitectura 313, herramientas, SpecCheck sin avisos; cobertura del módulo 94,7 % / 94,5 %).

## Decisiones

Registradas en `specs/asistente-compra-ia/decisiones-de-implementacion.md` (filas T19–T24): la carga mide la tienda local de E2E porque el entorno de `tests/load/entorno` solo tiene el Inventario; «no tapa precios ni acciones» se comprueba como «nada queda inalcanzable»; las etiquetas citadas de la ayuda solo cuentan como nombres permitidos si no traen cifras, plazos ni direcciones.

## Pendiente / siguiente

- B06 sigue abierto: la activación del adaptador real en producción espera los pasos de la persona (base legal de la transferencia, términos del proveedor y límite de gasto en su consola).
- Hallazgos Menores abiertos en `progress/hallazgos.md`: la cifra de la consulta como «10 años» descarta el texto (conservador), el aviso de CSP de WebKit sobre `<select>` (confirmar en Safari real y aplicar el mismo filtro en otros E2E), y los heredados del orden de patrones y límites y del gasto reservado ante una caída del proveedor.
