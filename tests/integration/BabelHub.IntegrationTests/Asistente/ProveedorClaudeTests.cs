using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BabelHub.Ecommerce.Application.Asistente.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Asistente;
using BabelHub.Ecommerce.Infrastructure.Asistente;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace BabelHub.IntegrationTests.Asistente;

/// <summary>
/// El adaptador real del proveedor (T12, D07) contra un servidor HTTP local que hace de API de mensajes: se revisan la carga útil y las cabeceras que de verdad salen, y
/// cómo se leen las respuestas válidas, inválidas, rechazadas, cortadas, con error o lentas. Nunca sale a la red.
/// </summary>
public sealed class ProveedorClaudeTests : IAsyncLifetime
{
    // Las llaves ficticias se arman al correr: ningún escáner de secretos las confunde con reales.
    private static readonly string Llave = string.Concat("sk-", "ant-", "prueba-", Guid.NewGuid().ToString("N"));

    private readonly ConcurrentQueue<(string Ruta, Dictionary<string, string> Cabeceras, string Cuerpo)> _recibidas = new();
    private WebApplication _servidor = null!;
    private Uri _direccion = null!;

    /// <summary>Lo que responde el servidor a la próxima llamada: estado y cuerpo.</summary>
    private Func<HttpContext, Task> _respuesta = c => Escribir(c, 200, Mensaje("end_turn", SalidaValida));

