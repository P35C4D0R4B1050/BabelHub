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
| T11 | `Carrito` y `Pagos` tienen cada uno su valor de dominio para los datos del comprobante; el Dominio solo exige que estén completos y dentro de sus topes, porque las reglas son del puerto que implementa `Pedidos`. Entran en la huella de lo congelado solo cuando existen. | El Dominio no referencia la Aplicación; D04; una compra anterior conserva su huella. |
| T11 | En el checkout, un intento rechazado o vencido que deja volver a pagar conserva los datos; se eliminan al aprobarse el pago (la intención ya tiene su copia), en toda salida a un estado terminal, al cancelar o reemplazar la cuenta y a los 30 días de la última modificación, en cualquier estado. La intención los elimina además al reabrirse. | CPB-27 y plan §6. |
| T12 | El paso de datos es una operación propia, `ICheckoutDelCliente.RegistrarComprobante`; sus errores van por campo (`nombre`, `tipoDeDocumento`, `numeroDeDocumento`, `ruc`, `razonSocial`, `direccionFiscal`) con «obligatorio» o «formato inválido». Sin el puerto o sin su respuesta, servicio no disponible. Pasar al pago aún no exige los datos (D09, T21). | CPB-01, CPB-02; el paso se usa también en recojo y en una compra digital, que no pasan por la entrega. |
| T12 | `IReembolsosCompletados` es solo del sistema; su implementación se registra con la consulta (T14), y hasta entonces rige el doble. | Es de un trabajo; defensa en profundidad. |
| T13 | Las purgas de 30 días vigentes (checkouts vivos y contacto de las intenciones) eliminan también los datos del comprobante, cada uno con su regla; solo la liberación del contacto se audita. La consulta de intenciones pasa a llamarse `ListarIntencionesConDatosVencidos`. Al cancelar o reemplazar la cuenta rigen el borrado del checkout y la desvinculación vigentes. | CPB-27; las acciones de auditoría nuevas son de `Auditoria` (carril E1) y CPB-21 solo cubre la emisión. |
| T14 | Columnas `comprobante_*` en `carrito.checkouts` y `pagos.intenciones`, con la base exigiendo que estén completas según el tipo y solo mientras la compra no terminó. La marca `compra_anterior` se crea con su valor verdadero para lo existente y pasa a falsa por omisión en el mismo paso; la aplicación no puede cambiarla. | CPB-23, CPB-27 y plan §3. |
