using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BabelHub.Ecommerce.Domain.Carrito;

/// <summary>El documento de identidad de una boleta.</summary>
public enum DocumentoDelCheckout
{
    Dni,
    CarneDeExtranjeria,
}

/// <summary>
/// Los datos del comprobante que el checkout guarda hasta que la compra termina (<c>ecommerce-comprobantes</c> CPB-01, CPB-27). <b>Sus reglas las aplica quien emite</b> (el puerto que la Aplicación consulta antes de guardarlos); aquí solo
/// se garantiza que están completos, sin caracteres de control y dentro de sus topes. Son datos personales: nunca se imprimen ni se serializan (CPB-22). Una boleta lleva nombre y documento; una factura, RUC, razón social y dirección fiscal.
/// </summary>
[DebuggerDisplay("[redactado]")]
[JsonConverter(typeof(ConversorDeComprobanteDelCheckout))]
public sealed record ComprobanteDelCheckout
{
    private const int LargoDeUnTexto = 200;

    private const int LargoDeUnNumero = 20;

    private ComprobanteDelCheckout()
    {
    }

    public bool EsFactura { get; private init; }

    public string? Nombre { get; private init; }

    public DocumentoDelCheckout? TipoDeDocumento { get; private init; }

    public string? NumeroDeDocumento { get; private init; }

    public string? Ruc { get; private init; }

    public string? RazonSocial { get; private init; }

    public string? DireccionFiscal { get; private init; }

    public static ComprobanteDelCheckout DeBoleta(string nombre, DocumentoDelCheckout tipoDeDocumento, string numeroDeDocumento) =>
        Enum.IsDefined(tipoDeDocumento)
            ? new ComprobanteDelCheckout
            {
                Nombre = Completo(nombre, LargoDeUnTexto, nameof(nombre)),
                TipoDeDocumento = tipoDeDocumento,
                NumeroDeDocumento = Completo(numeroDeDocumento, LargoDeUnNumero, nameof(numeroDeDocumento)),
            }
            : throw new ArgumentException("El tipo de documento no es válido.", nameof(tipoDeDocumento));

    public static ComprobanteDelCheckout DeFactura(string ruc, string razonSocial, string direccionFiscal) =>
        new()
        {
            EsFactura = true,
            Ruc = Completo(ruc, LargoDeUnNumero, nameof(ruc)),
            RazonSocial = Completo(razonSocial, LargoDeUnTexto, nameof(razonSocial)),
            DireccionFiscal = Completo(direccionFiscal, LargoDeUnTexto, nameof(direccionFiscal)),
        };

    public override string ToString() => "[redactado]";

    private static string Completo(string valor, int largo, string campo) =>
        !string.IsNullOrWhiteSpace(valor) && valor.Length <= largo && !valor.Any(char.IsControl)
            ? valor
            : throw new ArgumentException("Un dato del comprobante falta, es demasiado largo o tiene caracteres de control.", campo);
}

internal sealed class ConversorDeComprobanteDelCheckout : JsonConverter<ComprobanteDelCheckout>
{
    public override ComprobanteDelCheckout Read(ref Utf8JsonReader lector, Type tipo, JsonSerializerOptions opciones) =>
        throw new NotSupportedException("Los datos del comprobante no se leen de un texto.");

    public override void Write(Utf8JsonWriter escritor, ComprobanteDelCheckout valor, JsonSerializerOptions opciones) => escritor.WriteStringValue("[redactado]");
}
