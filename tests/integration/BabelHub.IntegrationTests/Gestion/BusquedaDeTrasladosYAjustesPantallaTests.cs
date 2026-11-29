using System.Net;
using Microsoft.Extensions.DependencyInjection;
using BabelHub.IntegrationTests.Web;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>
/// El buscador de las listas que pasan por el Inventario (<c>web-busqueda-en-listas</c> T19): traslados de la sucursal y de la red e historial de ajustes, y el parámetro que fuerza otra sucursal también en el inventario. La Aplicación es un doble.
/// </summary>
public sealed class BusquedaDeTrasladosYAjustesPantallaTests
{
    private const string DeSucursal = "/sucursal/ayacucho/traslados";
    private const string Ajustes = "/sucursal/ayacucho/ajustes";

    private static readonly SucursalEnPantalla Cusco = new("cusco", "Cusco");

    private static readonly IReadOnlyList<OpcionDeSucursal> Red = [new("lima", "Lima"), new("cusco", "Cusco")];

    private static BloqueDePantalla<PaginaEnPantalla<FilaDeTraslado>> Traslados(int pagina, int total) => Muestras.Con(Muestras.Pagina<FilaDeTraslado>(
        total == 0 ? [] : [MuestrasDeTraslados.Fila(42, EstadoDeTrasladoDeGestion.Solicitado, Cusco, Muestras.Ayacucho)], pagina, total));

    private static BloqueDePantalla<PaginaEnPantalla<FilaDeAjuste>> FilasDeAjustes(int pagina, int total) => Muestras.Con(Muestras.Pagina<FilaDeAjuste>(
        total == 0 ? [] : [new FilaDeAjuste(Guid.NewGuid(), DateTimeOffset.UtcNow, Muestras.Libro("Trilce"), MotivoDeAjusteDeGestion.Merma, new ResponsableEnPantalla(TipoDeResponsable.QuienMira), 9, 7)], pagina, total));

