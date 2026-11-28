---
id: ecommerce-comprobantes
titulo: Boletas y facturas de demostración con código QR
estado: InProgress
aprobado_por: Claude (delegado por Diego Amiquero)
aprobado_en: 2026-11-28
plan_aprobado_por: Claude (delegado por Diego Amiquero)
plan_aprobado_en: 2026-11-28
servicio: E-commerce
prefijo: CPB
origen: [RF30, RF05, RF27, RNF05, RNF08, RNF13, RNF15, RNF23, RNF25, NN03, NN15]
calidad: [AC01, AC03, AC04, AC06]
depende: [ecommerce-carrito-checkout, ecommerce-pagos, ecommerce-pedidos, ecommerce-devoluciones, ecommerce-envios, identidad-seguridad, web-base, web-informacion-del-comercio, transversal-auditoria, transversal-seguridad, transversal-plataforma]
---

# Spec — Boletas y facturas de demostración con código QR

> **Qué y por qué, nunca cómo.** Esta spec describe comportamiento observable. Son documentos **de demostración, sin valor tributario**: no se envían a la autoridad tributaria ni usan certificado u operador. Amplía el paso de datos de `ecommerce-carrito-checkout`, la intención de `ecommerce-pagos` y la creación del pedido de `ecommerce-pedidos` sin relajar sus reglas, y reemplaza la exclusión de comprobantes de `ecommerce-pagos` y la de razón social y RUC del comercio de `web-informacion-del-comercio`.

## 1. Propósito

Que cada compra tenga una boleta o factura guardada junto a su pedido, que se pueda imprimir y que cualquiera pueda comprobar con su código QR que existe y si sigue vigente (NN03, RF30).

## 2. Alcance

| Dentro | Fuera |
| :--- | :--- |
| Datos del comprobante al pagar, emisión de boleta o factura, notas de anulación, impresión, consulta y verificación por código QR, y la vida de los datos personales que piden. | Emisión electrónica real, envío a la autoridad tributaria, certificados, operadores, firmas, resoluciones y sellos oficiales. |
| Datos del emisor configurables. | Comprobantes de pedidos anteriores a esta versión, edición o reemisión de un documento, descuentos, listados y búsquedas de comprobantes y envío por correo. |

En esta spec, **comprobante** es una boleta o una factura y **documento** es un comprobante o una nota de anulación.

## 3. Requisitos (EARS)

