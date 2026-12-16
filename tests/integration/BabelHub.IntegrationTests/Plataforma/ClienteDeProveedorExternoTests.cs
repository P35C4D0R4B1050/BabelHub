using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace BabelHub.IntegrationTests.Plataforma;

/// <summary>
/// El cliente HTTP hacia un proveedor externo (<c>asistente-compra-ia</c> T02, D16; CTL-38, SEG-14), contra un servidor HTTP local de verdad (con el manejador primario real): nunca lleva la credencial interna de servicio, el
/// token interno del usuario ni las cabeceras de reenvío, de actor o de trazas (el <c>Authorization</c> que pone quien llama, la llave del proveedor, sí pasa); no reintenta; no sigue redirecciones; rechaza una respuesta de más de 64 KiB aunque se lea por flujo; corta por plazo y por cortacircuitos; y no deja registros
/// del cliente HTTP.
/// </summary>
public sealed class ClienteDeProveedorExternoTests : IAsyncLifetime
{
    private const string Nombre = "proveedor-de-prueba";
    private const int Limite = 64 * 1024;

    private readonly ConcurrentQueue<(string Ruta, Dictionary<string, string> Cabeceras)> _recibidas = new();
    private WebApplication _servidor = null!;
    private Uri _direccion = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _servidor = builder.Build();
        _servidor.Run(Responder);
        await _servidor.StartAsync();
        _direccion = new Uri(_servidor.Urls.First() + "/");
    }

    public async Task DisposeAsync() => await _servidor.DisposeAsync();

    private async Task Responder(HttpContext contexto)
    {
        var ruta = contexto.Request.Path.Value ?? string.Empty;
        _recibidas.Enqueue((ruta, contexto.Request.Headers.ToDictionary(h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase)));
        switch (ruta)
        {
            case "/redirige":
                contexto.Response.StatusCode = StatusCodes.Status302Found;
                contexto.Response.Headers.Location = new Uri(_direccion, "eco").ToString();
                return;
            case "/falla":
                contexto.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return;
            case "/lenta":
                await Task.Delay(TimeSpan.FromSeconds(10), contexto.RequestAborted);
                return;
            case "/grande-declarada":
                contexto.Response.ContentLength = Limite + 1;
                await contexto.Response.Body.WriteAsync(new byte[Limite + 1], contexto.RequestAborted);
                return;
            case "/grande-por-flujo":
                // Sin Content-Length (por trozos): el tope se cuenta con los bytes leídos.
                await EscribirPorTrozos(contexto, Limite + 4096);
                return;
            case "/gotea":
                // Las cabeceras llegan al instante y el cuerpo, despacio: el plazo debe cubrir también su lectura.
                await contexto.Response.Body.FlushAsync(contexto.RequestAborted);
                for (var i = 0; i < 20; i++)
                {
                    await contexto.Response.Body.WriteAsync(new byte[16], contexto.RequestAborted);
                    await contexto.Response.Body.FlushAsync(contexto.RequestAborted);
                    await Task.Delay(TimeSpan.FromMilliseconds(250), contexto.RequestAborted);
                }

                return;
            case "/justa":
                await EscribirPorTrozos(contexto, Limite);
                return;
            default:
                await contexto.Response.WriteAsync("ok", contexto.RequestAborted);
                return;
        }
    }

    private static async Task EscribirPorTrozos(HttpContext contexto, int total)
    {
        var trozo = new byte[4096];
        for (var escritos = 0; escritos < total; escritos += trozo.Length)
        {
            await contexto.Response.Body.WriteAsync(trozo.AsMemory(0, Math.Min(trozo.Length, total - escritos)), contexto.RequestAborted);
            await contexto.Response.Body.FlushAsync(contexto.RequestAborted);
        }
    }

    private (HttpClient Proveedor, HttpClient Servicio, RegistrosEnMemoria Registros) Clientes(OpcionesDelClienteDeServicio? opciones = null)
    {
        var registros = new RegistrosEnMemoria();
        var servicios = new ServiceCollection();
        servicios.AddLogging(l => l.SetMinimumLevel(LogLevel.Trace).AddProvider(registros));
        servicios.AddSingleton(new OpcionesDeCredencialesDeSalida([new(AlcanceDeServicio.LecturaDeDisponibilidad, new ValorSecreto("secreto-interno-del-alcance-de-disponibilidad-01"))]));
        servicios.AddSingleton<IOrigenDeSolicitud>(new OrigenFijo());

        // El cliente entre servicios, registrado en el mismo contenedor: su manejador de credenciales no debe llegar al del proveedor.
        servicios.AgregarClienteDeServicio("inventario", _direccion);
        servicios.AgregarClienteDeProveedorExterno(Nombre, _direccion, opciones ?? Rapido());
        var fabrica = servicios.BuildServiceProvider().GetRequiredService<IHttpClientFactory>();
        return (fabrica.CreateClient(Nombre), fabrica.CreateClient("inventario"), registros);
    }

    private static OpcionesDelClienteDeServicio Rapido() => new()
    {
        Espera = TimeSpan.FromSeconds(1),
        DuracionDelCorte = TimeSpan.FromSeconds(5),
        LlamadasMinimasParaCortar = 5,
    };

    [Fact]
    [Trait("Criterio", "AC-ASI-08")]
    public async Task Enviar_NoLlevaLaCredencialDeServicioNiElTokenDelUsuarioNiCabecerasDeReenvioDeActorODeTrazas()
    {
        var (proveedor, _, _) = Clientes();
        // Aunque la solicitud declare un alcance y el token del usuario, en esta cadena nadie los convierte en cabeceras.
        var solicitud = new HttpRequestMessage(HttpMethod.Post, "eco") { Content = new StringContent("{}") }
            .ConAlcance(AlcanceDeServicio.OperacionDeUsuario)
            .ConTokenDeUsuario("jwt-interno-del-cliente");
        solicitud.Headers.TryAddWithoutValidation("X-Credencial-De-Servicio", "credencial-interna");
        solicitud.Headers.TryAddWithoutValidation("X-Credencial-De-Origen", "credencial-de-origen");
        solicitud.Headers.TryAddWithoutValidation("X-Origen-Reenviado", "203.0.113.7");
        solicitud.Headers.TryAddWithoutValidation("X-Forwarded-For", "203.0.113.7");
        solicitud.Headers.TryAddWithoutValidation("Forwarded", "for=203.0.113.7");
        solicitud.Headers.TryAddWithoutValidation("X-Actor", "cliente-1");
        solicitud.Headers.TryAddWithoutValidation("X-Usuario", "cliente-1");
        solicitud.Headers.TryAddWithoutValidation("X-Rol", "cliente");
        solicitud.Headers.TryAddWithoutValidation("X-Verificacion-De-Persona", "token-de-turnstile");
        solicitud.Headers.TryAddWithoutValidation("x-api-key", "llave-del-proveedor-de-prueba");

        // Dentro de una solicitud de la tienda hay casi siempre una actividad en curso, con su contexto y su baggage.
        using var actividad = new Activity("solicitud-de-la-tienda").SetIdFormat(ActivityIdFormat.W3C).AddBaggage("usuario", "cliente-1").Start();
        var respuesta = await proveedor.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var (_, cabeceras) = Assert.Single(_recibidas);
        Assert.All(
            new[]
            {
                "Authorization", "X-Credencial-De-Servicio", "X-Credencial-De-Origen", "X-Origen-Reenviado", "X-Forwarded-For", "Forwarded", "X-Actor", "X-Usuario", "X-Rol", "X-Verificacion-De-Persona",
                "traceparent", "tracestate", "Request-Id", "Correlation-Context", "baggage",
            },
            c => Assert.False(cabeceras.ContainsKey(c), $"La cabecera {c} llegó al proveedor."));
        Assert.Equal("llave-del-proveedor-de-prueba", cabeceras["x-api-key"]);
        Assert.DoesNotContain(cabeceras.Values, v => v.Contains("jwt-interno-del-cliente", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-08")]
    public async Task Enviar_ConElAuthorizationQuePoneQuienLlama_LoDejaPasar_PorqueEsLaLlaveDelProveedor()
    {
        var (proveedor, _, _) = Clientes();
        var solicitud = new HttpRequestMessage(HttpMethod.Post, "eco") { Content = new StringContent("{}") };
        solicitud.Headers.TryAddWithoutValidation("Authorization", "Bearer llave-del-proveedor-de-prueba");
        solicitud.Headers.TryAddWithoutValidation("X-Credencial-De-Servicio", "credencial-interna");

        await proveedor.SendAsync(solicitud);

        var (_, cabeceras) = Assert.Single(_recibidas);
        Assert.Equal("Bearer llave-del-proveedor-de-prueba", cabeceras["Authorization"]);
        Assert.False(cabeceras.ContainsKey("X-Credencial-De-Servicio"));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-08")]
    public async Task ElClienteEntreServicios_SiLlevaSuCredencialYLasTrazas_LaPruebaDeLasCabecerasEsSensible()
    {
        var (_, servicio, _) = Clientes();
        using var actividad = new Activity("solicitud-de-la-tienda").SetIdFormat(ActivityIdFormat.W3C).Start();

        await servicio.SendAsync(new HttpRequestMessage(HttpMethod.Get, "eco").ConAlcance(AlcanceDeServicio.LecturaDeDisponibilidad));

        var cabeceras = Assert.Single(_recibidas).Cabeceras;
        Assert.True(cabeceras.ContainsKey("X-Credencial-De-Servicio"));
        Assert.True(cabeceras.ContainsKey("traceparent"));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public async Task Enviar_ConUnaRedireccion_NoLaSigue()
    {
        var (proveedor, _, _) = Clientes();

        var respuesta = await proveedor.GetAsync("redirige");

        Assert.Equal(HttpStatusCode.Found, respuesta.StatusCode);
        Assert.Equal(["/redirige"], _recibidas.Select(r => r.Ruta));
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-07")]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Enviar_ConUnaFallaPasajera_NoReintentaNiSiQuienLoRegistraPideReintentos(int reintentos)
    {
        var (proveedor, _, _) = Clientes(Rapido() with { ReintentosMaximos = reintentos });

        var respuesta = await proveedor.GetAsync("falla");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Single(_recibidas);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public async Task Enviar_ConUnaRespuestaQueDeclaraMasDe64KiB_LaRechaza()
    {
        var (proveedor, _, _) = Clientes();

        var error = await Record.ExceptionAsync(() => proveedor.GetAsync("grande-declarada", HttpCompletionOption.ResponseHeadersRead));

        Assert.IsType<RespuestaExternaDemasiadoGrandeException>(error);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public async Task Leer_PorFlujoUnaRespuestaSinLargoDeMasDe64KiB_LaRechaza()
    {
        var (proveedor, _, _) = Clientes();
        using var respuesta = await proveedor.GetAsync("grande-por-flujo", HttpCompletionOption.ResponseHeadersRead);
        await using var flujo = await respuesta.Content.ReadAsStreamAsync();

        var error = await Record.ExceptionAsync(() => flujo.CopyToAsync(Stream.Null));

        Assert.IsType<RespuestaExternaDemasiadoGrandeException>(error);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public async Task Enviar_ConUnaRespuestaSinLargoDeMasDe64KiB_LaRechazaAlCargarla()
    {
        var (proveedor, _, _) = Clientes();

        var error = await Record.ExceptionAsync(() => proveedor.GetAsync("grande-por-flujo"));

        Assert.NotNull(error);
        Assert.True(error is RespuestaExternaDemasiadoGrandeException || error.InnerException is RespuestaExternaDemasiadoGrandeException, error.ToString());
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public async Task Enviar_ConUnaRespuestaDeJusto64KiB_LaEntregaCompleta()
    {
        var (proveedor, _, _) = Clientes();

        var cuerpo = await proveedor.GetByteArrayAsync("justa");

        Assert.Equal(Limite, cuerpo.Length);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public async Task Enviar_ConElProveedorLento_CortaAlVencerElPlazo()
    {
        var (proveedor, _, _) = Clientes();
        var inicio = DateTime.UtcNow;

        var error = await Record.ExceptionAsync(() => proveedor.GetAsync("lenta"));

        // Vencen a la vez el plazo de la resiliencia y el del cliente (los dos valen la misma espera): cualquiera de los dos, nunca otra cancelación.
        Assert.True(EsPlazoVencido(error), error?.ToString());
        Assert.True(DateTime.UtcNow - inicio < TimeSpan.FromSeconds(5));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public async Task Enviar_ConUnCuerpoQueLlegaDespacio_CortaAlVencerElPlazoAunqueLasCabecerasLlegaronATiempo()
    {
        var (proveedor, _, _) = Clientes();
        var inicio = DateTime.UtcNow;

        var error = await Record.ExceptionAsync(() => proveedor.GetAsync("gotea"));

        Assert.True(EsPlazoVencido(error), error?.ToString());
        Assert.True(DateTime.UtcNow - inicio < TimeSpan.FromSeconds(4));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public async Task Enviar_ConMuchasFallasSeguidas_AbreElCortacircuitosYFallaSinLlamar()
    {
        var (proveedor, _, _) = Clientes();
        for (var i = 0; i < 10; i++)
        {
            try
            {
                await proveedor.GetAsync("falla");
            }
            catch (BrokenCircuitException)
            {
                break;
            }
        }

        var llamadas = _recibidas.Count;
        await Assert.ThrowsAsync<BrokenCircuitException>(() => proveedor.GetAsync("falla"));

        Assert.Equal(llamadas, _recibidas.Count);
        Assert.InRange(llamadas, 5, 9);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-17")]
    public async Task Enviar_NoDejaRegistrosDelClienteHttp_YNingunRegistroLlevaElCuerpoNiLaLlave()
    {
        const string Consulta = "consulta-del-cliente-que-no-debe-registrarse";
        const string Llave = "llave-del-proveedor-que-no-debe-registrarse";
        var (proveedor, servicio, registros) = Clientes();

        var enviada = new HttpRequestMessage(HttpMethod.Post, "eco") { Content = new StringContent(Consulta) };
        enviada.Headers.TryAddWithoutValidation("x-api-key", Llave);
        await proveedor.SendAsync(enviada);
        // Una falla y un plazo vencido hacen que la resiliencia anote sus eventos.
        await proveedor.GetAsync("falla");
        var lenta = new HttpRequestMessage(HttpMethod.Post, "lenta") { Content = new StringContent(Consulta) };
        lenta.Headers.TryAddWithoutValidation("x-api-key", Llave);
        await Record.ExceptionAsync(() => proveedor.SendAsync(lenta));
        await servicio.SendAsync(new HttpRequestMessage(HttpMethod.Get, "eco").ConAlcance(AlcanceDeServicio.LecturaDeDisponibilidad));

        Assert.DoesNotContain(registros.Entradas, e => e.Categoria.Contains(Nombre, StringComparison.Ordinal));
        Assert.Contains(registros.Entradas, e => e.Categoria.Contains("inventario", StringComparison.Ordinal));
        Assert.DoesNotContain(registros.Entradas, e => e.Texto.Contains(Consulta, StringComparison.Ordinal) || e.Texto.Contains(Llave, StringComparison.Ordinal));
    }

    private static bool EsPlazoVencido(Exception? error) => error is TimeoutRejectedException or TaskCanceledException { InnerException: TimeoutException };

    private sealed class OrigenFijo : IOrigenDeSolicitud
    {
        public OrigenDeSolicitud Actual => OrigenDeSolicitud.Desconocido;
    }

    private sealed class RegistrosEnMemoria : ILoggerProvider
    {
        public ConcurrentBag<(string Categoria, string Texto)> Entradas { get; } = [];

        public ILogger CreateLogger(string categoryName) => new Registro(categoryName, this);

        public void Dispose()
        {
        }

        private sealed class Registro(string categoria, RegistrosEnMemoria destino) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                destino.Entradas.Add((categoria, $"{formatter(state, exception)} {state} {exception}"));
        }
    }
}
