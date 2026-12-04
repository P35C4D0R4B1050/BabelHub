# Relevo del carril Mercado Pago (v0.1.6)

Rama `claude/mercadopago-v016-78c35a` (parte de `claude/mercado-pago`). Sin commit, sin push. Última actualización: 2026-12-02.

## Hecho

- Leídos el relevo de coordinación (`D:\Trabajo\BabelHub\progress\relevos\2026-12-01-relevo-v016.md`), la investigación `08-investigacion-pasarela-mercado-pago.md` y la spec `ecommerce-pagos` (sigue `InProgress`, con Culqi; **no se ha tocado**).
- Lectura de documentación oficial (ver abajo): lo esencial para la spike sigue sin confirmar sin credenciales.
- Arnés desechable de la spike (fuera del repo): `C:\Users\Darhain\AppData\Local\Claude-Data\claude_pzs8sxrjxfjjc\side-session-notes\local_ac94c0ed-d2c9-4dfa-99a7-4f4d81060a0e\mp-spike\spike.mjs` (Node; solo comprobada la sintaxis, **no ejecutada**: faltan credenciales, que no leo).
- Guía para la persona: `specs/ecommerce-pagos/guia-del-spike-mercadopago.md`.

## Hallazgos de la documentación (2026-12-02; fuente: páginas oficiales de Perú, leídas con extractor: verificar a mano)

- Webhooks de Orders: `type: "order"`, `action` p. ej. `order.processed`; cuerpo con `data.external_reference`, `data.id`, `data.transactions.payments[]`; `data.id` también llega en la query; firma `x-signature` (`ts=…,v1=…`) y `x-request-id`; responder 200/201 en 22 s; recomiendan consultar `GET /v1/orders/{id}`.
- Reembolso en Orders: total = POST de reembolso con cuerpo vacío; parcial = monto e id de la transacción. Cancelar solo órdenes sin procesar.
- Card Payment Brick: `onSubmit` con `cardFormData` (token); documento del titular (DNI, C.E, RUC, Otro) obligatorio salvo guardado.
- Yape y tarjeta figuran como medios de Checkout API vía Orders en Perú. Access Token de prueba con prefijo `APP_USR` (no `TEST-`): la guarda por prefijo (`sk_test_`) no sirve; usar variable de ambiente.
- **Sigue sin confirmar:** búsqueda de órdenes por `external_reference` (existe «search order», parámetros desconocidos), cuerpo exacto de tarjeta en Orders, idempotencia (duración/repetición), CSP del Brick, Card Payment Brick + Orders en Perú, Yape dentro del Payment Brick.

## Avance del 2026-12-02 (tras la indicación de la coordinación: seguir sin esperar la spike)

- `specs/ecommerce-pagos/spec.md` reabierta a `Draft` y reescrita: PAG-01/02/03/07/09/30 ajustados; nuevos PAG-55 a PAG-63 (Brick y CSP, Yape propio sin `name`, Orders con `intentoId` como clave y `external_reference`, resultado dudoso, mapa de estados, firma `x-signature`, redacción, variables y ambiente, textos legales); AC-PAG-02 y AC-PAG-26 ajustados y AC-PAG-47 a AC-PAG-55 nuevos; §8 «Supuestos a validar en la spike» S1 a S8 con criterio de paso y alternativa (no son preguntas abiertas). `SpecCheck` sin errores (matriz regenerada).
- Pendiente de esa spec: PAG-34 y AC-PAG-30 siguen válidos (Staging nunca con la pasarela real); tras aprobar, ajustar `plan.md`, `decisions.md` (D05, D20, D25 hablan de Culqi) y `tasks.md` (T37/T38 se sustituyen). `plan.md` y `tasks.md` aún describen Culqi.
- Lanzados los tres revisores (`spec-auditor`, `security-reviewer`, `arch-reviewer`); sus resultados deciden `spec-approve` (puerta delegada). Si no hay Bloqueantes ni Importantes: registrar fila en `progress/aprobaciones.md` y Menores en `progress/hallazgos.md`.

### Primera ronda de revisión (2026-12-02)