| ID | Patrón | Requisito | Origen |
| :--- | :--- | :--- | :--- |
| CPB-01 | Evento | Cuando el cliente llega al paso de datos de una compra, el sistema deberá pedirle elegir boleta, preseleccionada, o factura; para la boleta, nombre, precargado con el de la cuenta y editable, y tipo y número de documento de identidad, DNI o carné de extranjería; y para la factura, RUC, razón social y dirección fiscal. | RF30, NN15 |
| CPB-02 | No deseado | Si faltan o no cumplen las reglas de la sección 5 los datos del comprobante elegido, entonces el sistema deberá explicarlo sin perder lo escrito, sin repetir los valores en registros ni respuestas de error y sin iniciar el pago. | RF30, RNF13, RNF23 |
| CPB-03 | Evento | Cuando se crea la intención de pago, el sistema deberá guardar en ella los datos del comprobante y congelarlos, sin enviarlos a la pasarela. | RF30, RNF23 |
| CPB-27 | Ubicuo | El sistema deberá eliminar los datos del comprobante guardados en el checkout y en la intención de pago al emitirse el comprobante, al resolverse la intención sin pedido, al cancelar o reiniciar el checkout sin un pago pendiente, a lo sumo a los 30 días y al cancelar o reemplazar la cuenta, sin ejecutar la cancelación si no puede. | RNF23, RF27 |
| CPB-28 | Evento | Cuando se piden por primera vez los datos del comprobante, el sistema deberá haber publicado una versión nueva de la política de privacidad que diga qué datos se piden, para qué, quién los ve, cuánto se conservan y qué muestra la verificación. | NN15, RNF23 |
| CPB-04 | Evento | Cuando se crea un pedido por un pago aprobado de una compra iniciada con datos de comprobante, el sistema deberá emitir en la misma operación exactamente un comprobante asociado a él, también ante avisos o reintentos repetidos. | RF30, AC01 |
| CPB-05 | Ubicuo | El sistema deberá numerar cada serie con correlativos consecutivos desde 1, sin huecos ni repetidos aunque haya emisiones simultáneas o fallidas, con series distintas para boletas, facturas y notas. | RF30, AC01 |
| CPB-06 | No deseado | Si no puede emitir el comprobante tras los reintentos de la confirmación de la compra, entonces el sistema deberá no crear el pedido e informarlo para que el pago se compense. | RF30, RF05 |
| CPB-07 | Ubicuo | El sistema deberá guardar en cada documento una copia fija de los datos de la sección 5, que no cambia aunque cambien el catálogo, la cuenta, la configuración o el pedido, salvo la anonimización de CPB-18. | RF30 |
| CPB-08 | Ubicuo | El sistema deberá mostrar el IGV en S/ 0,00, sin desglosarlo en ninguna línea ni en el envío, de modo que el subtotal sea exactamente el total. | RF30 |
| CPB-09 | Ubicuo | El sistema deberá tomar la razón social y el RUC del emisor solo de la configuración del entorno, arrancar aunque falten y mostrar en lugar de cada uno que falte «RUC no configurado — demostración» o «Razón social no configurada — demostración», sin inventar datos. | RF30, NN15 |
| CPB-25 | No deseado | Si la razón social o el RUC configurados no cumplen las reglas de la sección 5, entonces el sistema deberá negarse a arrancar e informar el nombre de la variable afectada, sin mostrar su valor. | RF30, NN15 |
| CPB-10 | Ubicuo | El sistema deberá mostrar en todo documento, en pantalla, impreso y en la verificación, que es de demostración y sin valor tributario, sin marcas, sellos ni leyendas de la autoridad tributaria. | RF30 |
| CPB-11 | Evento | Cuando quien está autorizado abre un documento desde el detalle de su pedido, el sistema deberá mostrarlo completo y listo para imprimir, sin que el navegador ejecute guiones. | RF30, RNF13 |
| CPB-12 | Ubicuo | El sistema deberá permitir ver los documentos completos de un pedido solo a su cuenta titular, a la administración central y al encargado cuando todas las líneas del pedido son impresos de recojo en su sucursal, y rechazar a cualquier otro sin revelar si existen y registrando el acceso denegado. | RNF05, AC04 |
| CPB-29 | Evento | Cuando alguien del personal abre un documento completo, el sistema deberá aplicar la auditoría, el fallo cerrado y el presupuesto por persona de la lectura del contacto de entrega de `ecommerce-pedidos`, registrando tipo y número sin datos personales. | RNF08, RNF23 |
| CPB-13 | Ubicuo | El sistema deberá incluir en cada documento un código QR, generado por el propio sistema, con la dirección web de verificación de ese documento en la tienda, formada con un código propio no adivinable, escrita además como texto. | RF30, RNF15 |
| CPB-14 | Evento | Cuando se abre la dirección de verificación sin ser la cuenta titular con sesión en la tienda, también con otra sesión o con textos o pasos pendientes y sin contarlo como acceso denegado, el sistema deberá mostrar solo tipo, serie y número, fecha de emisión, total y estado, vigente o anulado en un comprobante y emitida en una nota, sin datos personales ni líneas. | RF30, RNF23 |
| CPB-15 | Evento | Cuando la cuenta titular abre la dirección de verificación con sesión en la tienda, el sistema deberá ofrecerle además el documento completo. | RF30, RNF05 |
| CPB-16 | No deseado | Si el código de verificación no existe o está mal formado, entonces el sistema deberá responder igual en todos los casos, sin revelar cuáles existen, contando los intentos para los límites generales de solicitudes (SEG-05, SEG-18). | AC04, RNF15 |
| CPB-17 | Ubicuo | El sistema deberá no escribir el código ni la dirección de verificación en registros de la aplicación, del servidor de entrada, de auditoría o de seguridad, en avisos, métricas ni parámetros de retorno, y prohibir que las respuestas de documento y de verificación se guarden en caché, se indexen o envíen la dirección a terceros. | RNF15, RNF23 |
| CPB-18 | Evento | Cuando se ejecuta la cancelación de una cuenta, o se cumplen dos años calendario en hora de Lima desde la emisión de un comprobante, el sistema deberá anonimizar los datos del adquirente y el código de cliente en ese comprobante y en sus notas, conservando tipo, número, fecha, líneas, importes, estado y código de verificación, y no ejecutar la cancelación si no puede hacerlo. | RF27, RNF23 |
| CPB-30 | Evento | Cuando corre la depuración de CPB-18, el sistema deberá auditarla con actor «sistema» y conteo sin datos personales, reintentar lo que falle, alertar si lleva más de 24 horas sin lograrlo y volver a aplicarla tras restaurar un respaldo. | RNF08, RNF23 |
| CPB-31 | Evento | Cuando la administración central atiende una solicitud sobre datos personales de rectificación o supresión referida a un documento, el sistema deberá permitirle anonimizar los datos del adquirente de ese comprobante y sus notas, conservando número e importes, sin editarlos. | RF27, RNF23 |
| CPB-19 | Evento | Cuando se completa un reembolso de lo comprado en un pedido con comprobante, el sistema deberá emitir una nota de anulación de serie propia que cite el comprobante, con las líneas, el envío y los importes reembolsados y los datos del adquirente que conserve entonces el comprobante, una sola vez por reembolso. | RF30, RF05 |
| CPB-26 | No deseado | Si no puede emitir una nota de anulación, entonces el sistema deberá reintentarlo hasta lograrlo sin repetirla, sin deshacer ni demorar el reembolso y sin consumir un número en los intentos fallidos, mostrando a la administración las pendientes y alertando si una lleva más de 24 horas. | RF30, AC03 |
| CPB-20 | Estado | Mientras las notas de un comprobante suman su total, el sistema deberá mostrarlo como anulado, y en otro caso como vigente, sin permitir que las notas sumen más que él. | RF30 |
| CPB-21 | Ubicuo | El sistema deberá registrar en la auditoría la emisión de cada documento con su tipo y número, sin datos personales, y no completar la emisión si no puede registrarla. | RNF08 |
| CPB-22 | Ubicuo | El sistema deberá mostrar el documento de identidad, el RUC, la razón social, la dirección fiscal y el nombre del comprobante solo en el paso de datos de su dueño y en los documentos completos, y nunca en registros, direcciones web, avisos, auditoría, búsquedas ni consultas del asistente. | RNF23, RNF05 |
| CPB-23 | No deseado | Si un pedido no tiene comprobante por ser de una compra iniciada antes de esta versión, entonces el sistema deberá decirlo en su detalle y seguir operándolo con normalidad. | RNF13 |
| CPB-24 | Ubicuo | El sistema deberá permitir usar el paso de datos, los documentos y la verificación con teclado y en un teléfono de 375 píxeles según WCAG 2.2 nivel AA. | RNF25 |

