using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Formato;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.Ecommerce.Api.Pedidos;

/// <summary>El enlace a un documento desde el detalle de su pedido.</summary>
public sealed record EnlaceDeDocumentoVista(string Titulo, string Numero, string TotalTexto, string EstadoTexto, string Ruta);

/// <summary>
/// Los documentos en el detalle de un pedido (<c>ecommerce-comprobantes</c> plan §7): los enlaces, el aviso de que no tiene por ser una compra anterior (CPB-23) o de que ahora no se pueden mostrar.
/// </summary>
public sealed record ComprobantesDelDetalleVista(bool Disponible, IReadOnlyList<EnlaceDeDocumentoVista> Enlaces)
{
    public bool SinComprobante => Disponible && Enlaces.Count == 0;
}

/// <summary>Un documento completo listo para imprimir (CPB-11). <see cref="Qr"/> es nulo si no se pudo generar: la dirección va igual como texto. Son datos personales: la respuesta no se guarda ni se indexa (CPB-17).</summary>
public sealed class DocumentoVista : ModeloBaseDePagina
{
    public DocumentoCompleto Documento { get; set; } = null!;

    public CodigoQr? Qr { get; set; }

    public string RutaDelPedido { get; set; } = string.Empty;
}

/// <summary>Una nota de anulación pendiente en pantalla, sin datos personales (CPB-26).</summary>
public sealed record NotaPendienteVista(string PedidoCorto, string RutaDelPedido, string CompletadoTexto, bool Atrasada);

public sealed class NotasPendientesVista : ModeloBaseDePagina
{
    public IReadOnlyList<NotaPendienteVista> Notas { get; set; } = [];
}

/// <summary>Los textos de los documentos en pantalla.</summary>
public static class TextosDeComprobantes
{
    public const string Leyenda = "Documento de demostración, sin valor tributario";

    public static string Titulo(ClaseDeDocumento clase) => clase switch
    {
        ClaseDeDocumento.Boleta => "Boleta de venta",
        ClaseDeDocumento.Factura => "Factura",
        ClaseDeDocumento.NotaDeBoleta => "Nota de anulación de boleta",
        _ => "Nota de anulación de factura",
    };

    public static string Estado(EstadoDeDocumento estado) => estado switch
    {
        EstadoDeDocumento.Vigente => "Vigente",
        EstadoDeDocumento.Anulado => "Anulado",
        _ => "Emitida",
    };

    public static ComprobantesDelDetalleVista Enlaces(DocumentosDelPedido documentos, string rutaDelDetalle) => new(
        true,
        [.. documentos.Documentos.Select(d => new EnlaceDeDocumentoVista(Titulo(d.Clase), d.Numero, FormatoPeruano.Soles(d.Total), Estado(d.Estado), $"{rutaDelDetalle}/comprobantes/{d.DocumentoId:D}"))]);
}
