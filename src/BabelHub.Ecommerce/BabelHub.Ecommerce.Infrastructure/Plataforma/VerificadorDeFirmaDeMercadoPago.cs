using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Infrastructure.Plataforma;

/// <summary>Si la entrada de avisos de Mercado Pago existe: solo con el secreto de avisos configurado (PAG-60). El anfitrión la consulta para mapear o no la ruta.</summary>
public sealed record AvisosDeMercadoPagoHabilitados(bool Valor);

/// <summary>
/// Verifica la firma de los avisos de Mercado Pago (T61; PAG-19, PAG-60): HMAC-SHA256 en hexadecimal sobre el manifiesto <c>id:&lt;data.id en minúsculas&gt;;request-id:&lt;x-request-id&gt;;ts:&lt;ts en milisegundos&gt;;</c> (la parte ausente se omite), con el secreto de la
/// aplicación y, en una rotación, el anterior. Se prueban todos los secretos sin cortar al primer acierto y se compara en tiempo constante. La entrada genérica de <c>Plataforma</c> solo entrega la marca (en segundos, que ella misma comprueba contra su tolerancia) y la firma como texto: aquí la
/// firma llega empaquetada como <c>ts|request-id|data.id|v1</c> (<see cref="Empaquetar"/>) y se exige que <c>ts</c> en segundos sea la marca recibida, para que la tolerancia de <c>Plataforma</c> cubra el mismo instante que firmó la pasarela. Cualquier otro proveedor pasa al verificador genérico.
/// El esquema es un supuesto a validar con el simulador del panel (S8): sin secreto configurado la entrada de avisos no se habilita (PAG-60).
/// </summary>
public sealed class VerificadorDeFirmaDeMercadoPago(OpcionesDeFirmaDeIntegraciones opciones, IVerificadorDeFirma siguiente) : IVerificadorDeFirma
{
    public const string Proveedor = "mercadopago";

    /// <summary>
    /// La marca en segundos que espera <c>Plataforma</c> a partir del <c>ts</c> de la cabecera <c>x-signature</c>; <c>null</c> si no es un número. <b>El aviso real de Mercado Pago trae el <c>ts</c> en segundos</b> (10 dígitos; observado el 2026-12-04 con la sandbox, aunque se suponía
    /// en milisegundos): un valor de 12 dígitos o más se toma como milisegundos y se divide, por si la pasarela cambia de unidad. El manifiesto firmado usa el <c>ts</c> tal como llegó.
    /// </summary>
    public static string? MarcaEnSegundos(string? ts) =>
        long.TryParse(ts, NumberStyles.None, CultureInfo.InvariantCulture, out var valor) ? (valor >= UmbralDeMilisegundos ? valor / 1000 : valor).ToString(CultureInfo.InvariantCulture) : null;

    /// <summary>Un <c>ts</c> desde aquí (10^11) no puede ser segundos (sería el año 5138): es milisegundos.</summary>
    private const long UmbralDeMilisegundos = 100_000_000_000L;

    /// <summary>Empaqueta lo que firmó la pasarela para pasarlo por la entrada genérica.</summary>
    public static string Empaquetar(string tsEnMilisegundos, string? requestId, string? dataId, string v1) =>
        string.Join('|', tsEnMilisegundos, requestId ?? string.Empty, dataId ?? string.Empty, v1);

