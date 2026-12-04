# Investigación: Mercado Pago (Perú) como pasarela en lugar de Culqi

**Fecha:** 2026-12-01. **Estado:** investigación; no cambia ningún requisito, decisión (AD17, RC04), spec ni código.

**Cómo leerlo.** Cada afirmación externa lleva su fuente (`[F…]`, URLs al final). **Sin confirmar** = no se encontró o no se leyó. **(búsqueda)** = sale del resumen de un buscador, no de la lectura de la página. Las páginas `.md` se leyeron con un extractor automático: antes de planificar conviene comprobar a mano nombres de campos y cifras. Lo marcado **(propuesta)** o **(inferencia)** es criterio propio. Se usaron 25 consultas web.

## 0. Recomendación

1. **Bricks, sí, pero «Card Payment Brick + formulario propio de Yape»**, no el Payment Brick: no está confirmado que el Payment Brick muestre Yape en Perú (§2) y sus medios extra (PagoEfectivo, billetera) chocan con la spec.
2. **Cobrar con la API de Orders** **(propuesta)**; la combinación Card Payment Brick + Orders en Perú se prueba antes de planificar (§4.2).
3. **Antes de reabrir la spec, un spike de CSP.** La documentación leída no dice qué orígenes ni qué estilos exige Bricks (§5). Si exige `unsafe-inline` en scripts, o no se acepta en estilos, la alternativa es Checkout Pro.

## 1. Opciones de integración

| Aspecto | Checkout Pro | Checkout Bricks | Checkout API (formulario propio) |
| :--- | :--- | :--- | :--- |
| Dónde paga | En Mercado Pago, por redirección con una preferencia (**sin confirmar**: no se leyó su documentación; la redirección con preferencia consta para la billetera de Bricks [F14]) | En nuestra página, con módulos ya hechos [F1] | En nuestra página [F11] |
| Medios en Perú | **Sin confirmar** | Tarjetas, cuenta de Mercado Pago y Yape [F1]; ver §2 | Tarjetas, Yape, PagoEfectivo ATM y PayCash [F11] |
| Personalización | Baja (**sin confirmar**) | Temas e identidad de marca, elegir medios [F1] | Total (**inferencia**) |
| Qué toca nuestro servidor | Nada del medio de pago (**inferencia**) | Token y datos del pago que entrega `onSubmit` [F6] | Token y datos del pago; el código de la página captura más |
| PCI | La menor carga (**inferencia**) | La documentación dice que procesa la tarjeta de forma segura y simplifica PCI [F1]. Nivel SAQ y uso de iframes: **sin confirmar** | **Sin confirmar** |
| Esfuerzo aquí (**inferencia**) | Medio: preferencia, retorno, webhook; casi sin CSP | Medio-alto: JS, CSP, adaptador | Alto |

**Sobre Bricks.** Es razonable: mantiene al comprador en la tienda, no recibimos datos de tarjeta y ahorra el formulario. Sus costes aquí: un script de tercero que rompe parcialmente el «sin CDN» (la pantalla ya prevé el script de la pasarela, WEB-18) y una CSP aún desconocida.

## 2. Bricks y medios en Perú

Bricks disponibles: Payment, Card Payment, Wallet y Status Screen [F1] (el detalle por país de cada uno no se publica en esa página).

| Medio en el Payment Brick | Situación |
| :--- | :--- |
| Tarjeta de crédito, débito y prepago | Confirmado (`creditCard`, `debitCard`, `prepaidCard`) [F2][F4] |
| PagoEfectivo | Confirmado (`atm` con `pagoefectivo_atm`) [F2][F4]; queda `pending` / `pending_waiting_payment` con una URL de instrucciones [F5]. El ejemplo inicial usa además `ticket` [F3] |
| Billetera Mercado Pago | Confirmado (`mercadoPago`); exige `preferenceId`; `wallet_purchase` obliga a iniciar sesión [F3][F4] |
| **Yape dentro del Brick** | **Sin confirmar.** El resumen general lista Yape entre los medios de Bricks [F1], pero las guías de configuración y de otros medios del Payment Brick no lo mencionan ni documentan una clave `yape` o `bankTransfer` [F4][F5]. La demo de Perú muestra «Transferencia bancaria» [F25] y la referencia de medios agrupa Yape en `bank_transfer` [F26] (ambos, búsqueda) |
| **Yape por Checkout API (Orders)** | Confirmado [F8] |

**Tokenización de Yape [F8]:** la persona escribe su teléfono y el OTP de 6 dígitos de la app; en el navegador, `mp.yape({ otp, phoneNumber }).create()` devuelve `id` (de un solo uso: uno nuevo por intento). Alternativa sin SDK: `POST /platforms/pci/yape/v1/payment?public_key=…` con `phoneNumber`, `otp` y `requestId`. La orden lleva `payment_method.id = "yape"`, `type = "debit_card"` y el `token`; además `payer.email` y **`payer.phone` (`area_code` 51 y número) obligatorios**. Tope por operación: S/ 500, 900 o 2 000 según la configuración de la app de Yape.