    private static PantallasFalsas Pantallas(int total = 45, EstadoDeLaBusqueda busqueda = EstadoDeLaBusqueda.Completa) => new()
    {
        DeSucursal = c => Resultado<TrasladosDeSucursalEnPantalla>.Exito(new TrasladosDeSucursalEnPantalla(
            Muestras.Ayacucho, Traslados(c.PaginaDeEntrantes, total), Traslados(c.PaginaDeSalientes, total), busqueda)),
        DeLaRed = c => Resultado<TrasladosDeLaRedEnPantalla>.Exito(new TrasladosDeLaRedEnPantalla(Muestras.Con(Red), Traslados(c.Pagina, total), busqueda)),
        Historial = c => Resultado<HistorialDeAjustesEnPantalla>.Exito(new HistorialDeAjustesEnPantalla(Muestras.Ayacucho, false, FilasDeAjustes(c.Pagina, total), busqueda)),
    };

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    public async Task TrasladosDeLaSucursal_BuscaYFiltraALaVez_YLasDosPaginacionesLoConservan()
    {
        var pantallas = Pantallas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, DeSucursal + "?q=+trilce+&estado=solicitado&salientes=2");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(new ConsultaDeTrasladosDeSucursal("ayacucho", EstadoDeTrasladoDeGestion.Solicitado, 1, 2, "trilce"), pantallas.UltimaConsultaDeSucursal);
        Assert.Contains($"<form method=\"get\" action=\"{DeSucursal}\" role=\"search\"", principal, StringComparison.Ordinal);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=traslados-de-la-sucursal&sucursal=ayacucho\"", principal, StringComparison.Ordinal);
        Assert.Contains("value=\"trilce\"", principal, StringComparison.Ordinal);
        Assert.Contains("<option value=\"solicitado\" selected>", principal, StringComparison.Ordinal);
        Assert.Contains("1 aplicado", principal, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 traslados entrantes</p>", principal, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 traslados salientes</p>", principal, StringComparison.Ordinal);
        // Cada paginación conserva texto, filtro y la página de la otra lista.
        Assert.Contains($"href=\"{DeSucursal}?q=trilce&estado=solicitado&salientes=2&entrantes=2\"", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{DeSucursal}?q=trilce&estado=solicitado&salientes=3\"", principal, StringComparison.Ordinal);
        // El formulario no lleva ninguna página: cambiar el texto o un filtro vuelve a la primera.
        Assert.DoesNotContain("name=\"entrantes\"", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"salientes\"", principal, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-01")]
    [InlineData("entrante", SentidoDeTraslado.Entrante, "id=\"entrantes\"", "id=\"salientes\"")]
    [InlineData("saliente", SentidoDeTraslado.Saliente, "id=\"salientes\"", "id=\"entrantes\"")]
    public async Task ElFiltroEntranteOSaliente_LlegaALaAplicacion_YSoloSeMuestraEsaLista(string clave, SentidoDeTraslado sentido, string presente, string ausente)
    {
        var pantallas = Pantallas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, DeSucursal + "?sentido=" + clave);
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(sentido, pantallas.UltimaConsultaDeSucursal!.Sentido);
        Assert.Contains(presente, principal, StringComparison.Ordinal);
        Assert.DoesNotContain(ausente, principal, StringComparison.Ordinal);
        Assert.Contains($"<option value=\"{clave}\" selected>", principal, StringComparison.Ordinal);
    }

    [Trait("Criterio", "AC-BUS-18")]
    [Theory]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    [InlineData(RolWeb.Logistica, "/logistica/traslados")]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/traslados")]
    public async Task TrasladosDeLaRed_BuscaYFiltraALaVez_YLaPaginacionLoConserva(RolWeb rol, string ruta)
    {
        var pantallas = Pantallas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta + "?q=TR-00&origen=lima&destino=cusco");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(new ConsultaDeTrasladosDeLaRed(null, "lima", "cusco", false, 1, "TR-00"), pantallas.UltimaConsultaDeLaRed);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=traslados-de-la-red\"", principal, StringComparison.Ordinal);
        Assert.Contains("2 aplicados", principal, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 traslados</p>", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{ruta}?q=TR-00&origen=lima&destino=cusco&pagina=2\"", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{ruta}?q=TR-00\">Quitar todos los filtros</a>", principal, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    [InlineData(RolWeb.Encargado, "/sucursal/ayacucho/ajustes")]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/sucursales/ayacucho/ajustes")]
    public async Task ElHistorialDeAjustes_BuscaPorTextoYMotivoALaVez_YLaPaginacionLosConserva(RolWeb rol, string ruta)
    {
        var pantallas = Pantallas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta + "?q=trilce&motivo=merma&pagina=2");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(new ConsultaDeAjustesEnPantalla("ayacucho", MotivoDeAjusteDeGestion.Merma, 2, "trilce"), pantallas.UltimaConsultaDeAjustes);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=historial-de-ajustes&sucursal=ayacucho\"", principal, StringComparison.Ordinal);
        Assert.Contains("<option value=\"merma\" selected>", principal, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 ajustes</p>", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{ruta}?q=trilce&motivo=merma\"", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{ruta}?q=trilce&motivo=merma&pagina=3\"", principal, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-06")]
    [InlineData(RolWeb.Encargado, DeSucursal)]
    [InlineData(RolWeb.Logistica, "/logistica/traslados")]
    [InlineData(RolWeb.Encargado, Ajustes)]
    public async Task SinCoincidencias_SeDistingueDeLaListaVacia_YOfreceQuitarLaBusqueda(RolWeb rol, string ruta)
    {
        var pantallas = Pantallas(total: 0, EstadoDeLaBusqueda.SinCoincidencias);
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol);

        var (_, buscada, _) = await AnfitrionDeGestion.Pedir(anfitrion, ruta + "?q=zzz");
        var (_, vacia, _) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);

        Assert.Contains("Sin coincidencias", buscada, StringComparison.Ordinal);
        Assert.Contains("Quitar la búsqueda y los filtros", buscada, StringComparison.Ordinal);
        Assert.Contains($"href=\"{ruta}\"", AnfitrionDeGestion.Principal(buscada), StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", vacia, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-16")]
    [InlineData(RolWeb.Encargado, DeSucursal)]
    [InlineData(RolWeb.Logistica, "/logistica/traslados")]
    [InlineData(RolWeb.Encargado, Ajustes)]
    public async Task ConDemasiadasCoincidencias_SeMuestranLosResultadosYSePideAfinar(RolWeb rol, string ruta)
    {
        var pantallas = Pantallas(busqueda: EstadoDeLaBusqueda.Recortada);
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol);

        var (estado, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, ruta + "?q=a");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("afina la búsqueda", principal, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 ", principal, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-17")]
    [InlineData(RolWeb.Encargado, DeSucursal, "Traslados entrantes: no disponible")]
    [InlineData(RolWeb.Logistica, "/logistica/traslados", "Traslados: no disponible")]
    [InlineData(RolWeb.Encargado, Ajustes, "Historial de ajustes: no disponible")]
    public async Task SinElServicioQueHaceFalta_DiceNoDisponible_YNuncaSinCoincidencias(RolWeb rol, string ruta, string aviso)
    {
        var caidos = BloqueDePantalla<PaginaEnPantalla<FilaDeTraslado>>.NoDisponible();
        var pantallas = new PantallasFalsas
        {
            DeSucursal = _ => Resultado<TrasladosDeSucursalEnPantalla>.Exito(new TrasladosDeSucursalEnPantalla(Muestras.Ayacucho, caidos, caidos, EstadoDeLaBusqueda.NoDisponible)),
            DeLaRed = _ => Resultado<TrasladosDeLaRedEnPantalla>.Exito(new TrasladosDeLaRedEnPantalla(Muestras.Con(Red), caidos, EstadoDeLaBusqueda.NoDisponible)),
            Historial = _ => Resultado<HistorialDeAjustesEnPantalla>.Exito(new HistorialDeAjustesEnPantalla(
                Muestras.Ayacucho, false, BloqueDePantalla<PaginaEnPantalla<FilaDeAjuste>>.NoDisponible(), EstadoDeLaBusqueda.NoDisponible)),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, ruta + "?q=trilce");

        Assert.Contains(aviso, html, StringComparison.Ordinal);
        Assert.Contains("La búsqueda no está disponible ahora", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", html, StringComparison.Ordinal);
        // Reintentar repite la misma búsqueda, no la lista sin criterio.
        Assert.Contains($"href=\"{ruta}?q=trilce\"", AnfitrionDeGestion.Principal(html), StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData(RolWeb.Encargado, DeSucursal + "?estado=valor-rechazado")]
    [InlineData(RolWeb.Encargado, DeSucursal + "?sentido=valor-rechazado")]
    [InlineData(RolWeb.Logistica, "/logistica/traslados?estado=valor-rechazado")]
    [InlineData(RolWeb.Logistica, "/logistica/traslados?demorados=valor-rechazado")]
    [InlineData(RolWeb.Encargado, Ajustes + "?motivo=valor-rechazado")]
    public async Task UnFiltroDesconocido_SeExplicaSinBuscarNiRepetirlo(RolWeb rol, string ruta)
    {
        var pantallas = new PantallasFalsas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Contains("no existe en esta lista", html, StringComparison.Ordinal);
        Assert.Contains("role=\"search\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
        Assert.Empty(pantallas.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-24")]
    [InlineData(RolWeb.Encargado, "/sucursal/ayacucho/inventario")]
    [InlineData(RolWeb.Encargado, Ajustes)]
    [InlineData(RolWeb.Encargado, DeSucursal)]
    [InlineData(RolWeb.Logistica, "/logistica/traslados")]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/rutas")]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/sucursales")]
    public async Task ForzarUnaCuentaEnUnaListaDeGestion_SeRechazaYQuedaUnSoloAccesoDenegado(RolWeb rol, string ruta)
    {
        var denegaciones = new DenegacionesDePrueba();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(Pantallas(), rol, s =>
        {
            s.AddSingleton<IDenegacionDeAcceso>(denegaciones);
            s.AgregarRegistroDeDenegaciones();
        });

        var (estado, _, _) = await AnfitrionDeGestion.Pedir(anfitrion, ruta + "?cuenta=0a1b2c3d-0000-0000-0000-000000000001");

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Equal("recurso-ajeno", Assert.Single(denegaciones.Registradas).Motivo);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    public async Task UnaSucursalQueNoEstaEnLaRed_SeExplicaSinMostrarResultadosNiRepetirla()
    {
        var pantallas = new PantallasFalsas
        {
            DeLaRed = c => Resultado<TrasladosDeLaRedEnPantalla>.Exito(new TrasladosDeLaRedEnPantalla(Muestras.Con(Red), Traslados(c.Pagina, 0), FiltroDesconocido: true)),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, RolWeb.Logistica);

        var (estado, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/logistica/traslados?origen=valor-rechazado");

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Contains("no existe en esta lista", html, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("TR-0042", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData(RolWeb.Encargado, DeSucursal)]
    [InlineData(RolWeb.Logistica, "/logistica/traslados")]
    [InlineData(RolWeb.Encargado, Ajustes)]
    public async Task UnTextoDemasiadoLargo_SeExplicaSinMostrarResultadosNiRepetirlo(RolWeb rol, string ruta)
    {
        var rechazo = RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoLargo);
        var pantallas = new PantallasFalsas
        {
            DeSucursal = _ => Resultado<TrasladosDeSucursalEnPantalla>.Fallo(rechazo),
            DeLaRed = _ => Resultado<TrasladosDeLaRedEnPantalla>.Fallo(rechazo),
            Historial = _ => Resultado<HistorialDeAjustesEnPantalla>.Fallo(rechazo),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol);
        var largo = new string('z', 101);

        var (estado, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, ruta + "?q=" + largo);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Contains("demasiado largo", html, StringComparison.Ordinal);
        Assert.DoesNotContain(largo, html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-24")]
    [InlineData(DeSucursal + "?sucursal=cusco", PantallaDeGestion.TrasladosDeSucursal)]
    [InlineData(DeSucursal + "?sucursal=cusco&estado=otro", PantallaDeGestion.TrasladosDeSucursal)]
    [InlineData(Ajustes + "?sucursal=cusco", PantallaDeGestion.InventarioYAjustes)]
    [InlineData(Ajustes + "?sucursal=cusco&motivo=otro", PantallaDeGestion.InventarioYAjustes)]
    [InlineData("/sucursal/ayacucho/inventario?sucursal=cusco", PantallaDeGestion.InventarioYAjustes)]
    [InlineData("/sucursal/ayacucho/inventario?sucursal=cusco&estado=otro", PantallaDeGestion.InventarioYAjustes)]
    public async Task UnParametroQueFuerzaOtraSucursal_SePreguntaALaAplicacionYNoDaDatos(string ruta, PantallaDeGestion pantalla)
    {
        var pantallas = new PantallasFalsas { SucursalAjena = "cusco" };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("No tienes acceso", html, StringComparison.Ordinal);
        Assert.Equal((pantalla, "cusco", (string?)null), pantallas.Alcances[^1]);
        Assert.Empty(pantallas.Llamadas);
    }
}
