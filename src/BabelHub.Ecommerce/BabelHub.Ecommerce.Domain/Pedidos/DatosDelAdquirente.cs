using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BabelHub.Ecommerce.Domain.Pedidos;

/// <summary>El comprobante que elige quien compra (CPB-01).</summary>
public enum TipoDeComprobante
{
    Boleta,
    Factura,
}

public enum TipoDeDocumentoDeIdentidad
{
    Dni,
    CarneDeExtranjeria,
}

/// <summary>El dato del paso de datos que falta o no cumple su regla; se informa el campo, nunca lo escrito (CPB-02).</summary>
public enum CampoDelAdquirente
{
    Nombre,
    TipoDeDocumento,
    NumeroDeDocumento,
    Ruc,
    RazonSocial,
    DireccionFiscal,
}

/// <summary>Los datos si todo cumple; si no, los campos que no.</summary>
public sealed record ResultadoDelAdquirente(DatosDelAdquirente? Datos, IReadOnlyList<CampoDelAdquirente> CamposInvalidos);

/// <summary>
/// Los datos de quien recibe un comprobante (<c>ecommerce-comprobantes</c> §5; CPB-01, CPB-02, CPB-22). Son <b>clases</b> y no <c>record</c> para que su texto y su serialización estén siempre redactados: ningún registro,
/// error ni auditoría los repite. Solo se recortan los espacios de los extremos y un carácter de control se rechaza (SEG-01).
/// </summary>
[DebuggerDisplay("[redactado]")]
[JsonConverter(typeof(ConvertidorDeAdquirente<DatosDelAdquirente>))]
public abstract class DatosDelAdquirente
{
    public const string Redactado = "[redactado]";
    public const int LongitudMaximaDelNombre = 200;
    public const int LongitudMaximaDeLaRazonSocial = 200;
    public const int LongitudMinimaDeLaDireccionFiscal = 10;
    public const int LongitudMaximaDeLaDireccionFiscal = 200;

    private protected DatosDelAdquirente(TipoDeComprobante tipo) => Tipo = tipo;

    public TipoDeComprobante Tipo { get; }

    public static ResultadoDelAdquirente DeBoleta(string? nombre, TipoDeDocumentoDeIdentidad? tipoDeDocumento, string? numeroDeDocumento)
    {
        var n = nombre?.Trim(' ');
        var numero = numeroDeDocumento?.Trim(' ');
        var invalidos = new List<CampoDelAdquirente>();
        if (!TextoValido(n, 1, LongitudMaximaDelNombre))
        {
            invalidos.Add(CampoDelAdquirente.Nombre);
        }

        if (tipoDeDocumento is not { } tipo || !Enum.IsDefined(tipo))
        {
            invalidos.Add(CampoDelAdquirente.TipoDeDocumento);
            if (string.IsNullOrEmpty(numero))
            {
                invalidos.Add(CampoDelAdquirente.NumeroDeDocumento);
            }
        }
        else if (!NumeroValido(tipo, numero))
        {
            invalidos.Add(CampoDelAdquirente.NumeroDeDocumento);
        }

        return invalidos.Count == 0
            ? new ResultadoDelAdquirente(new AdquirenteDeBoleta(n!, tipoDeDocumento!.Value, numero!), [])
            : new ResultadoDelAdquirente(null, invalidos);
    }

    public static ResultadoDelAdquirente DeFactura(string? ruc, string? razonSocial, string? direccionFiscal)
    {
        var r = ruc?.Trim(' ');
        var razon = razonSocial?.Trim(' ');
        var direccion = direccionFiscal?.Trim(' ');
        var invalidos = new List<CampoDelAdquirente>();
        if (!ReglaDelRuc.EsValido(r))
        {
            invalidos.Add(CampoDelAdquirente.Ruc);
        }

        if (!TextoValido(razon, 1, LongitudMaximaDeLaRazonSocial))
        {
            invalidos.Add(CampoDelAdquirente.RazonSocial);
        }

        // El mínimo se cuenta en caracteres, como lo cuenta la base: un par sustituto es uno solo.
        if (!TextoValido(direccion, LongitudMinimaDeLaDireccionFiscal, LongitudMaximaDeLaDireccionFiscal) || direccion!.EnumerateRunes().Count() < LongitudMinimaDeLaDireccionFiscal)
        {
            invalidos.Add(CampoDelAdquirente.DireccionFiscal);
        }

        return invalidos.Count == 0
            ? new ResultadoDelAdquirente(new AdquirenteDeFactura(r!, razon!, direccion!), [])
            : new ResultadoDelAdquirente(null, invalidos);
    }

    internal static bool TextoValido(string? valor, int minimo, int maximo) =>
        valor is not null && valor.Length >= minimo && valor.Length <= maximo && !string.IsNullOrWhiteSpace(valor) && !valor.Any(char.IsControl);

    /// <summary>DNI: 8 dígitos. Carné de extranjería: de 9 a 12 letras o dígitos.</summary>
    private static bool NumeroValido(TipoDeDocumentoDeIdentidad tipo, string? numero) =>
        numero is not null
        && (tipo == TipoDeDocumentoDeIdentidad.Dni
            ? numero.Length == 8 && numero.All(char.IsAsciiDigit)
            : numero.Length is >= 9 and <= 12 && numero.All(char.IsAsciiLetterOrDigit));

    public sealed override string ToString() => Redactado;
}

[DebuggerDisplay("[redactado]")]
[JsonConverter(typeof(ConvertidorDeAdquirente<AdquirenteDeBoleta>))]
public sealed class AdquirenteDeBoleta : DatosDelAdquirente
{
    internal AdquirenteDeBoleta(string nombre, TipoDeDocumentoDeIdentidad tipoDeDocumento, string numeroDeDocumento)
        : base(TipoDeComprobante.Boleta)
    {
        Nombre = nombre;
        TipoDeDocumento = tipoDeDocumento;
        NumeroDeDocumento = numeroDeDocumento;
    }

    public string Nombre { get; }

    public TipoDeDocumentoDeIdentidad TipoDeDocumento { get; }

    public string NumeroDeDocumento { get; }
}

[DebuggerDisplay("[redactado]")]
[JsonConverter(typeof(ConvertidorDeAdquirente<AdquirenteDeFactura>))]
public sealed class AdquirenteDeFactura : DatosDelAdquirente
{
    internal AdquirenteDeFactura(string ruc, string razonSocial, string direccionFiscal)
        : base(TipoDeComprobante.Factura)
    {
        Ruc = ruc;
        RazonSocial = razonSocial;
        DireccionFiscal = direccionFiscal;
    }

    public string Ruc { get; }

    public string RazonSocial { get; }

    public string DireccionFiscal { get; }
}

internal sealed class ConvertidorDeAdquirente<T> : JsonConverter<T>
    where T : DatosDelAdquirente
{
    public override T Read(ref Utf8JsonReader lector, Type tipo, JsonSerializerOptions opciones) =>
        throw new NotSupportedException("Los datos del adquirente no se leen de un texto.");

    public override void Write(Utf8JsonWriter escritor, T valor, JsonSerializerOptions opciones) => escritor.WriteStringValue(DatosDelAdquirente.Redactado);
}