**(Propuesta)** El formulario de Yape es HTML nuestro con campos **sin atributo `name`** (así el OTP no llega al servidor), dentro de la CSP de `/checkout/pago`.

## 3. Cuenta, credenciales y producción

| Tema | Hallazgo |
| :--- | :--- |
| Persona natural sin RUC | La cuenta personal pide DNI; la de negocio, RUC y representante legal [F21] (búsqueda). Que una persona sin RUC pueda activar credenciales productivas de Checkout y vender de forma habitual: **sin confirmar** |
| Términos | Uso en nombre propio, no por cuenta de terceros [F20] (búsqueda; la página parece antigua). Términos vigentes y rubros restringidos: **sin confirmar** |
| Requisito básico | Cuenta de vendedor y SSL [F1] |
| Credenciales de prueba | Public Key y Access Token en *Tus integraciones › aplicación › Credenciales* [F14]. Prefijos (`TEST-`, `APP_USR-`): **sin confirmar** |
| Usuarios de prueba | Vendedor y comprador, desde *Tus integraciones*; para billetera se usan las credenciales productivas del vendedor de prueba. El correo del pagador debe ser distinto al de la cuenta propia [F14]. Si acepta dominios `.test`: **sin confirmar** |
| Producción | Activar credenciales productivas, SSL, webhooks, reportes de conciliación y **medición de calidad** (manual con el ID de un pago productivo, o automática mensual) [F15]. Revisión previa del sitio o puntaje mínimo: no aparecen, **sin confirmar** |
| Comisión | 3,49 % + S/ 1,00 (al instante) o 3,29 % + S/ 1,00 (14 días) [F18]; la asignación de cada cifra la infirió el extractor y coincide con Link de pago, que añade **+ IGV** [F19] (búsqueda). IGV en Checkout, tarifa por medio (Yape) y otros plazos: **sin confirmar** |
| Ejemplo (**inferencia**, venta de S/ 50, con IGV 18 %) | Al instante ≈ S/ 3,24; a 14 días ≈ S/ 3,12 |
| Reembolsos | Totales o parciales, requieren saldo suficiente, hasta **90 días** desde la aprobación [F17] |
| Límites de cobro o retiro de la cuenta | **Sin confirmar** (solo el tope de Yape [F8]) |

**Datos de prueba.** Tarjetas [F13] (vencimiento 11/30): Visa `4009 1753 3280 6176`, Mastercard `5031 7557 3453 0604` (CVV 123), Amex `3711 803032 57522` (CVV 1234), débito Mastercard `5178 7816 2220 2455`. El titular elige el resultado: `APRO` aprobado, `OTHE` rechazo general, `CONT` pendiente, `CALL`, `FUND`, `SECU`, `EXPI`, `FORM`; documento `123456789` en `APRO` y `OTHE`. Que sirvan igual en Perú y con Orders: **sin confirmar**. 3DS: `5483 9281 6457 4623` (correcto) y `5361 9568 0611 7557` (no autorizado) [F16].

Yape [F9] (OTP `123456`): `111111111` aprobado (`processed`/`accredited`); `…112` `required_call_for_authorize`; `…113` `insufficient_amount`; `…114` `processing_error`; `…115` `invalid_card_token`; `…116` `max_attempts_exceeded`; `…117` y `…118` `bad_filled_card_data` (todos `failed`).

## 4. Técnica

### 4.1 SDK y datos del Brick

- Script: `https://sdk.mercadopago.com/js/v2`; `new MercadoPago(publicKey)` y `mp.bricks()` [F7]. Versión menor exacta y soporte de SRI: **sin confirmar** (**inferencia:** `v2` cambia sin aviso, así que no se podría fijar un hash). `locale: 'es-PE'`: **sin confirmar**.
- Al salir de la pantalla: `controller.unmount()` [F3].
- Datos para el cobro con tarjeta: `token`, `payment_method_id`, `installments`, `issuer_id`, `payer.email`, `payer.identification.type` y `.number` [F6]. La guía no define el objeto `formData` ni qué campos son obligatorios en Perú (su ejemplo usa `CPF`, de Brasil): **sin confirmar**. En el frontend el Brick puede nombrarlos distinto (`issuer_id`, `transaction_amount`): comprobar en el spike.

### 4.2 API: Orders o Payments

| | Payments (`POST /v1/payments`) | Orders (`POST /v1/orders`) |
| :--- | :--- | :--- |
| Guías de Bricks en Perú | La usan [F6][F5] | La guía de Perú de Yape la usa [F8]; el índice lista personalización de Card Payment bajo Orders [F24] |
| Recomendación oficial | Marcada «legacy», solo correcciones [F22][F23] (**búsqueda, sitios de Argentina y Brasil**; las páginas de Perú leídas no lo dicen [F11][F12]) | Recomendada para integraciones nuevas [F23] (búsqueda); en Argentina, con Card Payment Brick [F29] (búsqueda) |
| Importe | `transaction_amount` numérico [F6] | `total_amount` y `amount` como texto `"100.00"` [F8] |
| Moneda y país | `PEN`, `MPE` (**inferencia** para Payments) | `PEN`, `MPE`, `PER` [F8] |
| Idempotencia | `X-Idempotency-Key` obligatorio [F6] | Igual [F8] |
| Duración de la clave y respuesta ante repetición | **Sin confirmar** | **Sin confirmar** |

