namespace BabelHub.Ecommerce.Application.Plataforma;

/// <summary>
/// El puerto que implementa <c>Pedidos</c> para volver a aplicar, al restaurar un respaldo, las anonimizaciones de comprobantes pedidas por sus titulares (<c>ecommerce-comprobantes</c> D06, CPB-30). Recibe el identificador opaco del
/// comprobante de la entrada del registro de supresiones. <b>Idempotente</b>: si ya estaba anonimizado, o el comprobante no está en el respaldo porque se emitió después, es éxito sin efecto
/// (<see cref="ResultadoDeAplicacionDeSupresion.YaEstabaAplicada"/>); una falla real impide abrir el servicio. La entrada de este tipo nunca llega a Identidad.
/// </summary>
public interface IAplicadorDeAnonimizacionDeComprobante
{
    Task<ResultadoDeAplicacionDeSupresion> Aplicar(string identificadorOpaco, CancellationToken cancelacion = default);
}
