---
id: ecommerce-comprobantes
titulo: Boletas y facturas de demostración con código QR
estado: Draft
servicio: E-commerce
prefijo: CPB
origen: [RF30, RF05, RNF05, RNF08, RNF13, RNF15, RNF23, NN03, NN15]
calidad: [AC01, AC04, AC06]
depende: [ecommerce-carrito-checkout, ecommerce-pagos, ecommerce-pedidos, identidad-seguridad, web-base, web-informacion-del-comercio, transversal-auditoria, transversal-seguridad]
---

# Spec — Boletas y facturas de demostración con código QR

> **Qué y por qué, nunca cómo.** Esta spec describe comportamiento observable. Son documentos **de demostración, sin valor tributario**: no se envían a la autoridad tributaria ni usan certificado u operador. Complementa a `ecommerce-carrito-checkout`, `ecommerce-pagos` y `ecommerce-pedidos` sin cambiar sus reglas, y reemplaza la exclusión de comprobantes y de datos tributarios del comercio que mencionan `ecommerce-pagos` y `web-informacion-del-comercio`.

## 1. Propósito

Que cada compra tenga una boleta o factura guardada junto a su pedido, que se pueda imprimir y que cualquiera pueda comprobar con su código QR que existe y si sigue vigente (NN03, RF30).

## 2. Alcance

| Dentro | Fuera |
| :--- | :--- |
| Datos del comprobante al pagar, emisión de boleta o factura, notas de anulación, impresión, consulta y verificación por código QR. | Emisión electrónica real, envío a la autoridad tributaria, certificados, operadores, firmas, resoluciones y sellos oficiales. |
| Datos del emisor configurables. | Comprobantes de pedidos anteriores a esta versión, edición o reemisión de un comprobante, descuentos, listados y búsquedas de comprobantes y envío por correo. |

## 3. Requisitos (EARS)