## 4. Criterios de aceptación

| ID | Cubre | Escenario |
| :--- | :--- | :--- |
| AC-CPB-01 | CPB-01 | **Dado** una compra, **cuando** el cliente llega al paso de datos, **entonces** boleta está elegida y pide nombre precargado y documento; al elegir factura pide RUC, razón social y dirección fiscal y no documento de identidad, también sin guiones. |
| AC-CPB-02 | CPB-02 | **Dado** un nombre vacío, un DNI de 7 dígitos, un carné vacío, un RUC con dígito verificador incorrecto, una razón social vacía y una dirección corta, **cuando** se intenta pagar con cada uno, **entonces** se explica conservando lo escrito, ningún registro ni respuesta de error repite el valor y no hay intención de pago. |
| AC-CPB-03 | CPB-03 | **Dado** una intención creada, **cuando** el cliente cambia después sus datos de cuenta, **entonces** la intención conserva los del comprobante y ninguna solicitud a la pasarela los contiene. |
| AC-CPB-27 | CPB-27 | **Dado** compras aprobadas, rechazadas, vencidas, compensadas, reiniciadas, una abierta hace 31 días y una cuenta que se cancela, **cuando** ocurre cada caso, **entonces** ni el checkout ni la intención conservan los datos del comprobante; una compra con pago pendiente los conserva; y si no puede eliminarlos, la cancelación no se ejecuta. |
| AC-CPB-28 | CPB-28 | **Dado** la versión desplegada, **cuando** un cliente llega al paso de datos, **entonces** la política de privacidad vigente es la nueva, describe lo que CPB-28 enumera y se le pidió aceptarla. |
| AC-CPB-04 | CPB-04 | **Dado** un pago aprobado cuyo aviso llega tres veces y a la vez, **cuando** se procesa, **entonces** hay un pedido y un comprobante. |
| AC-CPB-05 | CPB-05 | **Dado** 50 pagos simultáneos de boletas y facturas, algunos que fallan al crear el pedido, **cuando** terminan, **entonces** cada serie va de 1 a N sin huecos ni repetidos. |
| AC-CPB-06 | CPB-06 | **Dado** una emisión que falla una vez y otra que falla siempre, **cuando** se aprueban sus pagos, **entonces** la primera termina con pedido y comprobante, y la segunda sin pedido ni número consumido y con el cobro compensado según PAG-20. |
| AC-CPB-07 | CPB-07 | **Dado** un comprobante emitido, **cuando** cambian el título, el precio, el nombre de la cuenta y el emisor configurado, **entonces** muestra lo de su emisión. |
| AC-CPB-08 | CPB-08 | **Dado** una compra con un impreso de 50,00, un digital de 20,00 y envío de 11,80, **cuando** se emite, **entonces** el IGV es S/ 0,00, ninguna línea ni el envío lo desglosan y el subtotal y el total son 81,80, escrito también en letras. |
| AC-CPB-09 | CPB-09 | **Dado** un entorno sin RUC ni razón social, otro con valores solo de espacios y otro con valores válidos, **cuando** arranca y se emite en cada uno, **entonces** todos arrancan, los dos primeros muestran los textos de CPB-09 sin ningún número y el tercero los configurados. |
| AC-CPB-25 | CPB-25 | **Dado** un RUC de 10 dígitos, otro con dígito verificador incorrecto y una razón social de 201 caracteres, **cuando** arranca el servicio con cada uno, **entonces** no arranca y el error nombra la variable sin su valor. |
| AC-CPB-10 | CPB-10 | **Dado** una boleta, una factura y una nota, **cuando** se ven, imprimen y verifican, **entonces** la leyenda de demostración está en todas y no hay sellos ni resoluciones oficiales. |
| AC-CPB-11 | CPB-11 | **Dado** una boleta y una nota, **cuando** su titular las abre desde el pedido sin guiones y las imprime, **entonces** ve todos los datos de la sección 5 en una hoja legible sin menús. |
| AC-CPB-12 | CPB-12 | **Dado** un pedido de recojo íntegro en Ayacucho y otro mixto, **cuando** los piden el titular, la administración, el encargado de Ayacucho, el de Cusco, uno que dejó Ayacucho, un usuario desactivado, logística, otro cliente y un visitante, **entonces** ven el primero el titular, la administración y el de Ayacucho; el mixto, solo titular y administración; y cada otro intento se rechaza sin revelar si existe y queda un acceso denegado. |
| AC-CPB-29 | CPB-29 | **Dado** la administración y un encargado, **cuando** abren documentos completos, superan el presupuesto y la auditoría cae, **entonces** cada apertura queda auditada sin datos personales, el exceso se rechaza y sin auditoría no se muestra nada. |
| AC-CPB-13 | CPB-13 | **Dado** un comprobante y su nota, **cuando** se lee el QR de cada uno con un lector distinto del que lo generó, **entonces** da la dirección escrita, de la tienda configurada aunque la solicitud traiga otro anfitrión, con códigos distintos y sin solicitudes a terceros. |
| AC-CPB-14 | CPB-14 | **Dado** un visitante, otro cliente, la administración con sesión en gestión y un titular con textos pendientes, **cuando** abren la dirección, **entonces** ven solo tipo, número, fecha, total, estado y la leyenda, y no queda ningún acceso denegado. |
| AC-CPB-15 | CPB-15 | **Dado** el titular con sesión en la tienda, **cuando** abre la dirección, **entonces** puede ver el documento completo. |
| AC-CPB-16 | CPB-16 | **Dado** códigos inexistentes y mal formados y más intentos que el límite de un visitante, **cuando** se piden, **entonces** la respuesta es la misma para todos y el exceso se limita. |
| AC-CPB-17 | CPB-17 | **Dado** verificaciones, descargas y un ingreso desde la página de verificación, **cuando** se revisan los registros de la aplicación, del servidor de entrada, de auditoría y de seguridad, los avisos, las direcciones y las cabeceras, **entonces** el código no aparece y las respuestas prohíben caché, indexación y referencia externa. |
| AC-CPB-18 | CPB-18 | **Dado** una cuenta que se cancela y un comprobante de hace dos años con una nota reciente, **cuando** se ejecutan la cancelación y la depuración, **entonces** el adquirente y el código de cliente quedan anonimizados en comprobantes y notas con número e importes intactos y la verificación sigue; y si no puede hacerse, la cancelación no se ejecuta. |
| AC-CPB-30 | CPB-30 | **Dado** una depuración que falla durante más de un día y una base restaurada de un respaldo, **cuando** corre, **entonces** queda auditada, alerta, se reintenta hasta lograrlo y lo restaurado queda anonimizado de nuevo. |
| AC-CPB-31 | CPB-31 | **Dado** una solicitud de supresión de un documento, **cuando** la administración la atiende anonimizando, **entonces** el comprobante y sus notas quedan sin datos del adquirente con número e importes intactos y queda auditado; y ningún rol puede editarlos. |
| AC-CPB-19 | CPB-19, CPB-20 | **Dado** un comprobante de 100,00 con envío, un cobro sobrante del mismo pedido y un pedido sin comprobante, **cuando** se completan reembolsos de 40,00 y 60,00, cada uno avisado dos veces, el sobrante y uno del pedido sin comprobante, **entonces** hay dos notas correlativas que citan el comprobante con sus líneas, envío e importes, está vigente tras la primera y anulado tras la segunda, y los otros no emiten nota. |
| AC-CPB-26 | CPB-26 | **Dado** un reembolso completado mientras la emisión de la nota falla más de un día, **cuando** vuelve a funcionar, **entonces** la administración la vio pendiente, hubo una alerta, hay una sola nota con el siguiente número, el reembolso siguió completado y no quedaron huecos; y si el comprobante ya estaba anonimizado, la nota nace sin datos del adquirente. |
| AC-CPB-21 | CPB-21 | **Dado** la auditoría caída, **cuando** se aprueba un pago, **entonces** no hay pedido ni comprobante; y sana, queda un registro con tipo y número sin datos personales. |
| AC-CPB-22 | CPB-22 | **Dado** documento de identidad, RUC, razón social, dirección fiscal y nombre con valores únicos, **cuando** se compra, se verifica y se revisan registros, direcciones, avisos, auditoría, búsquedas y consultas del asistente, **entonces** no aparecen fuera del paso de datos y de los documentos completos. |
| AC-CPB-23 | CPB-23 | **Dado** un pedido anterior y una compra iniciada antes de actualizar que se aprueba después, **cuando** se abren sus detalles y se operan, **entonces** dicen que no tienen comprobante y funcionan. |
| AC-CPB-24 | CPB-24 | **Dado** el paso de datos, un documento y la verificación con teclado y a 375 píxeles en ambos temas, **cuando** se revisan, **entonces** no hay incumplimientos críticos ni serios ni desplazamiento horizontal de la página. |