### 4.3 Estados, 3DS, consulta y reembolsos

| Tema | Hallazgo |
| :--- | :--- |
| Orders [F8][F9] | Modo `automatic`: respuesta síncrona; `processed`/`accredited` aprobado, `failed` + `status_detail` rechazado. Modo `manual`: `action_required`, luego `/process`; vence según `expiration_time` |
| Payments | `approved`; `pending`/`pending_challenge` [F16]; `pending`/`pending_waiting_payment` [F5]. Lista completa (`rejected`, `in_process`, `cc_rejected_*`): **sin confirmar** |
| 3DS 2.0 [F16] | Se activa con `three_d_secure_mode: "optional"`; si queda `pending_challenge`, se pasa `three_ds_info` (`externalResourceURL`, `creq`) al Status Screen Brick; el desafío debe empezar en 30 s. Orígenes del iframe, 3DS en Orders y si se puede imponer sin pedirlo: **sin confirmar** |
| Consulta | **Sin confirmar** (no se leyó la referencia): lectura por id y búsqueda por `external_reference`. Es **bloqueante** para PAG-07: tras un tiempo agotado no tenemos id |
| Reembolso | Orders: `POST /v1/orders/{order_id}/refund`; manual sin procesar: `/cancel` [F8]. Cuerpo parcial, ruta en Payments e idempotencia: **sin confirmar**. Plazo y saldo: [F17]. Cancelar solo `pending` o `in_process`; sin confirmar, expira a los 30 días [F17] |
| Límites de la API | Ante `429`, esperar `Retry-After` [F8]. Cuotas y latencias: **sin confirmar** |

### 4.4 Webhooks [F10] (variante de pagos; la de Orders [F24] no se leyó)

- Cuerpo: `id`, `live_mode`, `type` (p. ej. `payment`), `date_created`, `user_id`, `api_version`, `action`, `data.id`.
- Cabecera `x-signature`: `ts=…` y `v1=…` (**el `ts` real viene en segundos**, 10 dígitos: observado el 2026-12-04 con la sandbox; la documentación lo da por milisegundos). Manifiesto: `id:[data.id de la URL];request-id:[x-request-id];ts:[ts];` (`data.id` en minúsculas; se quita la parte ausente). `v1` = HMAC-SHA256 en hexadecimal con la clave secreta del panel (no vence; se puede renovar). Comparar en tiempo constante.
- Responder 200 o 201 en **22 s**; si no, reintenta cada 15 min y tras el tercero espacia más.
- **Los pagos de prueba no envían avisos**; se prueba con el simulador del panel. IPs de origen: **sin confirmar**.
- **(Inferencia)** El cuerpo no entra en la firma: solo vale `data.id`, y siempre se consulta el estado (ya lo exige PAG-19).

## 5. CSP

| Directiva | Documentado | Hoy en `/checkout/pago` |
| :--- | :--- | :--- |
| `script-src` | `https://sdk.mercadopago.com` [F7]; otros scripts: **sin confirmar** | `'self'`, nonce y orígenes configurados |
| `frame-src` | **Sin confirmar** | Orígenes configurados |
| `connect-src` | **Sin confirmar** (la API del servidor es `https://api.mercadopago.com` [F6]; que el navegador la use es hipótesis) | `'self'` y configurados |
| `img-src` | **Sin confirmar** | `'self' data:` (no configurable) |
| `style-src` | **Sin confirmar**, incluido si necesita `unsafe-inline` o admite nonce | `'self'` (sin nonce ni terceros) |
| `font-src` | **Sin confirmar** | `'self'` |

No se halló guía oficial de CSP; solo un hilo comunitario, no verificado, que permite estilos en línea [F28] (búsqueda). `OpcionesDeContenidoWeb` rechaza comodines: habrá que listar cada host.

**Cómo comprobarlo (propuesta; 0,5 a 1 día):**

1. Página desechable en local, fuera del repositorio, con credenciales de prueba, servida con `Content-Security-Policy-Report-Only` igual a la actual más `script-src https://sdk.mercadopago.com`.
2. Anotar cada evento `securitypolicyviolation` (directiva, `blockedURI`, `sourceFile`) y los hosts de la red, en Chromium, Firefox y WebKit: montaje, tarjeta aprobada y rechazada, Yape y `unmount`.
3. Añadir orígenes exactos y repetir en modo **obligatorio** hasta cero violaciones; probar estilos sin `unsafe-inline`, con nonce y con hashes.
4. Revisar si carga un script antifraude o de huella del dispositivo (**hipótesis**; afecta a privacidad) y si usa `eval` o *workers*.