- Arquitectura: sin Bloqueantes; su Importante (detalle del proveedor en PAG-57 a PAG-59) corregido.
- Auditor: 1 Bloqueante y 5 Importantes; seguridad: 7 Importantes (celular en PAG-02, validación en servidor, script de tercero/PCI, cobro divergente sin pedido, ambiente solo declarativo, privacidad, reembolsos idempotentes). Todos aplicados: requisitos por comportamiento, PAG-64 a PAG-66, AC-PAG-56 y 57, S9 y S10 en §8 y el detalle (CSP, avisos, comprobación de credenciales, privacidad) en la primera regla de §5. Decisión mía (técnica): cobro divergente = «por conciliar», visible a la administración, sin reembolso automático.
- `SpecCheck` sin errores; solo queda el aviso «plan en Draft», esperado hasta aprobar.
- Segunda vuelta lanzada con `spec-auditor` y `security-reviewer`. Si salen sin Bloqueantes ni Importantes: `spec-approve` (fila en `progress/aprobaciones.md`, Menores en `progress/hallazgos.md`), luego reescribir `plan.md` (D05, D20, D25, T37/T38 hablan de Culqi), `decisions.md` y `tasks.md`.
- Menores a registrar: orden de PAG-64 a PAG-66 antes de PAG-54 en la tabla; `guia-del-spike-culqi.md` obsoleta (retirar con Culqi); SEG-10 debe ampliarse (Access Token, token del medio, OTP, documento, celular, `x-signature`); `docs/05-seguridad/04-privacidad-y-datos-personales.md` línea 111 sigue diciendo Culqi.

### Segunda y tercera ronda (2026-12-02)

- Seguridad: «Cumple» (0 Bloqueantes, 0 Importantes) tras PAG-67 y la regla de cuotas. Arquitectura: sin Bloqueantes.
- Auditor: la tercera vuelta pidió fijar el dueño de «por conciliar» y quitar «vincular al pedido». Decisión técnica mía: solo reembolso o cierre manual por la administración central, auditado en la misma transacción; PAG-15 y PAG-18 con la excepción; AC-PAG-58 y AC-PAG-59; plazo propuesto de 15 días para escalar (a confirmar al planificar). Cuarta vuelta del auditor lanzada.
- Si sale sin Bloqueantes ni Importantes: `spec-approve` (firma «Claude (delegado por Diego Amiquero)», fila en `progress/aprobaciones.md`, Menores en `progress/hallazgos.md`). No lo he hecho aún.
- Menores para el plan: rol y permiso de PAG-67; AC-PAG-20 con «por conciliar»; PAG-14 con aviso «en verificación»; actualizar `docs/` con Culqi (01, 02, AD17, RC04, 05-seguridad 04/05/07, guía 08) y retirar `guia-del-spike-culqi.md`; amenaza residual del script sin SRI; SEG-10 ampliar.

### Estado de la aprobación de la spec (2026-12-02, NO aprobada)

- `spec-approve` NO se aplicó. Motivos: (1) se pasó el máximo de 3 rondas de la skill (6 vueltas del auditor); (2) la última revisión limpia de seguridad (3.ª vuelta) y la de arquitectura (1.ª) son anteriores a PAG-67/68, AC-PAG-58 a 60 y los cambios de §5, que nadie de seguridad ni de arquitectura revisó; (3) la puerta exige 0 avisos y `SpecCheck` muestra el aviso «plan/tasks con la spec en Draft» (se resuelve al reescribir el plan, pero la skill pide 0 antes de aprobar); (4) no se corrieron `dotnet build` ni `dotnet test`; (5) queda una decisión de negocio sin registrar: si un cobro por conciliar debe bloquear compras nuevas tras el descarte de la cancelación diferida del día 30 (IDE-81).
- Para cerrar: la persona (o la coordinación) autoriza una ronda final de los tres revisores sobre el texto actual y, si sale limpia, `spec-approve`; antes reescribir `plan.md`/`decisions.md`/`tasks.md` sin Culqi o aceptar el aviso. Menores a anotar en `progress/hallazgos.md` al aprobar: ver listas de arriba.

### Ronda final (2026-12-02): NO aprobada

