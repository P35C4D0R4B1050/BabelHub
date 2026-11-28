using System.Net;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.IntegrationTests.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>
/// Lo escrito al vencer la sesión (WEB-25, plan §6) y los centinelas fuera de direcciones y registros (web-paneles-de-gestion T25; AC-PNL-26): qué se conserva de cada formulario, que se recupera solo sobre su recurso y que el contacto de
/// notificación no se conserva nunca.
/// </summary>
public sealed class BorradoresYPrivacidadDeLasPantallasTests
{
    private const string Contacto = "+51999000111";

    private static readonly string Traslado = Guid.Parse("0a1b2c3d-0000-0000-0000-000000000001").ToString("D");

    private static readonly Guid Edicion = Guid.Parse("0a1b2c3d-0000-0000-0000-000000000002");

    private sealed class BorradoresFalsos : IBorradoresDePantalla
    {
        public List<(string Plantilla, IReadOnlyDictionary<string, string> Campos)> Conservados { get; } = [];

        public Dictionary<string, Dictionary<string, string>> PorRecuperar { get; } = new(StringComparer.Ordinal);

        public Task<bool> Conservar(ConservarBorrador entrada, CancellationToken cancelacion = default)
        {
            Conservados.Add((entrada.PlantillaDeRuta, entrada.Campos));
            return Task.FromResult(true);
        }

        public Task<IReadOnlyDictionary<string, string>?> Recuperar(Guid usuarioId, string plantillaDeRuta, CancellationToken cancelacion = default) =>
            Task.FromResult<IReadOnlyDictionary<string, string>?>(PorRecuperar.Remove(plantillaDeRuta, out var campos) ? campos : null);
    }

    private sealed class RegistroEnMemoria : ILoggerProvider, ILogger
    {
        public List<string> Mensajes { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (Mensajes)
            {
                Mensajes.Add(formatter(state, exception) + exception);
            }
        }

        public void Dispose()
        {
        }
    }

    public static TheoryData<string, string, string, string> Formularios() => new()
    {
        { "/sucursal/ayacucho/ajustes/nuevo", "/sucursal/{codigo}/ajustes/nuevo", "recurso,edicion,motivo,cantidad,conteo,nota,envio", "recurso,edicion,motivo,cantidad,conteo,nota,envio" },
        { "/administracion/sucursales/lima/ajustes/nuevo", "/administracion/sucursales/{codigo}/ajustes/nuevo", "recurso,edicion,motivo,cantidad,conteo,nota,envio", "recurso,edicion,motivo,cantidad,conteo,nota,envio" },
        { "/sucursal/ayacucho/traslados/nuevo", "/sucursal/{codigo}/traslados/nuevo", "recurso,edicion,origen,cantidad,motivo", "recurso,edicion,origen,cantidad,motivo" },
        { "/administracion/traslados/nuevo", "/administracion/traslados/nuevo", "recurso,edicion,origen,destino,cantidad,motivo", "recurso,edicion,origen,destino,cantidad,motivo" },
        { $"/sucursal/ayacucho/traslados/{Traslado}/rechazar", "/sucursal/{codigo}/traslados/{id}/{accion}", "recurso,accion,motivo", "recurso,accion,motivo" },
        { $"/logistica/traslados/{Traslado}/guia", "/logistica/traslados/{id}/guia", "recurso,accion,guia", "recurso,guia" },
        { $"/administracion/traslados/{Traslado}/guia", "/administracion/traslados/{id}/{accion}", "recurso,accion,guia", "recurso,accion,guia" },
        { "/administracion/sucursales/nueva", "/administracion/sucursales/nueva", "identificador,nombre,region,contacto", "identificador,nombre,region" },
        { "/administracion/sucursales/editar", "/administracion/sucursales/editar", "recurso,nombre,region,contacto", "recurso,nombre,region" },
        { "/administracion/sucursales/recepcion", "/administracion/sucursales/recepcion", "recurso", "recurso" },
        { "/administracion/rutas", "/administracion/rutas", "origen,destino,dias", "origen,destino,dias" },
    };

