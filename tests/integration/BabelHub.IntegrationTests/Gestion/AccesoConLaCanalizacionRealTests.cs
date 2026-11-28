using System.Net;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Web;
using BabelHub.IntegrationTests.Web;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>
/// Las pantallas de gestión con la política de textos pendientes montada, como en el host real: se ejecuta antes que los filtros de MVC. Cada intento sin permiso o sin sesión deja <b>un</b> acceso denegado (web-paneles-de-gestion PNL-03, AUD-05), también
/// con un dato mal escrito, y lo escrito al vencer la sesión se conserva (WEB-25).
/// </summary>
public sealed class AccesoConLaCanalizacionRealTests
{
    private sealed class BorradoresAnotados : IBorradoresDePantalla
    {
        public List<(string Plantilla, IReadOnlyDictionary<string, string> Campos)> Conservados { get; } = [];

        public Task<bool> Conservar(ConservarBorrador entrada, CancellationToken cancelacion = default)
        {
            Conservados.Add((entrada.PlantillaDeRuta, entrada.Campos));
            return Task.FromResult(true);
        }

        public Task<IReadOnlyDictionary<string, string>?> Recuperar(Guid usuarioId, string plantillaDeRuta, CancellationToken cancelacion = default) =>
            Task.FromResult<IReadOnlyDictionary<string, string>?>(null);
    }

    private static Task<AnfitrionWeb> Iniciar(PantallasFalsas pantallas, DenegacionesDePrueba denegaciones, SesionesWebDePrueba sesiones, BorradoresAnotados? borradores = null, Action<IServiceCollection>? mas = null)
    {
        var estado = new EstadoDeCuentaDePrueba { Estado = EstadoDeAceptacionDeTextos.Aceptados };
        var flujo = new ActorDelFlujo();
        sesiones.LeerActor = () => flujo.Actual;
        return AnfitrionConSesion.IniciarCon(
            sesiones,
            flujo,
            HostWeb.Gestion,
            servicios: s =>
            {
                s.AgregarPoliticaDeTextosPendientes();
                s.AddSingleton<IDenegacionDeAcceso>(denegaciones);
                s.AddSingleton<IEstadoDeCuentaDeLaWeb>(estado);
                s.AddSingleton<IAceptacionDeTextosEnIdentidad>(new AceptacionDePrueba(estado));
                s.AddSingleton<IAlmacenDeSesionesWeb>(new AlmacenSoloDeRetornos());
                s.AddSingleton<IRegistroDeSeguridadDeLaWeb>(new RegistroDeSeguridadEspiaSeguro());
                s.AddSingleton<IPublicadorDeAlertasTecnicas>(new AlertasEspiaSeguras());
                s.AddSingleton<IReloj>(new RelojDePrueba(EntornoDeSesiones.Inicio));
                s.AddSingleton<IDesafioDelIngreso>(new DesafioDePrueba());
                if (borradores is not null)
                {
                    s.AddSingleton<IBorradoresDePantalla>(borradores);
                }

                pantallas.Registrar(s);
                mas?.Invoke(s);
            },
            despuesDelHandler: app => app.UsarPoliticaDeTextosPendientes());
    }

    private static SesionesWebDePrueba Encargado() => new SesionesWebDePrueba().ConSesionValida(RolWeb.Encargado, IdentificadorDeSucursal.DesdeCodigo("ayacucho"));