| ID | Patrón | Requisito | Origen |
| :--- | :--- | :--- | :--- |
| CPB-01 | Evento | Cuando el cliente llega al paso de datos de una compra, el sistema deberá pedirle elegir boleta, preseleccionada, o factura; para la boleta, nombre, precargado con el de la cuenta y editable, y tipo y número de documento (DNI o carné de extranjería), y para la factura, RUC, razón social y dirección fiscal. | RF30, NN15 |
| CPB-02 | No deseado | Si faltan o no cumplen las reglas de la sección 5 los datos del comprobante elegido, entonces el sistema deberá explicarlo sin perder lo escrito y no iniciar el pago. | RF30, RNF13 |
| CPB-03 | Evento | Cuando se crea la intención de pago, el sistema deberá guardar en ella los datos del comprobante y congelarlos, sin pedirlos ni enviarlos a la pasarela. | RF30, RNF23 |
| CPB-04 | Evento | Cuando se crea un pedido por un pago aprobado, el sistema deberá emitir en la misma operación exactamente un comprobante asociado a él, también ante avisos o reintentos repetidos. | RF30, AC01 |
| CPB-05 | Ubicuo | El sistema deberá numerar cada serie con correlativos consecutivos desde 1, sin huecos ni repetidos aunque haya emisiones simultáneas o fallidas, con series distintas para boletas, facturas y notas. | RF30, AC01 |
| CPB-06 | No deseado | Si no puede emitir el comprobante, entonces el sistema deberá no crear el pedido e informarlo para que el pago se compense. | RF30, RF05 |
| CPB-07 | Ubicuo | El sistema deberá guardar en el comprobante una copia fija de los datos de la sección 5, que no cambia aunque cambien el catálogo, la cuenta, la configuración o el pedido, salvo la anonimización de CPB-18. | RF30 |
| CPB-08 | Ubicuo | El sistema deberá mostrar el IGV en S/ 0,00, sin desglosarlo en ninguna línea ni en el envío, de modo que el subtotal sea exactamente el total cobrado. | RF30 |
| CPB-09 | Ubicuo | El sistema deberá tomar la razón social y el RUC del emisor solo de la configuración del entorno, arrancar aunque falten y mostrar en lugar de cada uno que falte «RUC no configurado — demostración» o «Razón social no configurada — demostración», sin inventar datos. | RF30, NN15 |
| CPB-25 | No deseado | Si la razón social o el RUC configurados no cumplen las reglas de la sección 5, entonces el sistema deberá negarse a arrancar e informar el nombre de la variable afectada, sin mostrar su valor. | RF30, NN15 |
| CPB-10 | Ubicuo | El sistema deberá mostrar en todo comprobante y nota, en pantalla, impreso y en la verificación, que es un documento de demostración sin valor tributario, sin marcas, sellos ni leyendas de la autoridad tributaria. | RF30 |
| CPB-11 | Evento | Cuando quien está autorizado abre un comprobante, el sistema deberá mostrarlo completo y listo para imprimir, sin que el navegador ejecute guiones. | RF30, RNF13 |
| CPB-12 | Ubicuo | El sistema deberá permitir ver el documento completo solo a la cuenta titular del pedido, a la administración central y al encargado cuando todas las líneas del pedido son impresos de su sucursal en recojo, y rechazar y registrar como acceso denegado cualquier otro intento por el pedido. | RNF05, AC04 |
| CPB-13 | Ubicuo | El sistema deberá incluir en cada comprobante un código QR, generado por el propio sistema, con la dirección web de verificación de ese comprobante, formada con un código aleatorio no adivinable y distinto para cada uno, escrita además como texto. | RF30, RNF15 |
| CPB-14 | Evento | Cuando se abre la dirección de verificación sin una sesión autorizada, también con una sesión que no puede ver el documento y sin contarlo como acceso denegado, el sistema deberá mostrar solo tipo, serie y número, fecha de emisión, total y estado, vigente o anulado, sin datos personales ni líneas. | RF30, RNF23 |
| CPB-15 | Evento | Cuando se abre la dirección de verificación con una sesión autorizada según CPB-12, el sistema deberá ofrecer además el documento completo. | RF30, RNF05 |
| CPB-16 | No deseado | Si el código de verificación no existe o está mal formado, entonces el sistema deberá responder igual en todos los casos, sin revelar cuáles existen, contando los intentos para los límites generales de solicitudes (SEG-05, SEG-18). | AC04, RNF15 |
| CPB-17 | Ubicuo | El sistema deberá no escribir el código de verificación en registros, auditoría, avisos ni métricas, y prohibir que las respuestas de comprobante y de verificación se guarden en caché, se indexen o envíen la dirección a terceros. | RNF15, RNF23 |
| CPB-18 | Evento | Cuando se ejecuta la cancelación de una cuenta, o se cumplen dos años desde la emisión, el sistema deberá anonimizar los datos del adquirente y el código de cliente en sus comprobantes y notas, conservando tipo, número, fecha, líneas, importes y estado, y no ejecutar la cancelación si no puede hacerlo. | RF27, RNF23 |
| CPB-19 | Evento | Cuando se completa un reembolso de lo comprado en un pedido con comprobante, el sistema deberá emitir una nota de anulación de serie propia que cite el comprobante, con las líneas, el envío y los importes reembolsados, una sola vez por reembolso. | RF30, RF05 |
| CPB-26 | No deseado | Si no puede emitir una nota de anulación, entonces el sistema deberá reintentarlo hasta lograrlo sin repetirla, sin deshacer ni demorar el reembolso y sin consumir un número en los intentos fallidos. | RF30, AC03 |
| CPB-20 | Estado | Mientras las notas de un comprobante suman su total, el sistema deberá mostrarlo como anulado, y en otro caso como vigente. | RF30 |
| CPB-21 | Ubicuo | El sistema deberá registrar en la auditoría la emisión de cada comprobante y nota con su tipo y número, sin datos personales, y no completar la emisión si no puede registrarla. | RNF08 |
| CPB-22 | Ubicuo | El sistema deberá mostrar el documento, el RUC, la razón social y las direcciones del adquirente solo en el paso de datos de su dueño y en el documento completo, y nunca en registros, direcciones, avisos, auditoría, búsquedas ni consultas del asistente. | RNF23, RNF05 |
| CPB-23 | No deseado | Si un pedido no tiene comprobante por ser anterior a esta versión o por una compra iniciada sin esos datos, entonces el sistema deberá decirlo en su detalle y seguir operándolo con normalidad. | RNF13 |
| CPB-24 | Ubicuo | El sistema deberá permitir usar el paso de datos, el comprobante y la verificación con teclado y en un teléfono de 375 píxeles según WCAG 2.2 nivel AA. | RNF25 |

## 4. Criterios de aceptación

