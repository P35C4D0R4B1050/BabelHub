using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BabelHub.IntegrationTests.Web;

/// <summary>
/// La ruta de las sugerencias (web-busqueda-en-listas T16): sin caché, sin renovar ni borrar la sesión, con su propio límite en lugar de los generales y con cada rechazo traducido. El cupo, el acceso y lo que se sugiere son de la
/// Aplicación y se prueban allí.
/// </summary>
public sealed class SugerenciasWebTests
{
    private sealed class SugerenciasFalsas : ISugerenciasDeBusqueda
    {
        public List<ConsultaDeSugerencias> Consultas { get; } = [];

        public Func<ConsultaDeSugerencias, Resultado<IReadOnlyList<Sugerencia>>> Respuesta { get; set; } =
            _ => Resultado<IReadOnlyList<Sugerencia>>.Exito([new Sugerencia(TipoDeSugerencia.Titulo, "Trilce <b>")]);

        public Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(ConsultaDeSugerencias consulta, CancellationToken cancelacion = default)
        {
            Consultas.Add(consulta);
            return Task.FromResult(Respuesta(consulta));
        }
    }

    private sealed class LimitesAnotados : IControlDeLimites
    {
        public List<ClaveDePolitica> Reservas { get; } = [];

        public ResultadoDeLimite? Forzado { get; set; }

        public Task<ResultadoDeLimite> Reservar(ClaveDePolitica politica, string? sujeto = null, string? claveDelLlamador = null, HuellaDeSujeto? huellaDelLlamador = null, ClaveDeIdempotencia? idempotencia = null, CancellationToken cancelacion = default)
        {
            Reservas.Add(politica);
            return Task.FromResult(Forzado ?? ResultadoDeLimite.PermitidoSinContar());
        }

        public Task Liberar(ReservaDeLimite reserva, CancellationToken cancelacion = default) => Task.CompletedTask;

        public Task Completar(ReservaDeLimite reserva, ResultadoMinimo resultado, CancellationToken cancelacion = default) => Task.CompletedTask;

        public Task Fallar(ReservaDeLimite reserva, CancellationToken cancelacion = default) => Task.CompletedTask;
    }

    /// <summary>Una política de textos pendientes que corta antes de la acción, como la real con una ruta sin capacidad declarada.</summary>
    private sealed class PoliticaQueRedirige : IPoliticaDeAccesoPorTextos
    {
        public Task<DecisionDeAcceso> Resolver(SolicitudDeAcceso solicitud, CancellationToken cancelacion = default) =>
            Task.FromResult(new DecisionDeAcceso(TipoDeDecisionDeAcceso.Redirige, TextosPendientes: true));

        public Task<string?> TomarRetorno(string valorDeLaCookie, RolWeb rol, CancellationToken cancelacion = default) => Task.FromResult<string?>(null);
    }

    private static Task<AnfitrionWeb> Iniciar(
        SugerenciasFalsas sugerencias,
        SesionesWebDePrueba sesiones,
        DenegacionesDePrueba? denegaciones = null,
        ILoggerProvider? registroTecnico = null,
        LimitesAnotados? limites = null,
        IPoliticaDeAccesoPorTextos? politica = null,
        IDesafioDelIngreso? desafio = null)
    {
        var registro = denegaciones ?? new DenegacionesDePrueba();
        return AnfitrionConSesion.IniciarCon(
            sesiones,
            new ActorDelFlujo(),
            servicios: s =>
            {
                s.AddSingleton<ISugerenciasDeBusqueda>(sugerencias);
                s.AddSingleton<IDenegacionDeAcceso>(registro);
                s.AgregarRegistroDeDenegaciones();
                s.AgregarLimitesHttp(new OpcionesDeLimitesHttp { SinSesionPorOrigen = PoliticasDeLimite.SolicitudesSinSesionPorOrigen, PorUsuario = PoliticasDeLimite.SolicitudesPorUsuario });
                s.AddSingleton<IControlDeLimites>(limites ?? new LimitesAnotados());
                s.AgregarCupoDeSugerencias();
                if (politica is not null)
                {
                    s.AddSingleton(politica);
                }

                if (desafio is not null)
                {
                    s.AddSingleton(desafio);
                }

                if (registroTecnico is not null)
                {
                    s.AddLogging(r => r.SetMinimumLevel(LogLevel.Trace).AddProvider(registroTecnico));
                }
            },
            antesDeLasRutas: app => app.UsarRegistroDeDenegaciones(),
            despuesDelHandler: app =>
            {
                // El orden del anfitrión real: la sesión, los límites y después la política de textos pendientes.
                app.UsarLimitesGeneralesDelEcommerce();
                if (politica is not null)
                {
                    app.UsarPoliticaDeTextosPendientes();
                }
            });
    }