    [Fact]
    [Trait("Criterio", "AC-PNL-03")]
    public async Task ElAccesoFueraDeRol_SePintaEnLaMismaRespuestaYSeAnotaUnaVez()
    {
        var pantallas = new PantallasFalsas();
        var denegaciones = new DenegacionesDePrueba();
        await using var anfitrion = await Iniciar(pantallas, denegaciones, Encargado());

        var (codigo, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, "/administracion/sucursales");

        Assert.Equal(HttpStatusCode.Forbidden, codigo);
        Assert.Null(respuesta.Headers.Location);
        Assert.Contains("No tienes acceso", html, StringComparison.Ordinal);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Single(denegaciones.Registradas);
        Assert.Empty(pantallas.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-02")]
    [InlineData("/sucursal/lima/indicadores")]
    [InlineData("/sucursal/lima/indicadores/descarga?grupo=ventas")]
    public async Task LosIndicadoresDeOtraSucursal_NoSeCalculanYElAccesoSeAnotaUnaVez(string ruta)
    {
        var falsos = new IndicadoresPantallaTests.IndicadoresFalsos();
        var denegaciones = new DenegacionesDePrueba();
        await using var anfitrion = await Iniciar(new PantallasFalsas(), denegaciones, Encargado(), mas: s => s.AddSingleton<IIndicadores>(falsos));

        var (codigo, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);

        Assert.Equal(HttpStatusCode.Forbidden, codigo);
        Assert.Null(respuesta.Content.Headers.ContentDisposition);
        Assert.Contains("No tienes acceso", html, StringComparison.Ordinal);
        Assert.Single(denegaciones.Registradas);
        Assert.Empty(falsos.Consultas);
        Assert.Empty(falsos.Descargas);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-02")]
    public async Task Logistica_NoVeLosIndicadoresDeUnaSucursal()
    {
        var falsos = new IndicadoresPantallaTests.IndicadoresFalsos();
        var denegaciones = new DenegacionesDePrueba();
        var logistica = new SesionesWebDePrueba().ConSesionValida(RolWeb.Logistica);
        await using var anfitrion = await Iniciar(new PantallasFalsas(), denegaciones, logistica, mas: s => s.AddSingleton<IIndicadores>(falsos));

        var (codigo, _, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/indicadores");

        Assert.Equal(HttpStatusCode.Forbidden, codigo);
        Assert.Single(denegaciones.Registradas);
        Assert.Empty(falsos.Consultas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData("/sucursal/ayacucho")]
    [InlineData("/logistica/traslados")]
    [InlineData("/administracion/rutas")]
    [InlineData("/sucursal/ayacucho/indicadores")]
    public async Task UnVisitante_VaAlIngresoYQuedaUnAccesoDenegadoSinSesion(string ruta)
    {
        var pantallas = new PantallasFalsas();
        var denegaciones = new DenegacionesDePrueba();
        await using var anfitrion = await Iniciar(pantallas, denegaciones, new SesionesWebDePrueba());

        var (_, _, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);

        Assert.Equal("/ingreso", respuesta.Headers.Location!.OriginalString);
        Assert.Equal("sin-sesion", Assert.Single(denegaciones.Registradas).Motivo);
        Assert.Empty(pantallas.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-26")]
    public async Task AlVencerLaSesionEnviandoUnAjuste_LoEscritoSeConservaYNadaSeEjecuta()
    {
        var pantallas = new PantallasFalsas();
        var denegaciones = new DenegacionesDePrueba();
        var borradores = new BorradoresAnotados();
        await using var anfitrion = await Iniciar(pantallas, denegaciones, new SesionesWebDePrueba().ConCarga(EstadoDeCarga.VencidaPorInactividad), borradores);
        using var solicitud = await AnfitrionConSesion.Post(anfitrion, "/sucursal/ayacucho/ajustes/nuevo", AnfitrionConSesion.Cookie(HostWeb.Gestion), conToken: false);
        solicitud.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["recurso"] = "ayacucho", ["nota"] = "caja mojada" });

        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);

        Assert.Equal("/ingreso", respuesta.Headers.Location!.OriginalString);
        var guardado = Assert.Single(borradores.Conservados);
        Assert.Equal("/sucursal/{codigo}/ajustes/nuevo", guardado.Plantilla);
        Assert.Equal("caja mojada", guardado.Campos["nota"]);
        Assert.Equal("sin-sesion", Assert.Single(denegaciones.Registradas).Motivo);
        Assert.Empty(pantallas.Llamadas);
    }
}