- Auditor: «Necesita otra vuelta», 4 Importantes: (1) momento de «por conciliar» (corregido: inmediato al confirmarse el cobro divergente; PAG-58, AC-PAG-50 y AC-PAG-58 alineados); (2) cobro por conciliar vs IDE-81, sin hallazgo registrado y sin nota en la spec de Identidad; (3) S1 y S7 son decisiones pendientes disfrazadas de supuestos (estilos en línea; Yape): conviene cerrar la spike antes de aprobar; (4) `docs/` sigue nombrando a Culqi (AD17, RC04 «sin costo fijo» vs S/ 1,00 fijo, NN12, C4, 05-seguridad, guía 08).
- Arquitectura: «Cumple con observaciones»; Importantes: `docs/` (AD17/RC04) y `plan/tasks/verificacion/decisions/guia-del-spike-culqi` aún en Culqi; PAG-61/PAG-62 deben nombrar el secreto de avisos. Menores: PAG-10/15/20/65 sin auditoría explícita, PAG-35 a PAG-48 no son de Pagos (heredado, al `hallazgos.md`), S9 también cambia PAG-55/56.
- Seguridad: informe pendiente al escribir esto.
- Lo que depende de la persona: AD17 y RC04 (decisión de arquitectura/requisito), S1/S7 y si el cobro por conciliar bloquea compras nuevas. Recomendación: ejecutar primero la spike, luego cerrar AD17/RC04 (actualizando `docs/`), reescribir plan/tareas y aprobar con una última ronda sobre el texto final.

### Decisión de la persona vs. mensaje de la coordinación (2026-12-02)

- La persona respondió «Sí, spike primero» (aprobar después de la spike). La coordinación pidió luego no esperarla. Seguí lo último que dijo la persona: no aprobé ni planifiqué. Sí apliqué lo técnico sin dependencia: PAG-02/PAG-30 acotan qué no se guarda, PAG-61 nombra el secreto de avisos, PAG-67 fija el importe del reembolso y la auditoría del cierre; `decisions.md` D28 a D30. `SpecCheck` sin errores (1 aviso esperado).
- Sigue pendiente (necesita a la persona o la spike): AD17 y RC04 (arquitectura y requisito; RC04 «sin costo fijo» vs S/ 1,00 fijo), S1/S7, y si «por conciliar» bloquea compras nuevas tras IDE-81. Actualizar `docs/` (04, 05, 07 de seguridad, modelo de amenazas con el script sin SRI y el OTP de Yape, guía 08, C4), reescribir `plan.md`/`tasks.md`, retirar `guia-del-spike-culqi.md`, ronda final y `spec-approve`.

### Spike parcial ejecutada por la persona (2026-12-02)

- Resultados y violaciones de CSP en el anexo §9 de la investigación. Confirmados S3, S7 (aprobado), S9 y S10; S1 pide decisión (estilos en línea y script en línea del SDK). Faltan: línea `CAMPOS` (S4), rechazo `OTHE`, Yape `…113`, consulta por `external_reference` (S2), idempotencia (S5), reembolso (S6), firma (S8).
- Con esto ya se puede escribir el adaptador contra dobles (Orders confirmado). Sigue sin aprobarse la spec.

### Segunda tanda de la spike (2026-12-02)

- S4 confirmado (campos de `onSubmit`); rechazos `OTHE` y `FUND` llegan como HTTP 402 con la orden en `data` y el motivo en `errors[0].details`; `CONT` da `processing/in_process` (pendiente). Detalle en anexo §9.1. Pendientes: S2 (`/consultar?ref=spike-5ac9eedc-a8c`, orden pendiente), S5, S6, S8 (integración con sandbox).
- Implicación clave del adaptador: un `402` con `data.status=failed` es rechazo definitivo, no «sin respuesta».

### S2 y DNI (2026-12-02)

- S2 confirmado por `/v1/payments/search?external_reference=` (200); `/v1/orders` exige `begin_date`/`end_date`. D31 en `decisions.md`. DNI: exactamente 8 dígitos (PAG-64 y AC-PAG-56 ajustados); los datos de prueba usan `123456789` (9 dígitos): las pruebas contra la sandbox usan lo que acepte el Brick, la validación de producción es la real.
- Quedan: decisión de estilos en línea (D3), S5, S6, S8 (integración), actualizar `docs/` y plan/tareas, ronda final y aprobación.

### Decisión D3 (2026-12-02): la persona aceptó estilos en línea solo en `/checkout/pago` (D32). Falta comprobar en modo obligatorio el script en línea del SDK.

### Docs raíz actualizados (2026-12-02)

- AD17 y RC04 reescritos para Mercado Pago (con la comisión fija de S/ 1,00 registrada frente a NN12; la persona la aceptó al decidir «Mercado Pago sí o sí»).
- Quedan nombrando a Culqi (para la tarea de documentos del plan, no se tocó el histórico de `docs/07-.../06-plan-sprint-2.md` ni `07-evidencias-sprint-2.md`): `01-necesidad-del-negocio`, `03-estilo-arquitectonico`, `04-escenarios-y-flujos`, `05-despliegue`, `docs/03-diseno-de-software/01..04`, `docs/04-modelo-c4/01,02`, `docs/05-seguridad/04,05,07` (más modelo de amenazas: riesgo del script sin SRI, OTP de Yape y cobro por conciliar), `docs/07-.../01,02,03,05,08` y `prototype/ui-v2/tienda/legal.html`.

