using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace BabelHub.Ecommerce.Application.Pagos;

/// <summary>
/// El documento del titular de la tarjeta que la pasarela pide para cobrar (PAG-02, PAG-30, PAG-64): en la v1, un DNI de exactamente 8 dígitos (decisión D34). Vive solo en la solicitud de cobro y no se
/// guarda ni se registra: su texto y su serialización están siempre redactados y solo <see cref="Revelar"/> entrega el valor, a quien lo envía a la pasarela.
/// </summary>
[JsonConverter(typeof(ConvertidorDelDocumentoDelPagador))]
public sealed partial class DocumentoDelPagador
{
    public const string Redactado = "[redactado]";

    private readonly string _valor;

    private DocumentoDelPagador(string valor) => _valor = valor;

    public static DocumentoDelPagador Crear(string? valor) =>
        TryCrear(valor, out var documento) ? documento : throw new ArgumentException("El documento no es válido.", nameof(valor));

    /// <summary>Un DNI tiene exactamente 8 dígitos, sin espacios ni letras.</summary>
    public static bool TryCrear(string? valor, [NotNullWhen(true)] out DocumentoDelPagador? documento)
    {
        documento = null;
        if (valor is null || !OchoDigitos().IsMatch(valor))
        {
            return false;
        }

        documento = new DocumentoDelPagador(valor);
        return true;
    }

    /// <summary>El valor, solo para quien lo envía a la pasarela.</summary>
    public string Revelar() => _valor;

    public override string ToString() => Redactado;

    [GeneratedRegex(@"\A[0-9]{8}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 250)]
    private static partial Regex OchoDigitos();
}

/// <summary>
/// El celular con el que se paga con Yape (PAG-56, PAG-64): 9 dígitos. Se envía a la pasarela con el token y no se guarda ni se registra; su texto y su serialización están redactados. El código OTP nunca llega aquí.
/// </summary>
[JsonConverter(typeof(ConvertidorDelCelularDeYape))]
public sealed partial class CelularDeYape
{
    public const string Redactado = "[redactado]";

    private readonly string _valor;

    private CelularDeYape(string valor) => _valor = valor;

    public static CelularDeYape Crear(string? valor) =>
        TryCrear(valor, out var celular) ? celular : throw new ArgumentException("El celular no es válido.", nameof(valor));

    public static bool TryCrear(string? valor, [NotNullWhen(true)] out CelularDeYape? celular)
    {
        celular = null;
        if (valor is null || !NueveDigitos().IsMatch(valor))
        {
            return false;
        }

        celular = new CelularDeYape(valor);
        return true;
    }

    /// <summary>El valor, solo para quien lo envía a la pasarela.</summary>
    public string Revelar() => _valor;

    public override string ToString() => Redactado;

    [GeneratedRegex(@"\A[0-9]{9}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 250)]
    private static partial Regex NueveDigitos();
}

public sealed class ConvertidorDelDocumentoDelPagador : JsonConverter<DocumentoDelPagador>
{
    public override DocumentoDelPagador? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && DocumentoDelPagador.TryCrear(reader.GetString(), out var documento)
            ? documento
            : throw new JsonException("El documento no es válido.");

    public override void Write(Utf8JsonWriter writer, DocumentoDelPagador value, JsonSerializerOptions options) => writer.WriteStringValue(DocumentoDelPagador.Redactado);
}

public sealed class ConvertidorDelCelularDeYape : JsonConverter<CelularDeYape>
{
    public override CelularDeYape? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && CelularDeYape.TryCrear(reader.GetString(), out var celular)
            ? celular
            : throw new JsonException("El celular no es válido.");

    public override void Write(Utf8JsonWriter writer, CelularDeYape value, JsonSerializerOptions options) => writer.WriteStringValue(CelularDeYape.Redactado);
}
