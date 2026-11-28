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

/// <summary>El destino del encargado en la gestión (web-paneles-de-gestion T17; PNL-01, AC-PNL-01): el resumen de su sucursal, con los pasos obligatorios primero.</summary>
public sealed class DestinoDelEncargadoTests
{
    private sealed class ListaFija : IListaDeSucursales
    {
        public Task<ListaDeSucursales?> Obtener(CancellationToken cancelacion = default) =>
            Task.FromResult<ListaDeSucursales?>(new ListaDeSucursales([new("ayacucho", "Ayacucho"), new("lima", "Lima")], true));
    }

    private static async Task<string> Seguir(AnfitrionWeb anfitrion, string ruta)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        solicitud.Headers.Add("Cookie", AnfitrionConSesion.Cookie(HostWeb.Gestion));
        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        return respuesta.Headers.Location!.OriginalString;
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-01")]
    public void AlCompletarElIngreso_ElEncargadoVaASuInicio() =>
        Assert.Equal("/sucursal", CierreDelIngresoWeb.DestinoPorRol(RolWeb.Encargado));

    [Fact]
    [Trait("Criterio", "AC-PNL-01")]
    public async Task DesdeLaRaizDeLaGestion_ElEncargadoLlegaAlResumenDeAyacucho()
    {
        var ayacucho = IdentificadorDeSucursal.DesdeCodigo("ayacucho");
        await using var anfitrion = await AnfitrionConSesion.Iniciar(
            new SesionesWebDePrueba().ConSesionValida(RolWeb.Encargado, ayacucho),
            HostWeb.Gestion,
            servicios: s =>
            {
                s.AddSingleton<IDesafioDelIngreso>(new DesafioDePrueba());
                s.AddSingleton<IListaDeSucursales>(new ListaFija());
            },
            antesDeLasRutas: app => app.MapearElInicioDeLaGestion());

        var inicio = await Seguir(anfitrion, "/");

        Assert.Equal("/sucursal/ayacucho", await Seguir(anfitrion, inicio));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-01")]
    public async Task ConLosTextosLegalesPendientes_PrimeroLosAceptaYLuegoSuInicioLoLlevaAlResumen()
    {
        var sesiones = new SesionesWebDePrueba().ConSesionValida(RolWeb.Encargado, IdentificadorDeSucursal.DesdeCodigo("ayacucho"));
        var estado = new EstadoDeCuentaDePrueba();
        var flujo = new ActorDelFlujo();
        sesiones.LeerActor = () => flujo.Actual;
        await using var anfitrion = await AnfitrionConSesion.IniciarCon(
            sesiones,
            flujo,
            HostWeb.Gestion,
            servicios: s =>
            {
                s.AgregarPoliticaDeTextosPendientes();
                s.AddSingleton<IDenegacionDeAcceso>(new DenegacionesDePrueba());
                s.AddSingleton<IEstadoDeCuentaDeLaWeb>(estado);
                s.AddSingleton<IAceptacionDeTextosEnIdentidad>(new AceptacionDePrueba(estado));
                s.AddSingleton<IAlmacenDeSesionesWeb>(new AlmacenSoloDeRetornos());
                s.AddSingleton<IRegistroDeSeguridadDeLaWeb>(new RegistroDeSeguridadEspiaSeguro());
                s.AddSingleton<IPublicadorDeAlertasTecnicas>(new AlertasEspiaSeguras());
                s.AddSingleton<IReloj>(new RelojDePrueba(EntornoDeSesiones.Inicio));
                s.AddSingleton<IDesafioDelIngreso>(new DesafioDePrueba());
                s.AddSingleton<IListaDeSucursales>(new ListaFija());
            },
            antesDeLasRutas: app => app.MapearElInicioDeLaGestion(),
            despuesDelHandler: app => app.UsarPoliticaDeTextosPendientes());

        Assert.Equal("/textos/aceptar", await Seguir(anfitrion, "/sucursal"));

        estado.Estado = EstadoDeAceptacionDeTextos.Aceptados;
        Assert.Equal("/sucursal/ayacucho", await Seguir(anfitrion, "/sucursal"));
    }
}