**Regla de decisión (propuesta):** nada de `unsafe-inline` ni `unsafe-eval` en `script-src`. Si solo falta en `style-src`, decide la persona (D3). Si no, Checkout Pro (con redirección tras un POST, `form-action` necesita su origen).

## 6. Impacto en el repositorio

### 6.1 Se conserva

`IPasarelaDePago` como puerto; intención e intento, compensación, reembolsos, trabajos de consulta, avisos al cliente y a Carrito; el simulador y `ninguna` (PAG-33, PAG-50 a PAG-52); la validación de importe, moneda y referencia (`ResultadoDeCobro.Validar`); la lista cerrada `MotivoDeRechazo`; el esquema `pagos` (`referencia_pasarela` admite 100 caracteres; medios `yape` y `tarjeta`); y el HTTP resiliente que solo reintenta lecturas. El `intentoId` sirve de `external_reference` y de `X-Idempotency-Key`; el `reembolsoId`, de clave del reembolso (**propuesta**).

### 6.2 Cambia (rutas bajo `src/BabelHub.Ecommerce/BabelHub.Ecommerce.*`)

| Pieza | Cambio |
| :--- | :--- |
| `Application/Pagos/Interno/PuertosDePagos.cs` | `SolicitudDeCobroEnPasarela` gana datos tipados y redactados: `payment_method_id`, cuotas, emisor y, si se exigen, documento y teléfono de Yape. Ninguno se persiste |
| Contratos `CobrarEntrada` | Los mismos campos, con validación estricta |
| `InterpretarAviso` y `AvisoDeLaPasarela` | **Choque de diseño:** hoy saca sin red la referencia opaca del cuerpo; el aviso de Mercado Pago firma y trae `data.id` [F10]. Opciones: (a) consultar ese id fuera de la transacción y obtener `external_reference`; (b) guardar el id al cobrar (no cubre el cobro sin respuesta); (c) seguir solo con la consulta por minuto. **Recomendado: (c) primero, (a) después** |
| `AvisosYConsultasDeLaPasarela.cs` | La constante `Proveedor = "culqi"` pasa a la pasarela elegida |
| `Infrastructure/Plataforma/VerificadorDeFirmaHmac.cs` | Firma `{marca}.{cuerpo}`: no sirve; verificador propio con el manifiesto, `x-request-id`, `data.id` y marca en milisegundos |
| `Api/Pagos/AvisosDeLaPasarelaEnLaApi.cs` | Cabeceras `x-signature` y `x-request-id`, consulta `data.id`, actor nuevo |
| `Infrastructure/Pagos/` | Nuevos `MercadoPagoPasarelaDePago`, cliente HTTP y opciones; mapa de estados a `MotivoDeRechazo`; sustituyen a `CulqiPasarelaDePago` y `ClienteHttpDeCulqi` |
| `GuardaDeArranqueDePagos`, `LectorDeOpcionesDePagos`, `ComposicionDePagos` | Valor `mercadopago`; los prefijos `sk_test_`/`sk_live_` dejan de servir (declarar el ambiente y comprobar la cuenta con `GET /users/me`; `live_mode` solo se ve en el cuerpo de los avisos); enviar siempre el correo |
| `Api/Web/CabecerasDeSeguridad.cs` | Orígenes por configuración; si hacen falta `img-src`, `style-src` o `font-src`, ampliar solo para esta ruta |
| `Views/Pago/Index.cshtml`, `PagoController`, `PagoVista` | Contenedor del Brick, formulario de Yape, public key y total por `data-*`; JS propio en `wwwroot/js`; ampliar `CamposDelCobro`. El campo manual del token queda solo para el simulador |
| `scripts/desplegar.sh`, `generar-secretos.sh`, `ensayo-local.sh`, `infra/secretos-requeridos.txt`, `docker-compose.ventas.yml` | Variables y coherencia de entorno |
| Pruebas (`tests/integration/.../Pagos/Culqi*`, guarda, `DesplegarShTests`) | Doble de Mercado Pago y casos nuevos |
| Redactor de registros (transversal-seguridad) | Redactar Access Token, token, `x-signature`, documento y teléfono |

### 6.3 Requisitos que chocan (la spec vuelve a `Draft`, AGENTS §2)