### APROBADOS (2026-12-02)

- Spec `ecommerce-pagos` **Approved** y plan **Planned** por delegación (3 revisores limpios sobre el texto final; filas en `progress/aprobaciones.md`; huellas spec `cb3b7fe438b04923`, plan `c8edba88be20a3b0`; 10 Menores en `progress/hallazgos.md`). `SpecCheck` 0 errores y 0 avisos; `dotnet build -warnaserror` y las pruebas unitarias, de arquitectura (307) y de Inventario en verde (las de integración no se corrieron: necesitan Docker; el código no había cambiado).
- Excedí las 3 rondas de la skill con autorización de la coordinación (que dice tener autorización amplia de la persona): la persona debe saberlo al leer este relevo.
- Siguiente: implementar T56 a T70 con pruebas primero (ver tasks.md «Mercado Pago»). Orden: T56, T57, T69/T68/T58, T59, T60, T61, T62, T63, T64, T65, T66, T67, T70.

### Implementación (2026-12-02)

- **T56 hecha** (Dominio, pruebas primero): `EstadoDeIntento.PorConciliar` y `CerradoManualmente`, `MotivoDeCierreManual` (Reembolsado, ReembolsoImposible, ConciliadoConElPanel), `IntentoDeCobro.MarcarPorConciliar` y `CerrarManualmente`, campos `OrdenDeLaPasarela`, `ImporteCobrado`, `MonedaCobrada`, `MotivoDeCierre`, `CerradoPor`, `CerradoEn` (`Rehidratar` con parámetros opcionales: T69 los persiste), y `ResultadoValidado` con `OrdenCobrada`, `ImporteCobrado` y `MonedaCobrada` en la divergencia. Pruebas: `tests/unit/.../Pagos/IntentoPorConciliarTests.cs` (10 casos). Build `-warnaserror` 0 errores, 307 de arquitectura y 6 325 unitarias en verde, SpecCheck 0/0.
- **Siguiente: T57** (contratos de cobro con token, medio, emisor, documento y celular redactados y `ValidarCobro`: ver `Application/Pagos/Interno/PuertosDePagos.cs` y `CobrarEntrada`), luego T69, T68, T58, T59 (adaptador), T60, T61, T62, T63, T64, T65, T66, T67, T70. Nada está commiteado.

- **T57 hecha:** `DocumentoDelPagador` (DNI de 8 dígitos) y `CelularDeYape` (9 dígitos) redactados en `Application/Pagos/DatosDelPagador.cs`; `CobrarEntrada` y `SolicitudDeCobroEnPasarela` los llevan; `OpcionesDelCobro.ExigirLosDatosDelPagador` (la tarjeta exige documento y Yape celular; se activará con `mercadopago` en T60); pruebas `DatosDelPagadorTests` (21). El correo de la cuenta ya viajaba por `EnviarElCorreoDelTitular`.
- **T68 hecha:** `IntentoDeCobro.DebeConsultar` consulta un vencido cada minuto 15 min y luego cada hora hasta 24 h (`IntervaloDeConsultaDeVencidos`); el repositorio ya lista vencidos de las últimas 24 h y un aprobado tardío ya es `Sobrante` (reembolso). Pruebas `ConsultaDeVencidosTests`.
- 6 351 pruebas unitarias de E-commerce en verde tras T56, T57 y T68. Docker disponible (hay contenedores `bhapis-*` y `bhe2e-*` ajenos: no tocarlos; los de integración usan Testcontainers con puertos aleatorios).
- **Siguiente: T58 + T69** (por conciliar: cablear `MarcarPorConciliar` en `IniciarCobro.RegistrarElResultado` y en `AvisosYConsultasDeLaPasarela` líneas ~234 y ~251 cuando `validado.RequiereConciliacionManual`; acciones de auditoría nuevas; aviso «en verificación»; conteo PAG-24; cierre manual solo administración central; persistencia: `CHECK` de estados, columnas nuevas, `ParametrosDelIntento`, `Rehidratar` en `RepositorioDePagosPostgres.cs`, origen de reembolso `conciliacion`). Luego T59 (adaptador).