| ID | Cubre | Escenario |
| :--- | :--- | :--- |
| AC-CPB-01 | CPB-01 | **Dado** una compra, **cuando** el cliente llega al paso de datos, **entonces** boleta está elegida y pide documento; al elegir factura pide RUC, razón social y dirección fiscal y no documento, también sin guiones. |
| AC-CPB-02 | CPB-02 | **Dado** un DNI de 7 dígitos, un carné vacío, un RUC con dígito verificador incorrecto, una razón social vacía y una dirección corta, **cuando** se intenta pagar con cada uno, **entonces** se explica conservando lo escrito y no hay intención de pago. |
| AC-CPB-03 | CPB-03 | **Dado** una intención creada, **cuando** el cliente cambia después sus datos de cuenta, **entonces** la intención conserva los del comprobante y ninguna solicitud a la pasarela los contiene. |
| AC-CPB-04 | CPB-04 | **Dado** un pago aprobado cuyo aviso llega tres veces y a la vez, **cuando** se procesa, **entonces** hay un pedido y un comprobante. |
| AC-CPB-05 | CPB-05 | **Dado** 50 pagos simultáneos de boletas y facturas, algunos que fallan al crear el pedido, **cuando** terminan, **entonces** cada serie va de 1 a N sin huecos ni repetidos. |
| AC-CPB-06 | CPB-06 | **Dado** la emisión que falla, **cuando** se aprueba un pago, **entonces** no hay pedido ni número consumido y el cobro se compensa según PAG-20. |
| AC-CPB-07 | CPB-07 | **Dado** un comprobante emitido, **cuando** cambian el título, el precio, el nombre de la cuenta y el emisor configurado, **entonces** el comprobante muestra lo de su emisión. |
| AC-CPB-08 | CPB-08 | **Dado** una compra con un impreso de 50,00, un digital de 20,00 y envío de 11,80, **cuando** se emite, **entonces** el IGV es S/ 0,00, ninguna línea ni el envío lo desglosan y el subtotal y el total son 81,80, escrito también en letras. |
| AC-CPB-09 | CPB-09 | **Dado** un entorno sin RUC ni razón social y otro con ellos, **cuando** arranca y se emite en cada uno, **entonces** ambos arrancan, el primero muestra los textos de CPB-09 sin ningún número y el segundo los configurados. |
| AC-CPB-25 | CPB-25 | **Dado** un RUC de 10 dígitos, otro con dígito verificador incorrecto y una razón social de 201 caracteres configurados, **cuando** arranca el servicio con cada uno, **entonces** no arranca y el error nombra la variable sin su valor. |
| AC-CPB-10 | CPB-10 | **Dado** una boleta, una factura y una nota, **cuando** se ven, imprimen y verifican, **entonces** la leyenda de demostración está en todas y no hay sellos ni resoluciones oficiales. |
| AC-CPB-11 | CPB-11 | **Dado** un comprobante, **cuando** su titular lo abre sin guiones y lo imprime, **entonces** ve todos los datos de la sección 5 en una hoja legible sin menús. |
| AC-CPB-12 | CPB-12 | **Dado** un pedido de recojo íntegro en Ayacucho y otro mixto, **cuando** lo piden el titular, la administración, el encargado de Ayacucho, el de Cusco, logística y otro cliente, **entonces** ven el primero el titular, la administración y Ayacucho; el mixto, solo titular y administración; y cada otro intento queda como acceso denegado. |
| AC-CPB-13 | CPB-13 | **Dado** dos comprobantes, **cuando** se lee el QR de cada uno con un lector distinto del que lo generó, **entonces** da la dirección escrita, con códigos distintos de al menos 128 bits aleatorios y sin solicitudes a terceros. |
| AC-CPB-14 | CPB-14 | **Dado** un visitante y otro cliente con la dirección de un comprobante, **cuando** la abren, **entonces** ven solo tipo, número, fecha, total, estado y la leyenda, y no queda ningún acceso denegado. |
| AC-CPB-15 | CPB-15 | **Dado** el titular y la administración con sesión, **cuando** abren la dirección, **entonces** pueden ver el documento completo. |
| AC-CPB-16 | CPB-16 | **Dado** códigos inexistentes y mal formados y muchos intentos desde un origen, **cuando** se piden, **entonces** la respuesta es la misma para todos y el exceso se limita. |
| AC-CPB-17 | CPB-17 | **Dado** verificaciones y descargas, **cuando** se revisan registros, auditoría, avisos y cabeceras, **entonces** el código no aparece y las respuestas prohíben caché, indexación y referencia externa. |
| AC-CPB-18 | CPB-18 | **Dado** una cuenta que se cancela y un comprobante de hace dos años, **cuando** se ejecutan la cancelación y la depuración, **entonces** el adquirente y el código de cliente quedan anonimizados con número e importes intactos; y si no puede hacerse, la cancelación no se ejecuta. |
| AC-CPB-19 | CPB-19, CPB-20 | **Dado** un comprobante de 100,00, **cuando** se completan reembolsos de 40,00 y 60,00, cada uno avisado dos veces, **entonces** hay dos notas correlativas que lo citan y está vigente tras la primera y anulado tras la segunda. |
| AC-CPB-26 | CPB-26 | **Dado** un reembolso completado mientras la emisión de la nota falla dos veces, **cuando** vuelve a funcionar, **entonces** hay una sola nota con el siguiente número, el reembolso siguió completado y no quedaron huecos. |
| AC-CPB-21 | CPB-21 | **Dado** la auditoría caída, **cuando** se aprueba un pago, **entonces** no hay pedido ni comprobante; y sana, queda un registro con tipo y número sin datos personales. |
| AC-CPB-22 | CPB-22 | **Dado** documentos y direcciones con valores únicos, **cuando** se compra, se verifica y se revisan registros, direcciones, avisos, auditoría y búsquedas, **entonces** no aparecen fuera del paso de datos y del documento completo. |
| AC-CPB-23 | CPB-23 | **Dado** un pedido anterior y una intención sin datos de comprobante aprobada tras actualizar, **cuando** se abren sus detalles y se operan, **entonces** dicen que no tienen comprobante y funcionan. |
| AC-CPB-24 | CPB-24 | **Dado** las tres pantallas con teclado y a 375 píxeles en ambos temas, **cuando** se revisan, **entonces** no hay incumplimientos críticos ni serios ni desplazamiento horizontal de la página. |