    [Theory]
    [Trait("Criterio", "AC-PNL-26")]
    [MemberData(nameof(Formularios))]
    public async Task AlVencerLaSesion_SeConservaSoloLoDeSuPlantilla_NuncaElContacto(string ruta, string plantilla, string enviados, string conservados)
    {
        var borradores = new BorradoresFalsos();
        var pantallas = new PantallasFalsas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(
            pantallas, servicios: s => s.AddSingleton<IBorradoresDePantalla>(borradores), sesiones: new SesionesWebDePrueba().ConCarga(EstadoDeCarga.VencidaPorInactividad));
        using var solicitud = await AnfitrionConSesion.Post(anfitrion, ruta, AnfitrionConSesion.Cookie(HostWeb.Gestion), conToken: false);
        solicitud.Content = new FormUrlEncodedContent(enviados.Split(',').Select(c => new KeyValuePair<string, string>(c, c == "contacto" ? Contacto : "valor-" + c)));

        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);

        Assert.Equal("/ingreso", respuesta.Headers.Location!.OriginalString);
        var guardado = Assert.Single(borradores.Conservados);
        Assert.Equal(plantilla, guardado.Plantilla);
        Assert.Equal(conservados.Split(',').Order(StringComparer.Ordinal), guardado.Campos.Keys.Order(StringComparer.Ordinal));
        Assert.DoesNotContain(Contacto, guardado.Campos.Values);
        Assert.Empty(pantallas.Llamadas);
    }

    private static async Task<string> Recuperando(string plantilla, Dictionary<string, string> campos, string ruta, RolWeb rol, PantallasFalsas pantallas)
    {
        var borradores = new BorradoresFalsos();
        borradores.PorRecuperar[plantilla] = campos;
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol, s => s.AddSingleton<IBorradoresDePantalla>(borradores));
        var (estado, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Empty(borradores.PorRecuperar);
        return html;
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-26")]
    [InlineData("ayacucho", true, true)]
    [InlineData("cusco", true, false)]
    [InlineData("ayacucho", false, false)]
    public async Task ElAjusteRecuperado_VuelveSoloSobreSuSucursalYSuLibro(string recurso, bool mismoLibro, bool vuelve)
    {
        var campos = new Dictionary<string, string>
        {
            ["recurso"] = recurso,
            ["edicion"] = (mismoLibro ? Edicion : Guid.NewGuid()).ToString("D"),
            ["motivo"] = "merma",
            ["nota"] = "nota-recuperada",
            ["envio"] = "envio-recuperado",
        };

        var html = await Recuperando("/sucursal/{codigo}/ajustes/nuevo", campos, $"/sucursal/ayacucho/ajustes/nuevo?edicion={Edicion:D}", RolWeb.Encargado, PantallasFalsas.ConDatos());

        Assert.Equal(vuelve, html.Contains("nota-recuperada", StringComparison.Ordinal));
        Assert.Equal(vuelve, html.Contains("value=\"envio-recuperado\"", StringComparison.Ordinal));
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-26")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ElMotivoRecuperado_VuelveSoloEnSuTraslado(bool mismoTraslado)
    {
        var pantallas = PantallasFalsas.ConDatos();
        var fila = MuestrasDeTraslados.Fila(42, EstadoDeTrasladoDeGestion.Solicitado, Muestras.Ayacucho, Muestras.Lima, acciones: [AccionDeTraslado.Rechazar]);
        pantallas.DeSucursal = _ => Resultado<TrasladosDeSucursalEnPantalla>.Exito(new TrasladosDeSucursalEnPantalla(
            Muestras.Ayacucho, Muestras.Con(Muestras.Pagina<FilaDeTraslado>([])), Muestras.Con(Muestras.Pagina<FilaDeTraslado>([fila]))));
        var campos = new Dictionary<string, string> { ["recurso"] = (mismoTraslado ? fila.TrasladoId : Guid.NewGuid()).ToString("D"), ["accion"] = "rechazar", ["motivo"] = "motivo-recuperado" };

        var html = await Recuperando("/sucursal/{codigo}/traslados/{id}/{accion}", campos, "/sucursal/ayacucho/traslados", RolWeb.Encargado, pantallas);

        Assert.Equal(mismoTraslado, html.Contains("value=\"motivo-recuperado\"", StringComparison.Ordinal));
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-26")]
    [InlineData("lima", true)]
    [InlineData("cusco", false)]
    public async Task LaEdicionRecuperada_VuelveSoloEnSuSucursal_YElContactoEsElGuardado(string recurso, bool vuelve)
    {
        var pantallas = PantallasFalsas.ConDatos();
        pantallas.ParaEditar = c => Resultado<BloqueDePantalla<SucursalParaEditar>>.Exito(Muestras.Con(new SucursalParaEditar(c, "Guardado", "Lima", Contacto)));
        var campos = new Dictionary<string, string> { ["recurso"] = recurso, ["nombre"] = "Nombre recuperado", ["region"] = "Lima" };

        var html = await Recuperando("/administracion/sucursales/editar", campos, "/administracion/sucursales/editar?sucursal=lima", RolWeb.AdministradorCentral, pantallas);

        Assert.Equal(vuelve, html.Contains("value=\"Nombre recuperado\"", StringComparison.Ordinal));
        Assert.Contains($"value=\"{Contacto}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-26")]
    public async Task NiNotasMotivosGuiasNiContacto_LleganADireccionesNiARegistros()
    {
        string[] centinelas = ["nota-centinela-7391", "motivo-centinela-7391", "guia-centinela-7391", Contacto, "encargada-centinela-7391"];
        var registro = new RegistroEnMemoria();
        var pantallas = PantallasFalsas.ConDatos();
        var rechazo = new RechazoEnPantalla(MotivoDeRechazoEnPantalla.Otro, []);
        pantallas.Registro = e => Resultado<ResultadoDeAjusteEnPantalla>.Exito(new ResultadoDeAjusteEnPantalla(EscrituraEnPantalla<AjusteAplicado>.Rechazada(rechazo), e.Envio));
        pantallas.Accion = _ => Resultado<ResultadoDeAccionDeTraslado>.Exito(new ResultadoDeAccionDeTraslado(EscrituraEnPantalla<FilaDeTraslado>.SinConfirmar()));
        pantallas.Solicitud = _ => Resultado<EscrituraEnPantalla<TrasladoSolicitado>>.Exito(EscrituraEnPantalla<TrasladoSolicitado>.Aplicada(new TrasladoSolicitado(Guid.NewGuid(), 9)));
        pantallas.Guardado = _ => Resultado<EscrituraEnPantalla<SucursalGuardada>>.Exito(EscrituraEnPantalla<SucursalGuardada>.Aplicada(new SucursalGuardada("lima")));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, RolWeb.AdministradorCentral, s => s.AddLogging(l => l.AddProvider(registro)));
        var direcciones = new List<string>();
        (string, (string, string)[])[] envios =
        [
            ("/administracion/sucursales/lima/ajustes/nuevo", [("edicion", Edicion.ToString("D")), ("motivo", "merma"), ("cantidad", "1"), ("nota", centinelas[0]), ("envio", "x")]),
            ("/administracion/traslados/nuevo", [("edicion", Edicion.ToString("D")), ("origen", "lima"), ("destino", "cusco"), ("cantidad", "1"), ("motivo", centinelas[1])]),
            ($"/administracion/traslados/{Traslado}/guia", [("guia", centinelas[2])]),
            ("/administracion/sucursales/editar", [("recurso", "lima"), ("nombre", "Lima"), ("region", "Lima"), ("contacto", Contacto)]),
            ("/administracion/sucursales/nueva", [("identificador", "piura"), ("nombre", "Piura"), ("region", "Piura"), ("contacto", Contacto), ("sobra", "1")]),
        ];

        foreach (var (ruta, campos) in envios)
        {
            var (_, _, respuesta) = await AnfitrionDeGestion.Enviar(anfitrion, ruta, campos);
            direcciones.Add(respuesta.Headers.Location?.OriginalString ?? string.Empty);
        }

        Assert.NotEmpty(registro.Mensajes);
        foreach (var centinela in centinelas)
        {
            Assert.DoesNotContain(direcciones, d => d.Contains(centinela, StringComparison.Ordinal));
            Assert.DoesNotContain(registro.Mensajes, m => m.Contains(centinela, StringComparison.Ordinal));
        }
    }
}
