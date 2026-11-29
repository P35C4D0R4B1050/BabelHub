using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>Emite el comprobante de un pedido recién creado, en la transacción que lo crea (CPB-04). Toda falla <b>lanza</b>: la compra queda aprobada, se reintenta y, agotado el plazo, se compensa (CPB-06).</summary>
public interface IEmisionDeComprobantes
{
    Task Emitir(Pedido pedido, DatosDeComprobante datos, CancellationToken cancelacion = default);
}

/// <summary>La implementación (<c>ecommerce-comprobantes</c> T05): datos, número de la serie, código propio, emisor vigente, guardado y auditoría con tipo y número, sin datos personales (CPB-21). Ninguna excepción propia repite lo escrito.</summary>
public sealed class EmisionDeComprobantes(
    IRepositorioDeDocumentos documentos, IGeneradorDeCodigosDeVerificacion codigos, IEmisorDeLosComprobantes emisor, IAuditoria auditoria, Plataforma.IReloj reloj) : IEmisionDeComprobantes
{
    public async Task Emitir(Pedido pedido, DatosDeComprobante datos, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(datos);
        var adquirente = ReglasDelComprobanteDePedidos.Leer(datos).Datos
            ?? throw new InvalidOperationException("Los datos del comprobante de la compra no cumplen sus reglas.");

        // El número se pide al final de lo que puede fallar sin la base: el contador queda bloqueado hasta confirmar.
        var emitidoPor = emisor.Actual;
        var codigo = codigos.Siguiente();
        var numero = await documentos.SiguienteNumero(SerieDeDocumento.DeComprobante(adquirente.Tipo), cancelacion).ConfigureAwait(false);
        var comprobante = Comprobante.Emitir(Guid.NewGuid(), pedido, adquirente, emitidoPor, numero, codigo, reloj.Ahora);
        await documentos.Agregar(comprobante, cancelacion).ConfigureAwait(false);
        await auditoria.Registrar(AuditoriaDeDocumentos.Emision(comprobante), cancelacion).ConfigureAwait(false);
    }
}

/// <summary>Los registros de auditoría de los documentos: el pedido como objeto y, en el detalle, tipo y número; nunca datos del adquirente ni el código de verificación.</summary>
internal static class AuditoriaDeDocumentos
{
    public static string Tipo(NumeroDelDocumento numero) => (numero.Serie.EsNota, numero.Serie.Tipo) switch
    {
        (false, TipoDeComprobante.Boleta) => "boleta",
        (false, _) => "factura",
        (true, TipoDeComprobante.Boleta) => "nota-de-boleta",
        _ => "nota-de-factura",
    };

    public static SolicitudDeRegistro Emision(DocumentoEmitido documento) => DelDocumento(AccionesAuditables.DocumentoDeCompraEmitido, documento);

    public static SolicitudDeRegistro Consulta(DocumentoEmitido documento, string rol) => DelDocumento(AccionesAuditables.DocumentoDeCompraConsultado, documento, rol);

    private static SolicitudDeRegistro DelDocumento(AccionAuditable accion, DocumentoEmitido documento, string? rol = null)
    {
        var detalle = new Dictionary<string, string?> { ["tipo"] = Tipo(documento.Numero), ["numero"] = documento.Numero.ToString() };
        if (rol is not null)
        {
            detalle["rol"] = rol;
        }

        return new SolicitudDeRegistro(accion) { ObjetoTipo = "pedido", ObjetoId = documento.PedidoId.ToString("D"), Detalle = detalle };
    }
}