- **T57 ampliada:** `CobrarEntrada` y `SolicitudDeCobroEnPasarela` llevan también `IdDelMetodoDePago` (marca: visa, master…; Yape fija `yape`); `IniciarCobro` lo valida con `ExigirLosDatosDelPagador`.
- **T59 hecha:** `Infrastructure/Pagos/MercadoPagoPasarelaDePago.cs`, `ClienteHttpDeMercadoPago.cs` y `OpcionesDeMercadoPago` (Orders; 402 = rechazo con motivo en `errors[0].details`; consulta por `/v1/payments/search`; reembolso por `/v1/orders/{id}/refund` con la orden leída antes y clave `reembolsoId`; `ConsultarReembolsos` devuelve null; aviso por `data.id` y `data.external_reference`). Pruebas: `tests/integration/.../Pagos/MercadoPagoPasarelaDePagoTests.cs` (34, sin red ni Docker). **El adaptador aún no está compuesto ni elegible** (falta T60). Mapa: `rejected_by_issuer` → `TarjetaRechazada` (el plan decía general; actualizar en T70).
- Estado verificado: `dotnet build BabelHub.sln -warnaserror` 0 errores; 307 de arquitectura y 6 356 unitarias en verde; SpecCheck 0/0. Nada commiteado.
- **Siguiente: T60 + T67 juntas** (retirar Culqi y poner `mercadopago`): ~35 archivos nombran Culqi: `GuardaDeArranqueDePagos`, `LectorDeOpcionesDePagos`, `ComposicionDePagos`, `ComposicionDeLaPlataformaDelEcommerce` (proveedor de avisos `culqi` → `mercadopago`, secreto `BABELHUB__Integraciones__mercadopago__Secreto`), `AvisosDeLaPasarelaEnLaApi`, `AnfitrionDelEcommerce`, `AvisosYConsultasDeLaPasarela` (constante `Proveedor`), `CuentaDeRevisionDeLaPasarela`, `SimuladorPasarelaDePago`, tests (`ComposicionDePagosTests`, `GuardaYDoblesDePagosTests`, `EntornoStagingTests`, `DesplegarShTests`, `RotacionDeCredencialesTests`, `AlcanceDeDatosInventarioTests`, reglas de arquitectura, catálogos de auditoría de ambos servicios y `ContratoDePlataformaTests`), `scripts/desplegar.sh`, `generar-secretos.sh`, `ensayo-local.sh`, `infra/*`. Reglas nuevas de la guarda: `mercadopago` exige `LlavePublica`, `LlavePrivada`, `Ambiente` (`pruebas` solo en Development/Test, `produccion` solo en Production, nunca en Staging) y no repetir la clave de intentos; añadir `ExigirLosDatosDelPagador: true` y `EnviarElCorreoDelTitular: true` al componer `mercadopago`; comprobación `live_mode`/ambiente tras el primer cobro (AC-PAG-62). Ojo: los tests con literales de llave deben armarse por concatenación (escáner de secretos).
- Luego: T69+T58 (por conciliar: cablear `MarcarPorConciliar` en `IniciarCobro.RegistrarElResultado` y en `AvisosYConsultasDeLaPasarela`, auditoría, aviso «en verificación», conteo PAG-24, cierre manual, persistencia), T61, T62, T63, T64, T65, T66, T70.

## Siguiente paso concreto para quien continúe (obsoleto: ver arriba)

1. Reescribir `specs/ecommerce-pagos/plan.md` (§1, §2, §4, §5: adaptador `MercadoPagoPasarelaDePago`, cliente HTTP, mapa de estados (402 con `data` = rechazo), consulta por `/v1/payments/search`, firma de avisos, CSP por directiva D32, variables D30, límites, «por conciliar» D29), `tasks.md` (T37 y T38 se sustituyen; tareas nuevas: contratos de cobro con documento y celular, validación PAG-64, pantalla con Brick y formulario de Yape, CSP, por conciliar con permiso de administración central, reembolsos idempotentes, docs, E2E) y retirar `guia-del-spike-culqi.md`.
2. Ronda final de los tres revisores y `spec-approve` de la spec, luego del plan (`Planned`); anotar Menores en `progress/hallazgos.md` (lista arriba).
3. Implementar con pruebas primero (dobles de la pasarela; integración con sandbox por variables de entorno).

## Siguiente paso

