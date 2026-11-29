---
spec: ecommerce-comprobantes
---

# Decisiones de implementación — Comprobantes

Decisiones menores tomadas al implementar que el plan no fija. No cambian el comportamiento de la spec.

| Tarea | Decisión | Motivo |
| :--- | :--- | :--- |
| T02 | `DatosDeComprobante` es de `Carrito` (raíz de su Aplicación) y la confirmación de la compra (`CompraAprobada.Comprobante`) lo reutiliza; no hay copia propia de `Pagos`. Su texto y su serialización salen redactados: quien lo guarde lee sus propiedades. | Una sola definición y sin ciclos (`Pagos` ya depende de `Carrito`); CPB-22. |
| T02 | `IReglasDelComprobante.Validar` es síncrono y devuelve un `Resultado`: los campos que no cumplen, o un fallo si no se pudo validar. | El puerto no tiene estado y su doble debe poder fallar cerrado. |
| T02 | La anonimización a pedido identifica el comprobante por su número visible (`B001-1`) además de la solicitud. | La solicitud no lleva el documento; el número es único y es lo que la persona cita. |
| T02 | La lista de documentos de un pedido (sin datos del adquirente) y la apertura del documento completo son operaciones distintas: la auditoría y el presupuesto de CPB-29 son de la apertura. | CPB-29 habla de abrir un documento completo. |
| T02 | `IReembolsosCompletados` pagina por identificador con páginas de hasta 100; el envío reembolsado es 0 si no lo hubo. | Plan §4 y §5. |
| T02 | Los dobles se componen con `AgregarContratosPendientesDeLosComprobantes` solo fuera de producción y no abortan el arranque en producción mientras nadie dependa de ellos; las tareas que consuman un contrato registran su implementación real. | Así producción sigue arrancando entre T02 y las implementaciones, y quien dependa de uno sin implementación no se construye. |
| T03 | La fila del envío de un comprobante dice «Envío — sucursal {código}»; en una nota es una sola fila «Envío» con el número de la primera fila de envío del comprobante. Cada fila conserva el número que tiene en el comprobante. | CPB-19; plan §5. |
| T03 | El código de verificación son 128 bits aleatorios en hexadecimal (32 caracteres en minúsculas). | CPB-13. |
| T05 | Una compra sin datos de comprobante no emite, esté o no marcada como anterior; rechazar la que no es anterior queda para T21. Una compra con datos y sin emisor compuesto lanza. La emisión se compone cuando exista su repositorio (T09). | D09: la exigencia se activa al final; falla cerrado. |
| T05 | Auditoría: `DocumentoDeCompraEmitido`, `DocumentoDeCompraConsultado`, `ComprobanteAnonimizado` (a pedido) y `DocumentosDeCompraDepurados` (cancelación y plazo), con el pedido como objeto salvo la depuración; en el detalle, tipo y número. Se publican también en el Inventario y en `Shared`, solo añadiendo. | CPB-21, CPB-29, CPB-30, CPB-31; el catálogo es común a los dos servicios. |
| T06 | El trabajo anota la nota pendiente antes de emitirla, en una operación aparte, y la quita en la transacción que la emite; un rechazo del Dominio la deja pendiente sin consumir número. La consulta devuelve hasta 200, de la más antigua a la más reciente. | CPB-26; plan §5. |
| T06 | Motivos de alerta nuevos: `nota-de-anulacion-pendiente`, `depuracion-de-comprobantes-sin-exito` y `anonimizacion-de-comprobante-sin-cierre`, en los dos servicios, en `Shared` y con su texto en el presentador de auditoría de la Api (solo esas líneas). | Plan §2; una prueba exige un texto por motivo. |
| T07 | Quien no puede ver los documentos —también sin sesión— recibe «no encontrado» con su evento. Las lecturas consumen además el límite general de consultas de Pedidos; abrir un documento completo siendo del personal consume el presupuesto compartido del contacto y, excedido, responde «límite». | CPB-12, CPB-29; contrato T02. |
| T07 | La verificación ofrece el documento del titular solo si es un cliente con sesión, dueño del pedido y con sus textos al día; ante cualquier duda muestra solo los datos públicos. Un pedido sin documentos se informa como compra anterior. | CPB-14, CPB-15, CPB-23. |
| T08 | La marca «a pedido» y el cierre se guardan en el comprobante; sus notas solo se anonimizan. El cierre se intenta al terminar y, si falla, un trabajo lo reintenta; reaplicar al restaurar deja además la marca de cierre. | CPB-31, CPB-30; D06. |
| T08 | El paso de restauración de Pedidos va en el orden 220, tras Identidad. La depuración procesa hasta 500 pedidos por corrida y el paso repite hasta terminar. El informe de reaplicación cuenta aparte los comprobantes sin cierre. | CPB-30; plan §6. |
| T08 | Hasta que exista el repositorio (T09), el aplicador de cancelación lo recibe como dependencia opcional; T10 debe hacerla obligatoria y probar que la cancelación anonimiza. | Cada commit arranca; sin repositorio no hay documentos. |
| T10 (parte) | Quedó hecho solo el adaptador del registro de supresiones para la entrada nueva. Los trabajos de fondo, la composición de los casos de uso y la restauración probada necesitan el repositorio de T09. | T09 espera a T12 y T14 del carril E2. |