| Requisito | Choque |
| :--- | :--- |
| **PAG-02**, AC-PAG-02 | Dice «únicamente un identificador»; el Brick entrega además medio, cuotas, emisor y pagador [F6] |
| **PAG-30**, AC-PAG-26 | Prohíbe enviar el teléfono; Yape por Orders exige `payer.phone` [F8]. El documento (`identification`) tampoco está en la lista de lo permitido |
| **PAG-09** | Fijar 1 cuota (el control del Brick está **sin confirmar**; validarlo también en el servidor) |
| **PAG-03** | Desactivar PagoEfectivo y billetera |
| **PAG-07**, PAG-15, PAG-18 | Dependen de consultar sin id (§4.3, sin confirmar) |
| **PAG-19**, AC-PAG-16 | Ahora sí hay firma verificable: la entrada puede habilitarse |
| **PAG-34**, AC-PAG-30, AC-PAG-34 | `Staging` rechaza la pasarela real y toda llave, y las pruebas solo valen en `Development` y `Test`: para probar webhooks hace falta URL pública (D8) |
| 3DS tratado como rechazo (R03, `MotivoDeRechazo`) | Válido si no se activa 3DS; activarlo exige estado, pantalla y CSP nuevos |
| **WEB-18**; regla «nunca `unsafe-inline`» (web-base) | WEB-18 habla del «script de la pasarela»; marcos o estilos pueden exigir cambiar spec y plan |
| §7 de la spec, T38, DD-95 a DD-99, DD-110 | Textos específicos de Culqi |
| **RC04**, **AD17** (`docs/`) | Nombran Culqi; son decisión de la persona. RC04 dice «sin costo fijo»: Mercado Pago cobra S/ 1,00 **fijo por transacción** [F18]; revisar frente a NN12 |

`tasks.md`: T01 a T36 y T39 a T55 siguen válidas en lo esencial (se reabren las de contratos, guarda, avisos, Api y pantalla); T37 y T38 se sustituyen.

### 6.4 Variables de entorno (solo nombres)

| Variable | Uso |
| :--- | :--- |
| `BABELHUB__Pagos__Pasarela` | Admite el valor nuevo |
| `BABELHUB__Pagos__LlavePrivada` | Reutilizar para el Access Token (**propuesta**); secreto |
| `BABELHUB__Pagos__LlavePublica` | **Nueva**: Public Key (pública, ligada al ambiente) |
| `BABELHUB__Pagos__Ambiente` | **Nueva (propuesta)**: pruebas o producción |
| `BABELHUB__Integraciones__mercadopago__Secreto` y `…SecretoAnterior` | Clave de webhooks; el código exige 32 bytes (longitud de la de Mercado Pago **sin confirmar**) |
| `BABELHUB__Web__OrigenesDeLaPasarela` | Existente: orígenes exactos del spike |
| `BABELHUB__Pagos__ClaveDeIntentos` (+ `Anterior`) | Sin cambio |

### 6.5 Privacidad, textos legales y documentos

- `docs/05-seguridad/04-privacidad-y-datos-personales.md`: sustituir la fila de Culqi; declarar correo, documento y teléfono de Yape (paso sin guardar), datos que recoja el SDK, ubicación y retención (**sin confirmar**) y transferencia internacional (Ley N.° 29733).
- Textos legales publicados (PAG-37) y `prototype/ui-v2/tienda/legal.html`, que nombra a Culqi: nombrar la pasarela y subir la versión (las cuentas deben volver a aceptar).
- Modelo de amenazas (script de tercero, webhook), `05-api-e-integraciones.md`, `07-operacion-segura.md`, AD17, RC04, necesidad del negocio, C4, despliegue, clean architecture, estrategia de pruebas, guía 08 y `specs/speccheck.json`.

### 6.6 Tareas propuestas (en orden; S ≤ medio día, M 1 a 2 días, L 3 o más)

| N.º | Tarea | Tamaño |
| :--- | :--- | :--- |
| 1 | Persona: cuenta, aplicación y credenciales de prueba (§7.3) | S |
| 2 | Spike: CSP (§5), tarjeta y Yape por Orders, campos del Brick, consulta por `external_reference`, idempotencia, reembolso parcial, firma con el simulador | M |
| 3 | Decisiones D1 a D10; AD17 y RC04 | S |
| 4 | Reabrir spec, aclarar, `security-review`, aprobar; plan y tareas | M |
| 5 | Dominio y Aplicación: contratos y mapa de motivos, pruebas primero | M |
| 6 | Infraestructura: adaptador, cliente HTTP y doble | L |
| 7 | Guarda, opciones, composición, redactor y guiones de despliegue | M |
| 8 | Webhook: verificador, entrada y contrato del aviso (aplazable) | M |
| 9 | Api y CSP | S-M |
| 10 | Web: Brick, Yape, estados, accesibilidad, temas | L |
| 11 | Integración, E2E, `ui-review`, privacidad y documentos | M |
| 12 | Persona: spike real, producción y medición de calidad; retirar Culqi | S-M |

## 7. Riesgos, decisiones y pasos

### 7.1 Riesgos

| Riesgo | Mitigación |
| :--- | :--- |
| CSP incompatible o que cambia con el SDK `v2` | Spike, prueba E2E con CSP obligatoria, alternativa Checkout Pro |
| Sin consulta por referencia: pagos pendientes irresolubles | Validarlo en el spike antes de reabrir la spec |
| Orders + Brick no combinan en Perú | Probar; alternativa Payments (marcada heredada, búsqueda) |
| Reembolso sin saldo o pasados 90 días [F17] | Queda `pendiente` y visible (PAG-20); procedimiento manual; comprobar que `ecommerce-devoluciones` no supere el plazo |
| Cuenta sin RUC limitada o retenida; obligaciones tributarias al vender | **Sin confirmar**: consultar términos vigentes y a un contador o SUNAT |
| Avisos no probables con pagos de prueba [F10] | La consulta por minuto es la vía principal |
| Antifraude rechaza por pocos datos del pagador (PAG-30) | Medir aprobación; Mercado Pago pide más datos para mejorarla [F15] |

