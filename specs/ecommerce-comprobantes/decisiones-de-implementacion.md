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