## 5. Reglas e invariantes

- **Documentos:** DNI de 8 dígitos; carné de extranjería de 9 a 12 letras o dígitos; RUC de 11 dígitos que empieza con 10, 15, 16, 17 o 20 y tiene dígito verificador válido; razón social de 1 a 200 caracteres; dirección fiscal de 10 a 200.
- **Series:** boletas `B001`, facturas `F001`, notas de boleta `BC01` y de factura `FC01`.
- **Contenido:** emisor (razón social, RUC y contacto del comercio), tipo y serie-número, adquirente (boleta: nombre, documento y dirección de entrega solo a domicilio; factura: razón social, RUC y dirección fiscal), fecha y hora de emisión en Lima, código de cliente opaco, sin nombre, correo ni documento, una fila por línea (número, ISBN, descripción, cantidad, precio unitario, descuento 0,00 e importe) y una por el envío de cada sucursal, importe en letras en soles, subtotal, IGV y total, código QR y dirección de verificación.
- **IGV:** S/ 0,00 en todo el documento (DD-190); no se calcula ni se desglosa en ningún concepto.
- El total del comprobante es el cobrado (PAG-09).
- Un comprobante no se edita ni se borra.
- Lo escrito en el paso de datos al vencer la sesión se conserva según WEB-25, ligado a su dueño, y queda en el inventario de datos personales.

## 6. Casos límite y errores

- Una compra que se anula antes de aprobarse el pago no emite nada.
- Un pago compensado sin pedido (PAG-20) no emite comprobante ni nota. La devolución de un cobro que no pagó el pedido, como un cobro sobrante, no es un reembolso de lo comprado y tampoco emite nota.
- Un reembolso de un pedido sin comprobante no emite nota.
- Sin pasarela de pago activa no hay compras ni comprobantes.

## 7. Preguntas abiertas

- [x] ¿Qué se emite y con qué validez? Resuelto el 2026-11-28 por la persona responsable (DD-182 a DD-185): boletas y facturas de demostración, sin valor tributario, guardadas con el pedido, imprimibles y con código QR; documento obligatorio; factura con serie propia.
- [x] ¿Qué pide la factura y qué lleva el QR? Resuelto el 2026-11-28 (DD-188): RUC, razón social y dirección fiscal, sin DNI; el QR lleva la dirección del comprobante.
- [x] ¿Cómo se trata el IGV? Resuelto el 2026-11-28 por la persona responsable (DD-190): sin desglose en nada, S/ 0,00 también en el envío.
- [x] ¿Cómo se refleja un reembolso? Resuelto el 2026-11-28 (DD-191): una nota de anulación de serie propia por cada reembolso completado; «anulado» solo si se reembolsa todo.
- [x] ¿Cuándo se emite, qué lleva la boleta y qué pasa sin datos del emisor? Resuelto el 2026-11-28 (DD-192): al aprobarse el pago; nombre y documento, y dirección solo a domicilio; RUC y razón social por el entorno y, si faltan, se dice que no están configurados sin impedir arrancar.
- [x] ¿Cuánto se conservan los datos del adquirente? Resuelto el 2026-11-28 (DD-193): se anonimizan al cancelar la cuenta o a los dos años, conservando número e importes.
- [x] ¿Qué ve el encargado? Resuelto el 2026-11-28 (DD-194): el documento completo solo si todo el pedido se recoge en su sucursal.