## 5. Reglas e invariantes

- **Datos:** nombre de 1 a 200 caracteres sin caracteres de control; DNI de 8 dígitos; carné de extranjería de 9 a 12 letras o dígitos; RUC de 11 dígitos que empieza con 10, 15, 16, 17 o 20 y tiene dígito verificador válido; razón social de 1 a 200 caracteres; dirección fiscal de 10 a 200. En la configuración, un valor vacío o solo con espacios cuenta como ausente.
- **Series:** boletas `B001`, facturas `F001`, notas de boleta `BC01` y de factura `FC01`.
- **Contenido de un comprobante:** emisor (razón social, RUC y contacto del comercio), tipo y serie-número, adquirente (boleta: nombre, documento de identidad y dirección de entrega solo a domicilio; factura: razón social, RUC y dirección fiscal), fecha y hora de emisión en Lima, código de cliente opaco sin nombre, correo ni documento, una fila por línea (número, ISBN, descripción, cantidad, precio unitario, descuento 0,00 e importe) y una por el envío de cada sucursal, importe en letras en soles, subtotal, IGV y total, código QR y dirección de verificación.
- **Contenido de una nota:** lo mismo, con su serie, la referencia al comprobante y solo lo reembolsado.
- **IGV:** S/ 0,00 en todo documento (DD-190); no se calcula ni se desglosa en ningún concepto.
- El total del comprobante es el cobrado (PAG-09).
- El código de verificación se genera al azar con al menos 128 bits, sin derivarse de identificadores ni correlativos; la base de la dirección sale de la configuración y nunca de la solicitud.
- La dirección de entrega del pedido sigue las reglas de `ecommerce-pedidos` y `ecommerce-envios`; CPB-22 rige las copias del comprobante.
- Un documento no se edita ni se borra; solo se anonimiza (CPB-18, CPB-31). El acceso a estos datos se ejerce viendo los documentos de los propios pedidos y por las solicitudes sobre datos de `identidad-seguridad`.
- Lo escrito en el paso de datos al vencer la sesión se conserva según WEB-25, ligado a su dueño, y queda en el inventario de datos personales.
- **Residuales:** el servicio de borde ve la dirección de verificación y queda en el historial del navegador de quien la abre; tras restaurar un respaldo anterior, los correlativos posteriores a él pueden reutilizarse.

