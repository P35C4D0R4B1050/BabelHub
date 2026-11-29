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
    /// <summary>Completo según su tipo, sin datos del otro, sin caracteres de control y dentro de los topes con que Carrito los guarda. Las reglas de cada dato las aplica quien emite.</summary>
    public bool EstaCompleto() => EsFactura
        ? Valido(Ruc, 20) && Valido(RazonSocial, 200) && Valido(DireccionFiscal, 200) && Nombre is null && TipoDeDocumento is null && NumeroDeDocumento is null
        : Valido(Nombre, 200) && TipoDeDocumento is { } tipo && Enum.IsDefined(tipo) && Valido(NumeroDeDocumento, 20) && Ruc is null && RazonSocial is null && DireccionFiscal is null;

    private static bool Valido(string? valor, int largo) => !string.IsNullOrWhiteSpace(valor) && valor.Length <= largo && !valor.Any(char.IsControl);

    private bool PrintMembers(StringBuilder constructor)
    {
        constructor.Append("(redactado)");
        return true;
    }
}
