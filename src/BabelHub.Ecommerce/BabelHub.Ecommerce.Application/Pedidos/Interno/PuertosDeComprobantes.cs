using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>Los documentos guardados de Pedidos (<c>ecommerce-comprobantes</c> plan §3). Participa en la transacción en curso.</summary>
public interface IRepositorioDeDocumentos
{
    /// <summary>
    /// El siguiente número de la serie. Bloquea su contador hasta el fin de la transacción, de modo que las emisiones se serializan y una transacción revertida no consume número (CPB-05, D02).
    /// </summary>
    Task<NumeroDelDocumento> SiguienteNumero(SerieDeDocumento serie, CancellationToken cancelacion = default);

    /// <summary>Guarda un documento nuevo. Hay a lo sumo un comprobante por pedido y una nota por reembolso.</summary>
    Task Agregar(DocumentoEmitido documento, CancellationToken cancelacion = default);
}

/// <summary>Genera códigos de verificación con un generador aleatorio criptográfico (CPB-13).</summary>
public interface IGeneradorDeCodigosDeVerificacion
{
    CodigoDeVerificacion Siguiente();
}

/// <summary>El emisor vigente, tomado de la configuración, para copiarlo en cada documento nuevo (CPB-07, CPB-09).</summary>
public interface IEmisorDeLosComprobantes
{
    EmisorEnElDocumento Actual { get; }
}