### 7.2 Decisiones de la persona responsable

| N.º | Pregunta | Recomendación |
| :--- | :--- | :--- |
| D1 | ¿Qué integración? | Card Payment Brick + Yape propio; respaldo Checkout Pro |
| D2 | ¿Orders o Payments? | Orders, sujeto al spike |
| D3 | Si Bricks exige estilos en línea, ¿se permite `style-src 'unsafe-inline'`? | Probar nonce o hashes; aceptarlo solo en `/checkout/pago` con riesgo registrado, nunca en scripts. Si no se acepta, Checkout Pro |
| D4 | ¿Documento y teléfono pueden pasar por el servidor hacia Mercado Pago? | Sí, lo mínimo que exija, sin guardar ni registrar; cambiar PAG-02 y PAG-30 |
| D5 | ¿3DS? | No en la primera versión; revisar según aprobación |
| D6 | ¿Cuotas, PagoEfectivo, billetera? | Fuera; 1 cuota |
| D7 | ¿Liberación al instante o a 14 días? | Al instante: 0,20 puntos más, probablemente menos reembolsos sin saldo (si el saldo retenido cuenta: **sin confirmar**) |
| D8 | ¿Credenciales de prueba en `Staging`? | Sí, solo de prueba y con aviso visible; cambia PAG-34 |
| D9 | ¿Cobrar dinero real? | Demostrar con credenciales de prueba; producción solo tras confirmar cuenta y situación tributaria |
| D10 | ¿Se conserva el adaptador de Culqi? | Retirarlo cuando Mercado Pago pase las pruebas |

### 7.3 Pasos que le tocan a la persona

1. Crear la cuenta personal en `mercadopago.com.pe` a su nombre, verificar identidad y activar el segundo factor; leer los términos vigentes.
2. En *Tus integraciones*, crear la aplicación (Checkout API o Bricks).
3. Copiar la Public Key y el Access Token **de prueba** directamente a variables de entorno locales fuera del repositorio. **No pegarlos en ningún chat, captura, commit ni registro**; si se exponen, renovarlos.
4. Crear los usuarios de prueba (vendedor y comprador) [F14].
5. Configurar el webhook de prueba y guardar su clave igual que en el paso 3 [F10].
6. Más adelante: activar credenciales productivas, correr la medición de calidad [F15] y elegir el plazo de liberación.

## Fuentes

- F1 Checkout Bricks, resumen · F2 Payment Brick, introducción · F3 renderizado inicial · F4 medios de pago · F5 otros medios · F6 envío de pagos con tarjeta · F7 inicialización común
- F8 Yape por Orders · F9 pruebas de Yape · F10 webhooks · F11 Checkout API (Orders) · F12 Checkout API (Payments)
- F13 tarjetas de prueba · F14 pago de prueba · F15 requisitos de producción · F16 3DS · F17 reembolsos · F18 comisiones de Checkout · F19 Link de pago
- F20 términos · F21 tipo de cuenta · F22 Argentina, Payments · F23 Brasil, Payments · F24 índice de Perú · F25 demo · F26 referencia de medios · F28 hilo comunitario (no oficial) · F29 Argentina, tarjetas con Orders

[F1]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/overview.md
[F2]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/payment-brick/introduction.md
[F3]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/payment-brick/default-rendering.md
[F4]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/payment-brick/advanced-features/manage-payment-methods.md
[F5]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/payment-brick/payment-submission/other-payment-methods.md
[F6]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/payment-brick/payment-submission/cards.md
[F7]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/common-initialization.md
[F8]: https://www.mercadopago.com.pe/developers/es/docs/checkout-api-orders/payment-integration/websites/yape.md
[F9]: https://www.mercadopago.com.pe/developers/es/docs/checkout-api-orders/integration-test/yape.md
[F10]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/additional-content/your-integrations/notifications/webhooks.md
[F11]: https://www.mercadopago.com.pe/developers/es/docs/checkout-api-orders/overview.md
[F12]: https://www.mercadopago.com.pe/developers/es/docs/checkout-api-payments/overview.md
[F13]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/integration-test/test-cards.md
[F14]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/integration-test/test-payment-flow.md
[F15]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/integration-test/go-to-production-requirements.md
[F16]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/how-tos/integrate-3ds.md
[F17]: https://www.mercadopago.com.pe/developers/es/docs/checkout-bricks/additional-content/payment-management/cancellations-and-refunds.md
[F18]: https://www.mercadopago.com.pe/herramientas-para-vender/check-out
[F19]: https://www.mercadopago.com.pe/herramientas-para-vender/link-de-pago
[F20]: https://www.mercadopago.com.pe/ayuda/terminos-condiciones-uso_2483
[F21]: https://www.mercadopago.com.pe/signup/splitter
[F22]: https://www.mercadopago.com.ar/developers/en/docs/checkout-api-payments/overview
[F23]: https://www.mercadopago.com.br/developers/en/docs/checkout-api-payments/overview.md
[F24]: https://www.mercadopago.com.pe/developers/es/docs/llms.txt
[F25]: https://www.mercadopago.com.pe/developers/en/live-demo/payment-brick
[F26]: https://www.mercadopago.com.pe/developers/en/reference/online-payments/checkout-api/payment-methods/get
[F28]: https://station.railway.com/questions/request-to-disable-content-security-poli-d265d5e1
[F29]: https://www.mercadopago.com.ar/developers/en/docs/checkout-api-orders/payment-integration/cards