## 6. Casos límite y errores

- Una compra que se cierra sin aprobarse el pago no emite nada.
- Un pago compensado sin pedido (PAG-20) no emite comprobante ni nota. La devolución de un cobro que no pagó el pedido, como un cobro sobrante, no es un reembolso de lo comprado y tampoco emite nota.
- Un reembolso de un pedido sin comprobante no emite nota.
- Sin pasarela de pago activa no hay compras ni comprobantes.

## 7. Preguntas abiertas

- [x] ¿Qué se emite y con qué validez? Resuelto el 2026-11-28 por la persona responsable (DD-182 a DD-185): boletas y facturas de demostración, sin valor tributario, guardadas con el pedido, imprimibles y con código QR; documento obligatorio; factura con serie propia.
- [x] ¿Qué pide la factura y qué lleva el QR? Resuelto el 2026-11-28 (DD-188): RUC, razón social y dirección fiscal; el QR lleva la dirección del comprobante.
- [x] ¿Cómo se trata el IGV? Resuelto el 2026-11-28 (DD-190): sin desglose en nada, S/ 0,00 también en el envío.
- [x] ¿Cómo se refleja un reembolso? Resuelto el 2026-11-28 (DD-191): una nota de anulación de serie propia por cada reembolso completado; «anulado» solo si se reembolsa todo.
- [x] ¿Cuándo se emite, qué lleva la boleta y qué pasa sin datos del emisor? Resuelto el 2026-11-28 (DD-192): al aprobarse el pago; nombre y documento, y dirección solo a domicilio; RUC y razón social por el entorno y, si faltan, se dice que no están configurados sin impedir arrancar.
- [x] ¿Cuánto se conservan los datos del adquirente? Resuelto el 2026-11-28 (DD-193): se anonimizan al cancelar la cuenta o a los dos años, conservando número e importes.
- [x] ¿Qué ve el encargado? Resuelto el 2026-11-28 (DD-194): el documento completo solo si todo el pedido se recoge en su sucursal.
- [x] ¿Cómo se corrige un documento? Resuelto el 2026-11-28 por la persona responsable (DD-197): no se edita; ante una solicitud de rectificación o supresión la administración puede anonimizar los datos del adquirente, conservando número e importes, y responde por el flujo de solicitudes.
- [x] ¿La factura pide documento de identidad? Resuelto el 2026-11-28 (DD-188, confirmado como decisión de la persona): no; solo RUC, razón social y dirección fiscal.