    /// <summary>
    /// Traduce las cabeceras de un aviso de Mercado Pago a la marca (en segundos) y la firma empaquetada que entiende la entrada genérica: <c>x-signature</c> trae <c>ts=&lt;ms&gt;,v1=&lt;hex&gt;</c>, <c>x-request-id</c> el identificador de la solicitud y <c>data.id</c> llega en la
    /// consulta de la URL. Devuelve <see langword="false"/> si falta <c>ts</c> o <c>v1</c> o algo excede su largo; no repite nada de lo recibido.
    /// </summary>
    public static bool TryTraducirCabeceras(string? xSignature, string? requestId, string? dataId, out string marca, out string firma)
    {
        marca = string.Empty;
        firma = string.Empty;
        if (string.IsNullOrWhiteSpace(xSignature) || xSignature.Length > 512 || requestId?.Length > 128 || dataId?.Length > 128)
        {
            return false;
        }

        string? ts = null;
        string? v1 = null;
        foreach (var parte in xSignature.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var igual = parte.IndexOf('=', StringComparison.Ordinal);
            if (igual <= 0)
            {
                continue;
            }

            var clave = parte[..igual].Trim();
            var valor = parte[(igual + 1)..].Trim();
            if (string.Equals(clave, "ts", StringComparison.Ordinal))
            {
                ts = valor;
            }
            else if (string.Equals(clave, "v1", StringComparison.Ordinal))
            {
                v1 = valor;
            }
        }

        var segundos = MarcaEnSegundos(ts);
        if (segundos is null || string.IsNullOrEmpty(v1) || ts is not { Length: <= 20 })
        {
            return false;
        }

        marca = segundos;
        firma = Empaquetar(ts, requestId, dataId, v1);
        return true;
    }

    private static bool CoincideConElCuerpo(string dataIdFirmado, ReadOnlySpan<byte> cuerpo)
    {
        try
        {
            var lector = new System.Text.Json.Utf8JsonReader(cuerpo);
            using var json = System.Text.Json.JsonDocument.ParseValue(ref lector);
            return json.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object
                && json.RootElement.TryGetProperty("data", out var datos)
                && datos.ValueKind == System.Text.Json.JsonValueKind.Object
                && datos.TryGetProperty("id", out var id)
                && id.ValueKind is System.Text.Json.JsonValueKind.String or System.Text.Json.JsonValueKind.Number
                && string.Equals(id.ValueKind == System.Text.Json.JsonValueKind.String ? id.GetString() : id.GetRawText(), dataIdFirmado, StringComparison.OrdinalIgnoreCase);
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    public bool Verificar(string proveedor, string marcaDeTiempo, ReadOnlyMemory<byte> cuerpo, string firma)
    {
        if (!string.Equals(proveedor, Proveedor, StringComparison.Ordinal))
        {
            return siguiente.Verificar(proveedor, marcaDeTiempo, cuerpo, firma);
        }

        var secretos = opciones.SecretosDe(proveedor);
        if (secretos is null || string.IsNullOrEmpty(marcaDeTiempo) || string.IsNullOrEmpty(firma))
        {
            return false;
        }

        var partes = firma.Split('|');
        if (partes.Length != 4 || partes[0].Length == 0 || partes[0].Length > 20 || partes[1].Length > 128 || partes[2].Length > 128 || partes[3].Length > 128)
        {
            return false;
        }

        // El ts firmado, en segundos, es la marca que Plataforma ya comprobó contra su tolerancia: si no coinciden, la firma no cubre ese instante.
        if (MarcaEnSegundos(partes[0]) != marcaDeTiempo)
        {
            return false;
        }

        // El cuerpo no entra en la firma (solo data.id de la URL, x-request-id y ts): el aviso solo vale si el data.id firmado existe y es el del cuerpo. Sin esto, una cabecera firmada válida con otro cuerpo saltaría la deduplicación y dirigiría la consulta a otro intento.
        if (partes[2].Length == 0 || !CoincideConElCuerpo(partes[2], cuerpo.Span))
        {
            return false;
        }

        byte[] recibida;
        try
        {
            recibida = Convert.FromHexString(partes[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        var manifiesto = new StringBuilder();
        if (partes[2].Length > 0)
        {
            manifiesto.Append("id:").Append(partes[2].ToLowerInvariant()).Append(';');
        }

        if (partes[1].Length > 0)
        {
            manifiesto.Append("request-id:").Append(partes[1]).Append(';');
        }

        manifiesto.Append("ts:").Append(partes[0]).Append(';');
        var mensaje = Encoding.UTF8.GetBytes(manifiesto.ToString());

        // Todos los secretos, sin cortar al primer acierto: el tiempo no dice cuál coincidió.
        var valida = false;
        foreach (var secreto in secretos)
        {
            valida |= CryptographicOperations.FixedTimeEquals(HMACSHA256.HashData(secreto, mensaje), recibida);
        }

        return valida;
    }
}