## 9. Resultados de la spike (2026-12-02, credenciales de prueba de Perú, arnés desechable fuera del repositorio)

**Qué se probó:** Card Payment Brick (`es-PE`, monto 10) montado en una página local con CSP **solo informativa** (la de `/checkout/pago` más `https://sdk.mercadopago.com` en scripts); cobro de S/ 10,00 con `POST /v1/orders` (modo automático) usando el token del Brick; Yape con `mp.yape(...).create()` y orden `payment_method.id = yape`. Resultados parciales: faltan el rechazo (`OTHE`), el Yape rechazado, la consulta por `external_reference` y los nombres de los campos de `onSubmit`.

| Supuesto (spec §8) | Resultado |
| :--- | :--- |
| S3 Card Payment Brick + Orders en Perú | **Confirmado.** Orden `201`, `status: processed`, `status_detail: accredited`, `currency: PEN`, `country_code: PER`, `external_reference` devuelta, `total_paid_amount` igual al total; el `transactions.payments[]` trae su propio `id` y estado. |
| S7 Yape por Orders | **Confirmado** para el aprobado (`111111111`, OTP `123456`): `201`, `processed/accredited`, `payment_method.id = yape`, `type = debit_card`. Rechazos de Yape: pendientes. |
| S9 Campos de tarjeta en iframe | **Confirmado en lo observable:** el formulario se sirve desde `https://secure-fields.mercadopago.com` (`frame-src`); el SDK no expone el PAN en nuestro DOM. Alcance PCI SAQ A: inspección formal pendiente. |
| S10 Credenciales de prueba vs. productivas | **Las de prueba de Perú también empiezan con `APP_USR-`**: el prefijo no sirve para distinguirlas (confirma D30: ambiente declarado + comprobación previa, no prefijo). |
| S1 CSP | **No cumple «sin estilos en línea»** (ver abajo): el Brick necesita orígenes de scripts, conexiones, marcos e imágenes adicionales y emite estilos y un script en línea. Decisión de la persona (D3). |

**Violaciones de CSP observadas (modo informativo, Chromium/Brave), por directiva:**

- `script-src-elem`: `https://http2.mlstatic.com` (el Brick carga `cardPayment.js` y fragmentos `…/op-cho-bricks/build/3.18.7/components/*.js`) y **un script `inline`** que genera el SDK (un `nonce` nuestro no se propaga a él; hay que comprobar en modo obligatorio si el Brick lo necesita para funcionar).
- `connect-src`: `https://api.mercadopago.com` (inicialización del Brick, medios de pago, cuotas, `platforms/pci/yape/…`, `v1/devices/widgets`, métricas), `https://api.mercadolibre.com` (`melidata/tracks`: telemetría), `https://http2.mlstatic.com` (configuración, textos `i18n`, íconos de emisores) y `https://secure-fields.mercadopago.com`.
- `frame-src`: `https://secure-fields.mercadopago.com`.
- `img-src`: `https://www.mercadolibre.com` y `https://www.mercadolivre.com` (rutas `…/jms/…/background/session/armor.…`: **huella del dispositivo antifraude**, con un mensaje codificado que lleva datos del navegador: fuentes, resolución, WebGL, zona horaria, agente de usuario, plugins) y `https://http2.mlstatic.com`.
- `style-src-attr` y `style-src-elem`: **estilos `inline`** del SDK y del componente (varias posiciones): el Brick no cumple `style-src 'self'` sin `unsafe-inline` (o hashes/nonce si el SDK los acepta: sin confirmar).
- No se observaron violaciones de `font-src` ni `form-action`.

**Consecuencias para la spec y el plan (propuestas):**