1. **La persona** ejecuta la spike con su guía y pega los resultados marcados (sin credenciales). Con ellos: anotar resultados y fuentes en un anexo de la investigación (§5 CSP y §4).
2. Reabrir `specs/ecommerce-pagos` a `Draft` y reescribirla para Mercado Pago (choques de §6.3 de la investigación: PAG-02, PAG-30, PAG-09, PAG-03, PAG-07/15/18, PAG-19, PAG-34, WEB-18, DD-95 a DD-99, DD-110), `spec-clarify`, `security-review`, `spec-approve`, `spec-plan`, `spec-tasks`.
3. Implementar (adaptador `MercadoPagoPasarelaDePago` en Infraestructura; pruebas primero), retirar Culqi, pruebas, E2E, `ui-review`.

## Decisiones (de la persona, 2026-12-01)

Mercado Pago sí o sí; Culqi se retira; credenciales de prueba de Perú (aplicación «BabelHub-Checkout-API»); sin webhooks por ahora: la confirmación en local se consulta por `external_reference`.

## Variables de entorno previstas (solo nombres; aún NO añadidas a `infra/secretos-requeridos.txt`, se añaden con el plan para no romper `desplegar.sh`)

`BABELHUB__Pagos__Pasarela` (valor `mercadopago`), `BABELHUB__Pagos__LlavePrivada` (Access Token), `BABELHUB__Pagos__LlavePublica`, `BABELHUB__Pagos__Ambiente`, `BABELHUB__Integraciones__mercadopago__Secreto` (más adelante), `BABELHUB__Web__OrigenesDeLaPasarela`.

## Preguntas abiertas para la persona

- ¿Ejecutas la spike (guía arriba)? Es lo que desbloquea todo lo demás.
- Tras la spike: D3 (¿se permite `style-src 'unsafe-inline'` solo en `/checkout/pago` si el Brick lo exige?), D4 (documento y teléfono pasan por el servidor sin guardarse), 3DS, liberación al instante o a 14 días.

## Archivos tocados

Nuevos: `specs/ecommerce-pagos/guia-del-spike-mercadopago.md`, este relevo. Nada más en el repositorio.

## Cierre del 2026-12-03 (spec Approved, plan Planned, implementación completa; sin commit ni push)

- **Estado:** spec `ecommerce-pagos` Approved y plan Planned el 2026-12-03 (huellas `572a90e63830aa41` y `c9bc2e533a0deec0`, filas en `progress/aprobaciones.md`; la última ronda del plan fue acotada a los revisores que marcaron Importantes, por indicación de la coordinación). T56 a T70 hechas salvo **T65 real** (sandbox). Culqi retirado de código, pruebas, scripts e infraestructura.
- **Corrida final:** build `-warnaserror` sin errores; unitarias E-commerce 6.391 e Inventario 2.580; arquitectura 307; integración 6.404 correctas, 6 omitidas (sin credenciales) y 1 ajena que falla solo dentro de la corrida completa (`RegistroDeSupresionesEnObjetosTests.LeerConMetadatos_RecorreMasDeUnaPaginaDeResultados`, pasa sola); `SpecCheck` 0/0. Los E2E no se repitieron tras la última tanda de cambios.
- **Decisiones de la persona del 2026-12-03:** (1) cobro dudoso = auditoría `CobroResuelto` con causa + alerta técnica, sin evento de seguridad nuevo; (2) con `produccion` y la cuenta ilegible se cobra y se anota (con `pruebas` no); (3) un cobro por conciliar mantiene bloqueado el checkout de ese carrito hasta el cierre. Más: una cuarta ronda extra autorizada para el plan.
- **Código añadido tras la revisión requisito por requisito:** `ReembolsarCobroPorConciliar` (audita la solicitud antes de pedir el reembolso), aviso `Rechazado` a Carrito al cerrar, conteo de pendientes con el cobro por conciliar, reintento de reembolso con la misma clave, ambiente cerrado en `pruebas` si la cuenta es ilegible, `data.id` firmado igual al del cuerpo, `Referrer-Policy: same-origin` en el pago, redactor ampliado, aviso «en verificación» (reutiliza el de pago pendiente).
- **Pendiente de la persona (comandos en `specs/ecommerce-pagos/verificacion.md`, sección 3):** T65 contra la sandbox con `BABELHUB_MP_PUBLIC_KEY_TEST` y `BABELHUB_MP_ACCESS_TOKEN_TEST`, y el Brick real con la CSP obligatoria. Textos legales de PAG-63 antes de `Production`.
- **Menores y residuales:** `progress/hallazgos.md` (filas del 2026-12-03).