    private static readonly string SalidaValida = JsonSerializer.Serialize(new
    {
        intencion = "recomendar",
        texto = "Te sugiero «La esfinge de los hielos».",
        obras = new[] { "22222222-2222-4222-8222-222222222222" },
        seccionesDeAyuda = Array.Empty<string>(),
        pantalla = (string?)null,
        tituloExterno = (string?)null,
    });

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _servidor = builder.Build();
        _servidor.Run(async contexto =>
        {
            using var lector = new StreamReader(contexto.Request.Body, Encoding.UTF8);
            var cuerpo = await lector.ReadToEndAsync(contexto.RequestAborted);
            _recibidas.Enqueue((contexto.Request.Path.Value ?? string.Empty, contexto.Request.Headers.ToDictionary(h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase), cuerpo));
            await _respuesta(contexto);
        });
        await _servidor.StartAsync();
        _direccion = new Uri(_servidor.Urls.First());
    }

    public async Task DisposeAsync() => await _servidor.DisposeAsync();

    private static string Mensaje(string motivo, string texto, string? uso = null) =>
        "{\"id\":\"msg_01\",\"type\":\"message\",\"role\":\"assistant\",\"model\":\"claude-haiku-5-5\",\"content\":[{\"type\":\"text\",\"text\":"
        + JsonSerializer.Serialize(texto) + "}],\"stop_reason\":\"" + motivo + "\",\"stop_sequence\":null,\"usage\":"
        + (uso ?? "{\"input_tokens\":120,\"output_tokens\":40,\"cache_creation_input_tokens\":0,\"cache_read_input_tokens\":15000}") + "}";

    private static async Task Escribir(HttpContext contexto, int estado, string cuerpo)
    {
        contexto.Response.StatusCode = estado;
        contexto.Response.ContentType = "application/json";
        await contexto.Response.WriteAsync(cuerpo, contexto.RequestAborted);
    }

    private ClaudeProveedorDeLenguaje Proveedor(HttpClient? http = null)
    {
        var opciones = new OpcionesDeClaude(new ValorSecreto(Llave), Host: _direccion);
        return new ClaudeProveedorDeLenguaje(FabricaDelClienteDeClaude.Crear(opciones, http ?? new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false })), opciones);
    }

    private static SolicitudAlModelo Solicitud() => new(
        InstruccionesDelAsistente.Texto,
        "DATOS-00112233445566778899aabb\nCATÁLOGO\n{\"id\":\"x\"}\nDATOS-00112233445566778899aabb",
        "CONSULTA-ffeeddccbbaa99887766554433\nConsulta actual:\nnovelas polares\nCONSULTA-ffeeddccbbaa99887766554433",
        InstruccionesDelAsistente.EsquemaDeSalida(EnlacesDelAsistente.Pantallas.Keys),
        1024);

    [Fact]
    [Trait("Criterio", "AC-ASI-08")]
    public async Task Responder_EnviaSoloLoPrevistoConLaLlaveEnSuCabecera()
    {
        var solicitud = Solicitud();

        await Proveedor().Responder(solicitud, default);

        var (ruta, cabeceras, cuerpo) = Assert.Single(_recibidas);
        Assert.Equal("/v1/messages", ruta);
        // El SDK 13.17.0 envía la llave como «Authorization: Bearer» (doc de ClientOptions.ApiKey); solo ahí.
        Assert.Equal("Bearer " + Llave, cabeceras["Authorization"]);
        Assert.Single(cabeceras, c => c.Value.Contains(Llave, StringComparison.Ordinal));
        Assert.DoesNotContain(Llave, cuerpo, StringComparison.Ordinal);
        Assert.False(cabeceras.ContainsKey("x-api-key"));
        Assert.DoesNotContain(cabeceras.Keys, k => k.StartsWith("X-Credencial", StringComparison.OrdinalIgnoreCase) || k.StartsWith("X-Forwarded", StringComparison.OrdinalIgnoreCase)
            || k is "X-Actor" or "X-Usuario" or "X-Rol" or "traceparent" or "baggage");

        var json = JsonNode.Parse(cuerpo)!.AsObject();
        Assert.Equal("claude-haiku-5-5", json["model"]!.GetValue<string>());
        Assert.Equal(1024, json["max_tokens"]!.GetValue<int>());
        Assert.Equal("disabled", json["thinking"]!["type"]!.GetValue<string>());
        Assert.Equal("low", json["output_config"]!["effort"]!.GetValue<string>());
        Assert.Equal("json_schema", json["output_config"]!["format"]!["type"]!.GetValue<string>());
        Assert.Equal("object", json["output_config"]!["format"]!["schema"]!["type"]!.GetValue<string>());
        Assert.False(json.ContainsKey("tools"));
        Assert.False(json.ContainsKey("metadata"));
        Assert.False(json.ContainsKey("stream"));

        var system = json["system"]!.AsArray();
        Assert.Equal(InstruccionesDelAsistente.Texto, Assert.Single(system)!["text"]!.GetValue<string>());
        Assert.Null(system[0]!["cache_control"]);

        var mensaje = Assert.Single(json["messages"]!.AsArray())!;
        Assert.Equal("user", mensaje["role"]!.GetValue<string>());
        var bloques = mensaje["content"]!.AsArray();
        Assert.Equal(2, bloques.Count);
        Assert.Equal(solicitud.BloqueDeDatos, bloques[0]!["text"]!.GetValue<string>());
        Assert.Equal("ephemeral", bloques[0]!["cache_control"]!["type"]!.GetValue<string>());
        Assert.Equal(solicitud.BloqueDeLaConsulta, bloques[1]!["text"]!.GetValue<string>());
        Assert.Null(bloques[1]!["cache_control"]);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-08")]
    public async Task Responder_NoUsaLasVariablesAnthropicDelEntorno()
    {
        var previas = (Environment.GetEnvironmentVariable("ANTHROPIC_BASE_URL"), Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY"));
        Environment.SetEnvironmentVariable("ANTHROPIC_BASE_URL", "http://127.0.0.1:1");
        Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", string.Concat("sk-", "ant-", "del-entorno-", Guid.NewGuid().ToString("N")));
        try
        {
            await Proveedor().Responder(Solicitud(), default);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ANTHROPIC_BASE_URL", previas.Item1);
            Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", previas.Item2);
        }

        Assert.Equal("Bearer " + Llave, Assert.Single(_recibidas).Cabeceras["Authorization"]);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public async Task Responder_UnaRespuestaValida_DevuelveLaSalidaYElConsumo()
    {
        var respuesta = await Proveedor().Responder(Solicitud(), default);

        Assert.Equal("recomendar", respuesta.Salida!.Intencion);
        Assert.Equal("22222222-2222-4222-8222-222222222222", Assert.Single(respuesta.Salida.Obras!));
        Assert.Equal(new ConsumoDelModelo(120, 0, 15_000, 40), respuesta.Consumo);
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-07")]
    [InlineData("refusal")]
    [InlineData("max_tokens")]
    [InlineData("tool_use")]
    public async Task Responder_ConOtroMotivoDeParada_EsInvalidaPeroConConsumo(string motivo)
    {
        _respuesta = c => Escribir(c, 200, Mensaje(motivo, SalidaValida));

        var respuesta = await Proveedor().Responder(Solicitud(), default);

        Assert.Null(respuesta.Salida);
        Assert.NotNull(respuesta.Consumo);
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-07")]
    [InlineData("no es json")]
    [InlineData("[1,2]")]
    public async Task Responder_ConUnTextoQueNoEsLaSalida_EsInvalida(string texto)
    {
        _respuesta = c => Escribir(c, 200, Mensaje("end_turn", texto));

        Assert.Null((await Proveedor().Responder(Solicitud(), default)).Salida);
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-07")]
    [InlineData(500)]
    [InlineData(529)]
    [InlineData(401)]
    [InlineData(429)]
    public async Task Responder_ConUnError_LanzaSinElCuerpoNiLaLlaveYNoReintenta(int estado)
    {
        _respuesta = c => Escribir(c, estado, "{\"type\":\"error\",\"error\":{\"type\":\"x\",\"message\":\"detalle-secreto-del-proveedor\"}}");

        var error = await Assert.ThrowsAsync<ProveedorDeLenguajeNoDisponibleException>(() => Proveedor().Responder(Solicitud(), default));

        Assert.DoesNotContain("detalle-secreto", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Llave, error.ToString(), StringComparison.Ordinal);
        Assert.Single(_recibidas);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public async Task Responder_ConUnaRedireccion_NoLaSigue()
    {
        _respuesta = c =>
        {
            c.Response.StatusCode = StatusCodes.Status307TemporaryRedirect;
            c.Response.Headers.Location = "http://127.0.0.1:1/v1/messages";
            return Task.CompletedTask;
        };

        await Assert.ThrowsAsync<ProveedorDeLenguajeNoDisponibleException>(() => Proveedor().Responder(Solicitud(), default));
        Assert.Single(_recibidas);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public async Task Responder_LentoYCancelado_PropagaLaCancelacion()
    {
        _respuesta = async c => await Task.Delay(TimeSpan.FromSeconds(20), c.RequestAborted);
        using var plazo = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Proveedor().Responder(Solicitud(), plazo.Token));
    }

    /// <summary>Prueba de humo contra la API real: solo corre con <c>BABELHUB_PRUEBA_PROVEEDOR_REAL=1</c> y la llave en el entorno local (nunca en CI). Texto fijo, sin datos personales.</summary>
    [Fact]
    [Trait("Categoria", "ProveedorReal")]
    public async Task Humo_ContraElProveedorReal()
    {
        var llave = Environment.GetEnvironmentVariable("BABELHUB__Asistente__Credencial__Llave");
        if (Environment.GetEnvironmentVariable("BABELHUB_PRUEBA_PROVEEDOR_REAL") != "1" || string.IsNullOrWhiteSpace(llave))
        {
            return;
        }

        var opciones = new OpcionesDeClaude(new ValorSecreto(llave));
        var proveedor = new ClaudeProveedorDeLenguaje(FabricaDelClienteDeClaude.Crear(opciones, new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false })), opciones);
        var catalogo = CatalogoCompacto.Crear([new ObraCompacta(Guid.Parse("22222222-2222-4222-8222-222222222222"), "La esfinge de los hielos", "Julio Verne", "Aventura", "Una expedición polar.")], "DATOS-00112233445566778899aabb");
        var ayuda = new AyudaPublicada("2026-12-16-00000000", "", [new SeccionDeAyuda("pagos", "Pagos", "Pagas con tarjeta.", "/carrito")]);
        var solicitud = ConstruirLaSolicitud.Armar(ayuda, catalogo, new ConsultaRedactada("recomiéndame una novela de una expedición polar", [], []), 1024).Solicitud;

        var respuesta = await proveedor.Responder(solicitud, default);

        Assert.NotNull(respuesta.Salida);
        Assert.NotNull(respuesta.Consumo);
    }
}