1. PAG-55 (CSP): los orígenes exactos son `sdk.mercadopago.com` y `http2.mlstatic.com` (scripts), `api.mercadopago.com`, `api.mercadolibre.com`, `http2.mlstatic.com` y `secure-fields.mercadopago.com` (conexiones), `secure-fields.mercadopago.com` (marcos) y `www.mercadolibre.com` y `www.mercadolivre.com` (imágenes). Solo en `/checkout/pago`, vía `BABELHUB__Web__OrigenesDeLaPasarela` con un mapa por directiva (hoy hay una lista única).
2. **Decisión de la persona (D3, S1):** estilos en línea (`style-src 'unsafe-inline'` solo en esa ruta) y, según la prueba obligatoria, el script en línea del SDK. Si no se aceptan, la alternativa es Checkout Pro (redirección). Recomendación: aceptar estilos en línea solo en `/checkout/pago`, nunca `unsafe-inline` en scripts hasta comprobar en modo obligatorio que el Brick funciona sin él.
3. **Privacidad (PAG-63, Ley N.° 29733):** el SDK envía telemetría a `api.mercadolibre.com` y recoge una huella del dispositivo (datos del navegador) hacia `mercadolibre.com`/`mercadolivre.com`: debe declararse en la política de privacidad y en el inventario de datos (investigación §6.5).
4. El token de la tarjeta lo usa el servidor en `POST /v1/orders` sin cambios de contrato respecto al diseño: `external_reference` se devuelve y se puede validar (PAG-58).

### 9.1 Segunda tanda (2026-12-02): campos, rechazos y pendiente

**Campos que entrega el Brick (`onSubmit`, S4 confirmado):** `token`, `payment_method_id`, `issuer_id`, `installments`, `transaction_amount` y `payer` con `email` e `identification`. Consecuencia: `transaction_amount` e `installments` vienen del navegador y **no se usan** (PAG-09, PAG-64): el servidor fija importe y cuota; el correo del pago sale de la cuenta, no del `payer.email`.

| Caso (titular) | HTTP | Orden | Detalle |
| :--- | :--- | :--- | :--- |
| Aprobado (`APRO`) | `201` | `status: processed`, `status_detail: accredited` | `external_reference` devuelta |
| Rechazo general (`OTHE`) | **`402`** | `status: failed`, `status_detail: failed`, `total_paid_amount: 0.00` | El cuerpo trae `errors[0].code = "failed"` y `errors[0].details = ["PAY…: rejected_by_issuer"]` y la orden en `data` |
| Importe insuficiente (`FUND`) | **`402`** | ídem | `details`: `"PAY…: insufficient_amount"` |
| Pendiente (`CONT`) | `201` | `status: processing`, `status_detail: in_process`; el pago: `processing` / `in_process` | Sin acreditar (`total_paid_amount: 0.00`) |
| Yape aprobado (`111111111`) | `201` | `processed` / `accredited`, `payment_method.id = yape`, `type = debit_card` | Repetido 4 veces, todas aprobadas |

**Consecuencias para el adaptador (plan):**

1. **Un rechazo llega como HTTP `402` con la orden en `data`**, no como `201`: el adaptador no puede tratar todo `4xx` como «sin respuesta»; un `402` con `data.status = failed` es un rechazo definitivo y su motivo sale de `errors[0].details` (después de `:`: `rejected_by_issuer`, `insufficient_amount`).
2. Motivos observados → lista cerrada propia: `insufficient_amount` → `fondos_insuficientes`; `rejected_by_issuer` y los no previstos → motivo general.
3. `processing` / `in_process` es pendiente de confirmación (PAG-07, PAG-18).
4. Nuevo origen en `connect-src`: `https://api.mercadopago.com/op-frontend-metrics/v1/error-metric` (ya cubierto por `api.mercadopago.com`).

**Pendiente de la spike:** consulta por `external_reference` (S2; el arnés tiene `/consultar`; hay una orden `processing` para probarla), idempotencia con la misma clave (S5), reembolso total y parcial (S6) y firma de avisos (S8): estas tres se validarán en las pruebas de integración contra la sandbox.

### 9.2 Consulta por `external_reference` (S2, 2026-12-02)

| Ruta | Resultado |
| :--- | :--- |
| `GET /v1/orders?external_reference=…` | **`400`**: `missing_required_params` — «Missing required search parameters: begin_date and end_date». La búsqueda de órdenes **exige una ventana de fechas**; no se probó todavía con ellas. |
| `GET /v1/payments/search?external_reference=…` | **`200`** con el pago de la orden `processing` (`results[]`, con `external_reference` y el pago creado por la orden). |

**Conclusión:** S2 se cumple por `/v1/payments/search` (confirmado). La búsqueda de órdenes probablemente sirve con `begin_date` y `end_date`; queda por comprobar en las pruebas de integración. **Decisión técnica (D31):** el adaptador consulta por `external_reference` con `/v1/payments/search` y, mientras exista la orden, el estado definitivo se confirma con `GET /v1/orders/{id}` cuando se conozca el id; la ruta de órdenes con ventana de fechas queda como alternativa a validar. La ventana de fechas en el caso de órdenes sería la del intento (creación a +30 minutos).

**Documento del titular (Perú):** el DNI tiene exactamente **8 dígitos**. Los datos de prueba oficiales usan `123456789` (9 dígitos) con `APRO`/`OTHE`: en la sandbox hay que usar el tipo y número que acepte el Brick de prueba, y la validación del servidor (PAG-64) aplica el formato real por tipo (DNI: 8 dígitos; RUC: 11; C.E.: formato a confirmar en el plan) y no el de los datos de prueba.
