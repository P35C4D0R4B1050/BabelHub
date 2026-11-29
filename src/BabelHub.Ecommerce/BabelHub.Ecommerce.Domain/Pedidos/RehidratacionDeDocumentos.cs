namespace BabelHub.Ecommerce.Domain.Pedidos;

/// <summary>Lo guardado de un documento. <see cref="ComprobanteId"/>, <see cref="ComprobanteCitado"/> y <see cref="ReembolsoId"/> solo existen en una nota.</summary>
public sealed record DocumentoPersistido(
    Guid Id,
    Guid PedidoId,
    NumeroDelDocumento Numero,
    DateTimeOffset EmitidoEn,
    CodigoDeVerificacion Codigo,
    EmisorEnElDocumento Emisor,
    DatosDelAdquirente? Adquirente,
    string? DireccionDeEntrega,
    string? CodigoDeCliente,
    IReadOnlyList<FilaDelDocumento> Filas,
    DateTimeOffset? AnonimizadoEn,
    DateTimeOffset? AnonimizadoAPedidoEn,
    DateTimeOffset? CerradoEnElRegistroEn,
    Guid? ComprobanteId = null,
    NumeroDelDocumento? ComprobanteCitado = null,
    Guid? ReembolsoId = null)
{
    public override string ToString() => $"DocumentoPersistido {{ Numero = {Numero} }}";
}

public abstract partial class DocumentoEmitido
{
    /// <summary>Rehidrata un documento desde sus filas (solo la Infraestructura): no valida ni recalcula, porque lo guardado ya se validó al escribirlo.</summary>
    public static DocumentoEmitido Rehidratar(DocumentoPersistido datos)
    {
        ArgumentNullException.ThrowIfNull(datos);
        DocumentoEmitido documento = datos.Numero.Serie.EsNota ? new NotaDeAnulacion(datos) : new Comprobante(datos);
        documento.AnonimizadoEn = datos.AnonimizadoEn;
        documento.AnonimizadoAPedidoEn = datos.AnonimizadoAPedidoEn;
        documento.CerradoEnElRegistroEn = datos.CerradoEnElRegistroEn;
        return documento;
    }

    private protected DocumentoEmitido(DocumentoPersistido datos)
        : this(
            datos.Id, datos.PedidoId, datos.Numero, datos.EmitidoEn, datos.Codigo, datos.Emisor, datos.Adquirente, datos.DireccionDeEntrega, datos.CodigoDeCliente, datos.Filas)
    {
    }
}

public sealed partial class Comprobante
{
    internal Comprobante(DocumentoPersistido datos)
        : base(datos)
    {
    }
}

public sealed partial class NotaDeAnulacion
{
    internal NotaDeAnulacion(DocumentoPersistido datos)
        : base(datos)
    {
        ComprobanteId = datos.ComprobanteId ?? throw new InvalidOperationException("Una nota guardada no cita su comprobante.");
        ComprobanteCitado = datos.ComprobanteCitado ?? throw new InvalidOperationException("Una nota guardada no cita su comprobante.");
        ReembolsoId = datos.ReembolsoId ?? throw new InvalidOperationException("Una nota guardada no cita su reembolso.");
    }
}
