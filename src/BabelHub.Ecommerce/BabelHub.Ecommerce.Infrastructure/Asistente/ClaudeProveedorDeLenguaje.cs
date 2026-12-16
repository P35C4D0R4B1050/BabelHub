using System.Text.Json;
using Anthropic;
using Anthropic.Core;
using Anthropic.Models.Messages;
using BabelHub.Ecommerce.Application.Asistente.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.Infrastructure.Asistente;

/// <summary>
/// Cómo se habla con el proveedor real (D07): la llave (solo del entorno, como <see cref="ValorSecreto"/>), el modelo y el host. El host es la constante
/// <see cref="HostDelProveedor"/>; solo Desarrollo y Pruebas pueden sustituirlo (lo comprueba la composición, T14).
/// </summary>
public sealed record OpcionesDeClaude(ValorSecreto Llave, string Modelo = OpcionesDeClaude.ModeloPorOmision, Uri? Host = null)
{
    public const string ModeloPorOmision = "claude-haiku-5-5";

    public static readonly Uri HostDelProveedor = new("https://api.anthropic.com");

    public Uri HostEfectivo => Host ?? HostDelProveedor;

    public override string ToString() => $"OpcionesDeClaude {{ Modelo = {Modelo} }}";
}

/// <summary>
/// Crea el cliente del SDK <b>explícitamente</b> (D07): nunca con el constructor que lee <c>ANTHROPIC_*</c> del entorno. La llave va solo en su cabecera, el host es el
/// de <see cref="OpcionesDeClaude"/>, sin reintentos (D04), con el plazo de 30 s (SEG-14) y con el <see cref="HttpClient"/> de <c>AgregarClienteDeProveedorExterno</c>
/// (D16: sin la credencial interna de servicio, sin redirecciones, 64 KiB).
/// </summary>
internal static class FabricaDelClienteDeClaude
{
    public static readonly TimeSpan Plazo = TimeSpan.FromSeconds(30);

    public static AnthropicClient Crear(OpcionesDeClaude opciones, HttpClient http)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(http);
        return new AnthropicClient(new ClientOptions
        {
            ApiKey = opciones.Llave.Revelar(),
            BaseUrl = opciones.HostEfectivo.ToString().TrimEnd('/'),
            MaxRetries = 0,
            Timeout = Plazo,
            HttpClient = http,
        });
    }
}

/// <summary>
/// El proveedor real del modelo de lenguaje (D07): una llamada a la API de mensajes con el modelo configurado (Claude Haiku 5.5), esfuerzo <c>low</c>, sin pensamiento,
/// <c>max_tokens</c> de la solicitud, salida estructurada con el esquema de D01, el <c>system</c> solo con las instrucciones, el bloque de datos marcado para la caché, sin
/// herramientas, sin <c>metadata</c> y sin streaming. Un <c>stop_reason</c> distinto de <c>end_turn</c> (también <c>refusal</c> y <c>max_tokens</c>) o una salida que no se
/// puede leer es una respuesta inválida: <see cref="RespuestaDelModelo.Salida"/> nula, con el consumo si lo hubo. Las excepciones del SDK se envuelven sin su mensaje ni el
/// cuerpo; nunca se registran la solicitud, la respuesta ni las cabeceras.
/// </summary>
internal sealed class ClaudeProveedorDeLenguaje(AnthropicClient cliente, OpcionesDeClaude opciones) : IProveedorDeLenguaje
{
    public async Task<RespuestaDelModelo> Responder(SolicitudAlModelo solicitud, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        Message respuesta;
        try
        {
            respuesta = await cliente.Messages.Create(Parametros(solicitud, opciones.Modelo), cancelacion).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Ni el mensaje ni el cuerpo del proveedor salen de aquí (SEG-10): solo el tipo de falla.
            throw new ProveedorDeLenguajeNoDisponibleException(ex.GetType().Name);
        }

        return Leer(respuesta);
    }

    /// <summary>Los parámetros de la llamada; separados para que una prueba los revise sin red.</summary>
    internal static MessageCreateParams Parametros(SolicitudAlModelo solicitud, string modelo) => new()
    {
        Model = modelo,
        MaxTokens = solicitud.MaximoDeTokensDeSalida,
        Thinking = new ThinkingConfigDisabled(),
        OutputConfig = new OutputConfig
        {
            Effort = Effort.Low,
            Format = new JsonOutputFormat { Schema = Esquema(solicitud.EsquemaDeSalida) },
        },
        System = new List<TextBlockParam> { new() { Text = solicitud.Instrucciones } },
        Messages =
        [
            new UserMessageParam
            {
                Content = new List<ContentBlockParam>
                {
                    new TextBlockParam { Text = solicitud.BloqueDeDatos, CacheControl = new CacheControlEphemeral() },
                    new TextBlockParam { Text = solicitud.BloqueDeLaConsulta },
                },
            },
        ],
    };

    internal static RespuestaDelModelo Leer(Message respuesta)
    {
        var consumo = Consumo(respuesta.Usage);
        if (respuesta.StopReason is not { } motivo || motivo != StopReason.EndTurn)
        {
            return new RespuestaDelModelo(null, consumo);
        }

        var texto = string.Concat(respuesta.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        return new RespuestaDelModelo(SalidaCruda(texto), consumo);
    }

    private static Dictionary<string, JsonElement> Esquema(string esquema)
    {
        using var documento = JsonDocument.Parse(esquema);
        return documento.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone(), StringComparer.Ordinal);
    }

    private static ConsumoDelModelo? Consumo(Usage? uso)
    {
        if (uso is null)
        {
            return null;
        }

        try
        {
            return new ConsumoDelModelo(uso.InputTokens, uso.CacheCreationInputTokens ?? 0, uso.CacheReadInputTokens ?? 0, uso.OutputTokens);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static SalidaCrudaDelModelo? SalidaCruda(string texto)
    {
        try
        {
            using var json = JsonDocument.Parse(texto);
            var raiz = json.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return new SalidaCrudaDelModelo(
                Cadena(raiz, "intencion"),
                Cadena(raiz, "texto"),
                Lista(raiz, "obras"),
                Lista(raiz, "seccionesDeAyuda"),
                Cadena(raiz, "pantalla"),
                Cadena(raiz, "tituloExterno"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Cadena(JsonElement raiz, string nombre) =>
        raiz.TryGetProperty(nombre, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;

    private static List<string?>? Lista(JsonElement raiz, string nombre) =>
        raiz.TryGetProperty(nombre, out var valor) && valor.ValueKind == JsonValueKind.Array
            ? valor.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() : null).ToList()
            : null;
}

/// <summary>El proveedor no respondió: solo lleva el tipo de la falla, nunca el mensaje ni el cuerpo del proveedor.</summary>
public sealed class ProveedorDeLenguajeNoDisponibleException(string tipoDeFalla) : Exception("El proveedor del modelo de lenguaje no respondió (" + tipoDeFalla + ").");