    private static async Task<HttpResponseMessage> Pedir(AnfitrionWeb anfitrion, string consulta, bool conCookie = true)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/sugerencias" + consulta);
        if (conCookie)
        {
            solicitud.Headers.Add("Cookie", AnfitrionConSesion.Cookie());
        }

        return await anfitrion.Cliente.SendAsync(solicitud);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-26")]
    [Trait("Criterio", "AC-BUS-07")]
    public async Task EntregaSoloElTextoSinCache_ComoConsultaAutomatica()
    {
        var sugerencias = new SugerenciasFalsas();
        var sesiones = new SesionesWebDePrueba().ConSesionValida();
        await using var anfitrion = await Iniciar(sugerencias, sesiones);
        var cuenta = Guid.Parse("0a1b2c3d-0000-0000-0000-000000000001");

        using var respuesta = await Pedir(anfitrion, $"?lista=biblioteca-de-un-cliente&q=tri&cuenta={cuenta:D}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal("application/json", respuesta.Content.Headers.ContentType!.MediaType);
        // El texto viaja como dato: el guion lo pinta como texto, nunca como HTML.
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<b>", cuerpo, StringComparison.Ordinal);
        Assert.Equal("Trilce <b>", System.Text.Json.JsonDocument.Parse(cuerpo).RootElement.GetProperty("sugerencias")[0].GetProperty("texto").GetString());
        Assert.Equal(new ConsultaDeSugerencias("biblioteca-de-un-cliente", "tri", null, cuenta), Assert.Single(sugerencias.Consultas));
        Assert.All(sesiones.Cargas, c => Assert.Equal(OrigenDeLaAccion.ConsultaAutomatica, c.Origen));
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-10")]
    [InlineData(EstadoDeCarga.VencidaPorInactividad)]
    [InlineData(EstadoDeCarga.Cerrada)]
    [InlineData(EstadoDeCarga.CerradaConBorrador)]
    public async Task ConLaSesionVencida_EnUnaListaPrivada_Responde401_SinRedirigirNiBorrarLaCookie_YAnotaUnAccesoDenegado(EstadoDeCarga estado)
    {
        var sugerencias = new SugerenciasFalsas { Respuesta = _ => Resultado<IReadOnlyList<Sugerencia>>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoAutenticado, "no-autenticado")) };
        var denegaciones = new DenegacionesDePrueba();
        await using var anfitrion = await Iniciar(sugerencias, new SesionesWebDePrueba().ConCarga(estado), denegaciones);

        using var respuesta = await Pedir(anfitrion, "?lista=mis-pedidos&q=a2b3");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Null(respuesta.Headers.Location);
        Assert.False(respuesta.Headers.Contains("Set-Cookie"), "no se borra la cookie: la siguiente acción conserva lo escrito (WEB-25)");
        Assert.Equal("sin-sesion", Assert.Single(denegaciones.Registradas).Motivo);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-10")]
    public async Task EnElCatalogoPublico_UnaCookieVencidaSeAtiendeComoVisita_SinBorrarla()
    {
        var sugerencias = new SugerenciasFalsas();
        await using var anfitrion = await Iniciar(sugerencias, new SesionesWebDePrueba().ConCarga(EstadoDeCarga.VencidaPorInactividad));

        using var respuesta = await Pedir(anfitrion, "?lista=catalogo-de-la-tienda&q=tril");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.False(respuesta.Headers.Contains("Set-Cookie"));
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-19")]
    [Trait("Criterio", "AC-BUS-22")]
    [InlineData(CategoriaDeError.Prohibido, HttpStatusCode.Forbidden, null)]
    [InlineData(CategoriaDeError.Validacion, HttpStatusCode.BadRequest, null)]
    [InlineData(CategoriaDeError.Limite, HttpStatusCode.TooManyRequests, "40")]
    [InlineData(CategoriaDeError.NoDisponible, HttpStatusCode.ServiceUnavailable, null)]
    public async Task CadaRechazoDeLaAplicacion_SeResponde_SinSugerenciasNiCache(CategoriaDeError categoria, HttpStatusCode esperado, string? espera)
    {
        var error = categoria == CategoriaDeError.Limite ? RechazosDeBusqueda.LimiteExcedido(40) : new ErrorDeAplicacion(categoria, "rechazo");
        var sugerencias = new SugerenciasFalsas { Respuesta = _ => Resultado<IReadOnlyList<Sugerencia>>.Fallo(error) };
        await using var anfitrion = await Iniciar(sugerencias, new SesionesWebDePrueba().ConSesionValida());

        using var respuesta = await Pedir(anfitrion, "?lista=mis-pedidos&q=a2b3");
        var cuerpo = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal(esperado, respuesta.StatusCode);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("sugerencias\":[", cuerpo, StringComparison.Ordinal);
        Assert.DoesNotContain("a2b3", cuerpo, StringComparison.Ordinal);
        Assert.Equal(espera, respuesta.Headers.TryGetValues("Retry-After", out var valores) ? valores.Single() : null);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-19")]
    [InlineData("?lista=mis-pedidos&q=abc&otro=1")]
    [InlineData("?lista=mis-pedidos&lista=pedidos&q=abc")]
    [InlineData("?lista=biblioteca-de-un-cliente&q=abc&cuenta=no-es-un-id")]
    [Trait("Criterio", "AC-BUS-22")]
    public async Task UnParametroDeMasORepetido_SeRechazaSinBuscar_PeroCuentaParaElCupo(string consulta)
    {
        var sugerencias = new SugerenciasFalsas();
        var limites = new LimitesAnotados();
        await using var anfitrion = await Iniciar(sugerencias, new SesionesWebDePrueba().ConSesionValida(), limites: limites);

        using var respuesta = await Pedir(anfitrion, consulta);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        // El cupo ya está reservado y a la Aplicación no se le pregunta nada.
        Assert.Equal([PoliticasDeLimite.SugerenciasPorUsuario], limites.Reservas);
        Assert.Empty(sugerencias.Consultas);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-22")]
    [InlineData("?lista=mis-pedidos&q=abc")]
    [InlineData("?lista=mis-pedidos&q=abc&otro=1")]
    public async Task ConTextosPendientes_LaPeticionCortadaAntesDeLaAccion_ReservaIgualElCupoPropio(string consulta)
    {
        var sugerencias = new SugerenciasFalsas();
        var limites = new LimitesAnotados();
        await using var anfitrion = await Iniciar(sugerencias, new SesionesWebDePrueba().ConSesionValida(), limites: limites, politica: new PoliticaQueRedirige());

        using var cortada = await Pedir(anfitrion, consulta);
        limites.Forzado = ResultadoDeLimite.Excedido("sugerencias-por-usuario", 42, DateTimeOffset.UnixEpoch);
        using var sobrante = await Pedir(anfitrion, consulta);

        Assert.Equal(HttpStatusCode.Redirect, cortada.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, sobrante.StatusCode);
        Assert.Equal("42", sobrante.Headers.GetValues("Retry-After").Single());
        Assert.Contains("no-store", sobrante.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal([PoliticasDeLimite.SugerenciasPorUsuario, PoliticasDeLimite.SugerenciasPorUsuario], limites.Reservas);
        Assert.Empty(sugerencias.Consultas);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-22")]
    [InlineData("/sugerencias?lista=catalogo-de-la-tienda&q=abc")]
    [InlineData("/Sugerencias?lista=catalogo-de-la-tienda&q=abc")]
    public async Task ConUnPasoDelIngresoPendiente_LaPeticionCortadaAntesDeLaAccion_ReservaElCupoDelOrigen(string ruta)
    {
        var sugerencias = new SugerenciasFalsas();
        var limites = new LimitesAnotados();
        await using var anfitrion = await Iniciar(sugerencias, new SesionesWebDePrueba(), limites: limites, desafio: new DesafioDePrueba());

        async Task<HttpResponseMessage> ConDesafio()
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
            solicitud.Headers.Add("Cookie", $"{CookieDelDesafio.Nombre}=Qw3ErTy5UiOp7AsDf9GhJk1LzXc2VbNm4QwErTyUiOp");
            return await anfitrion.Cliente.SendAsync(solicitud);
        }

        using var cortada = await ConDesafio();
        limites.Forzado = ResultadoDeLimite.Excedido("sugerencias-por-origen", 30, DateTimeOffset.UnixEpoch);
        using var sobrante = await ConDesafio();

        Assert.Equal(HttpStatusCode.Redirect, cortada.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, sobrante.StatusCode);
        Assert.Equal([PoliticasDeLimite.SugerenciasPorOrigen, PoliticasDeLimite.SugerenciasPorOrigen], limites.Reservas);
        Assert.Empty(sugerencias.Consultas);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-22")]
    public async Task ConLaBarraFinal_LaMismaAccionCuentaParaElLimiteGeneralYParaElPropio()
    {
        var limites = new LimitesAnotados();
        await using var anfitrion = await Iniciar(new SugerenciasFalsas(), new SesionesWebDePrueba().ConSesionValida(), limites: limites);

        using var respuesta = await Pedir(anfitrion, "/?lista=mis-pedidos&q=abc");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal([PoliticasDeLimite.SolicitudesPorUsuario, PoliticasDeLimite.SugerenciasPorUsuario], limites.Reservas);
    }

    private sealed class RegistroEnMemoria : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Mensajes { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            Mensajes.Enqueue(state.ToString() ?? string.Empty);
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Mensajes.Enqueue(formatter(state, exception) + exception);

        public void Dispose()
        {
        }
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-23")]
    public async Task LoBuscadoYSugerido_NoLlegaALosRegistrosDeLaAplicacion_TampocoCuandoAlgoFalla()
    {
        var registro = new RegistroEnMemoria();
        var denegaciones = new DenegacionesDePrueba();
        var sugerencias = new SugerenciasFalsas();
        await using var anfitrion = await Iniciar(sugerencias, new SesionesWebDePrueba().ConSesionValida(), denegaciones, registro);

        using var bien = await Pedir(anfitrion, "?lista=mis-pedidos&q=texto-unico-5821");
        sugerencias.Respuesta = _ => Resultado<IReadOnlyList<Sugerencia>>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Prohibido, "rechazo"));
        using var negada = await Pedir(anfitrion, "?lista=pedidos&q=texto-unico-5822");
        sugerencias.Respuesta = _ => throw new InvalidOperationException("falla inesperada");
        using var falla = await Pedir(anfitrion, "?lista=mis-pedidos&q=texto-unico-5823");

        Assert.Equal(HttpStatusCode.InternalServerError, falla.StatusCode);
        Assert.NotEmpty(registro.Mensajes);
        Assert.DoesNotContain(registro.Mensajes, m => m.Contains("texto-unico", StringComparison.Ordinal));
        Assert.DoesNotContain("texto-unico", string.Join(' ', denegaciones.Registradas.Select(r => r.ToString())), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-22")]
    public async Task LasSugerenciasNoCuentanParaLosLimitesGenerales_NiConSesionNiSinElla_YLoDemasSi()
    {
        var limites = new LimitesAnotados();
        var constructor = WebApplication.CreateBuilder();
        constructor.WebHost.UseTestServer();
        constructor.Services.AgregarLimitesHttp(new OpcionesDeLimitesHttp { SinSesionPorOrigen = PoliticasDeLimite.SolicitudesSinSesionPorOrigen, PorUsuario = PoliticasDeLimite.SolicitudesPorUsuario });
        constructor.Services.AddSingleton(new OpcionesDeErrores("ECO"));
        constructor.Services.AddSingleton<IControlDeLimites>(limites);
        var cupo = new CupoAnotado();
        constructor.Services.AddSingleton<ICupoDeSugerencias>(cupo);
        await using var app = constructor.Build();
        app.Use(async (contexto, siguiente) =>
        {
            if (contexto.Request.Headers.ContainsKey("X-Prueba-Usuario"))
            {
                contexto.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "u-1")], "prueba"));
            }

            await siguiente(contexto);
        });
        app.UsarLimitesGeneralesDelEcommerce();
        app.Run(contexto => contexto.Response.WriteAsync("ok"));
        await app.StartAsync();
        var cliente = app.GetTestClient();

        async Task Enviar(HttpMethod metodo, string ruta, bool conUsuario)
        {
            using var solicitud = new HttpRequestMessage(metodo, ruta);
            if (conUsuario)
            {
                solicitud.Headers.Add("X-Prueba-Usuario", "1");
            }

            using var respuesta = await cliente.SendAsync(solicitud);
        }

        await Enviar(HttpMethod.Get, "/sugerencias?lista=catalogo-de-la-tienda&q=abc", conUsuario: false);
        await Enviar(HttpMethod.Get, "/Sugerencias?lista=mis-pedidos&q=abc", conUsuario: true);
        Assert.Empty(limites.Reservas);

        await Enviar(HttpMethod.Get, "/sugerencias/otra", conUsuario: false);
        await Enviar(HttpMethod.Post, "/sugerencias", conUsuario: true);
        await Enviar(HttpMethod.Get, "/catalogo?q=abc", conUsuario: false);
        Assert.Equal(
            [PoliticasDeLimite.SolicitudesSinSesionPorOrigen, PoliticasDeLimite.SolicitudesPorUsuario, PoliticasDeLimite.SolicitudesSinSesionPorOrigen],
            limites.Reservas);
        Assert.Equal(2, cupo.Pedidos);
    }

    private sealed class CupoAnotado : ICupoDeSugerencias
    {
        public int Pedidos { get; private set; }

        public Task<ErrorDeAplicacion?> Reservar(CancellationToken cancelacion = default)
        {
            Pedidos++;
            return Task.FromResult<ErrorDeAplicacion?>(null);
        }
    }
}
