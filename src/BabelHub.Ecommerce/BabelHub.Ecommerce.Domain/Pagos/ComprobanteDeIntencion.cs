using System.Text;

namespace BabelHub.Ecommerce.Domain.Pagos;

/// <summary>El documento de identidad de una boleta.</summary>
public enum DocumentoDeLaIntencion
{
    Dni,
    CarneDeExtranjeria,
}

/// <summary>
/// La copia <b>congelada</b> de los datos del comprobante en la intención de pago (<c>ecommerce-comprobantes</c> CPB-03): lo que se entrega al emitirlo. No va a la pasarela ni a los registros (CPB-22): su <c>ToString</c> no muestra nada. Una
/// factura lleva RUC, razón social y dirección fiscal; una boleta, nombre y documento.
/// </summary>
public sealed record ComprobanteDeIntencion(
    bool EsFactura,
    string? Nombre,
    DocumentoDeLaIntencion? TipoDeDocumento,
    string? NumeroDeDocumento,
    string? Ruc,
    string? RazonSocial,
    string? DireccionFiscal)
{
    private bool PrintMembers(StringBuilder constructor)
    {
        constructor.Append("(redactado)");
        return true;
    }
}
