using System.Net;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Web;

/// <summary>
/// La raíz del host de gestión (O-5, observación del 2026-11-27; WEB-35, AC-WEB-29): antes respondía <c>ECO-NO-ENCONTRADO</c> porque <c>/</c> solo existía en la tienda. Sin sesión lleva al ingreso y con sesión, a lo que usa el rol.
/// </summary>
public sealed class RaizDeLaGestionTests
{
    private sealed class ListaFija(ListaDeSucursales? lista) : BabelHub.Ecommerce.Application.Web.Interno.IListaDeSucursales
    {
        public Task<ListaDeSucursales?> Obtener(CancellationToken cancelacion = default) => Task.FromResult(lista);
    }

    private static async Task<HttpResponseMessage> Pedir(AnfitrionWeb anfitrion, string ruta)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        solicitud.Headers.Add("Cookie", AnfitrionConSesion.Cookie(HostWeb.Gestion));
        return await anfitrion.Cliente.SendAsync(solicitud);
    }

    private static Task<AnfitrionWeb> Iniciar(SesionesWebDePrueba sesiones, BabelHub.Ecommerce.Application.Web.Interno.IListaDeSucursales? lista = null) =>
        AnfitrionConSesion.Iniciar(
            sesiones,
            HostWeb.Gestion,
            servicios: s =>
            {
                s.AddSingleton<IDesafioDelIngreso>(new DesafioDePrueba());
                if (lista is not null)
                {
                    s.AddSingleton(lista);
                }
            },
            antesDeLasRutas: app => app.MapearElInicioDeLaGestion());

    [Fact]
    [Trait("Criterio", "AC-WEB-29")]
    public async Task SinSesion_LaRaizDeLaGestionLlevaAlIngresoSinGuardarseEnCache()
    {
        await using var anfitrion = await Iniciar(new SesionesWebDePrueba());

        using var respuesta = await anfitrion.Cliente.GetAsync("/");

        Assert.Equal(HttpStatusCode.Found, respuesta.StatusCode);
        Assert.Equal("/ingreso", respuesta.Headers.Location!.OriginalString);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.False(respuesta.Headers.Contains("Clear-Site-Data"));
    }

    [Fact]
    [Trait("Criterio", "AC-WEB-29")]
    public async Task ConUnPasoDelIngresoPendiente_LaRaizLlevaAlIngresoQueLoMuestra()
    {
        await using var anfitrion = await Iniciar(new SesionesWebDePrueba());
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/");
        solicitud.Headers.Add("Cookie", $"{CookieDelDesafio.Nombre}={new string('d', 43)}");

        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);

        Assert.Equal("/ingreso", respuesta.Headers.Location!.OriginalString);
    }

    [Fact]
    [Trait("Criterio", "AC-WEB-29")]
    public async Task ConLaSesionVencida_LaRaizLlevaAlIngresoYLimpiaElNavegador()
    {
        await using var anfitrion = await Iniciar(new SesionesWebDePrueba().ConCarga(EstadoDeCarga.VencidaPorInactividad));
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/");
        solicitud.Headers.Add("Cookie", AnfitrionConSesion.Cookie(HostWeb.Gestion));

        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);

        Assert.Equal("/ingreso", respuesta.Headers.Location!.OriginalString);
        Assert.Equal("\"cache\", \"storage\"", respuesta.Headers.GetValues("Clear-Site-Data").Single());
    }

    [Theory]
    [Trait("Criterio", "AC-WEB-29")]
    [InlineData(RolWeb.Encargado, "/sucursal")]
    [InlineData(RolWeb.Logistica, "/logistica/envios")]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/obras")]
    public async Task ConSesion_LaRaizLlevaAlDestinoDelRol(RolWeb rol, string destino)
    {
        await using var anfitrion = await Iniciar(new SesionesWebDePrueba().ConSesionValida(rol, Guid.NewGuid()));
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/");
        solicitud.Headers.Add("Cookie", AnfitrionConSesion.Cookie(HostWeb.Gestion));

        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(destino, respuesta.Headers.Location!.OriginalString);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-WEB-29")]
    [Trait("Criterio", "AC-PNL-01")]
    public async Task ElInicioDelEncargado_LoLlevaAlResumenDeSuSucursal()
    {
        var lima = BabelHub.Ecommerce.Application.Plataforma.IdentificadorDeSucursal.DesdeCodigo("lima");
        await using var anfitrion = await Iniciar(new SesionesWebDePrueba().ConSesionValida(RolWeb.Encargado, lima), new ListaFija(new ListaDeSucursales([new("ayacucho", "Ayacucho"), new("lima", "Lima")], true)));

        using var respuesta = await Pedir(anfitrion, "/sucursal");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal("/sucursal/lima", respuesta.Headers.Location!.OriginalString);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-WEB-29")]
    public async Task SinPoderResolverSuSucursal_ElEncargadoVeNoDisponibleYNuncaUnaRutaSupuesta()
    {
        var cusco = BabelHub.Ecommerce.Application.Plataforma.IdentificadorDeSucursal.DesdeCodigo("cusco");
        await using var desconocida = await Iniciar(new SesionesWebDePrueba().ConSesionValida(RolWeb.Encargado, cusco), new ListaFija(new ListaDeSucursales([new("lima", "Lima")], true)));
        await using var sinLista = await Iniciar(new SesionesWebDePrueba().ConSesionValida(RolWeb.Encargado, cusco), new ListaFija(null));

        using var primera = await Pedir(desconocida, "/sucursal");
        using var segunda = await Pedir(sinLista, "/sucursal");

        Assert.Equal("/no-disponible", primera.Headers.Location!.OriginalString);
        Assert.Equal("/no-disponible", segunda.Headers.Location!.OriginalString);
    }

    [Theory]
    [Trait("Criterio", "AC-WEB-29")]
    [InlineData(RolWeb.Logistica, "/sin-permiso")]
    [InlineData(RolWeb.AdministradorCentral, "/sin-permiso")]
    public async Task ElInicioDeLaSucursalSoloEsDelEncargado(RolWeb rol, string destino)
    {
        await using var anfitrion = await Iniciar(new SesionesWebDePrueba().ConSesionValida(rol, Guid.NewGuid()));

        using var respuesta = await Pedir(anfitrion, "/sucursal");

        Assert.Equal(destino, respuesta.Headers.Location!.OriginalString);
    }

    [Theory]
    [Trait("Criterio", "AC-WEB-29")]
    [InlineData(RolWeb.Cliente)]
    [InlineData(RolWeb.Visitante)]
    public void UnRolQueNoEsDelPersonal_NuncaVuelveALaRaiz(RolWeb rol) => Assert.Equal("/sin-permiso", InicioDeLaGestion.Destino(rol));
}
