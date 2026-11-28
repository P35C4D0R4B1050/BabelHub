using System.Net;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>El inventario de una sucursal en pantalla (web-paneles-de-gestion T19; AC-PNL-07, AC-PNL-08).</summary>
public sealed class InventarioPantallaTests
{
    private static FilaDeInventario Fila(string titulo, int fisico, int reservado, int? vendidas, EstadoDeStockDeGestion estado) =>
        new(Muestras.Libro(titulo), fisico, reservado, fisico - reservado, vendidas, estado);

    private static Resultado<InventarioEnPantalla> Con(EstadoDeLaBusqueda busqueda, BloqueDePantalla<PaginaEnPantalla<FilaDeInventario>> existencias) =>
        Resultado<InventarioEnPantalla>.Exito(new InventarioEnPantalla(Muestras.Ayacucho, busqueda, existencias));

    [Theory]
    [Trait("Criterio", "AC-PNL-07")]
    [InlineData(RolWeb.Encargado, "/sucursal/ayacucho")]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/sucursales/ayacucho")]
    public async Task LaTabla_MuestraLasColumnasElTituloDesconocidoYLaPaginacion(RolWeb rol, string raiz)
    {
        var desconocida = new FilaDeInventario(new LibroEnPantalla(Guid.Parse("0a1b2c3d-0000-0000-0000-000000000001"), null), 4, 0, 4, null, EstadoDeStockDeGestion.Normal);
        var conocida = Fila("Los ríos profundos", 9, 1, 7, EstadoDeStockDeGestion.Bajo);
        var pantallas = new PantallasFalsas
        {
            Inventario = c => Con(EstadoDeLaBusqueda.SinTexto, Muestras.Con(Muestras.Pagina<FilaDeInventario>([conocida, desconocida], c.Pagina, 25))),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, raiz + "/inventario");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        foreach (var columna in new[] { "Título", "Físico", "Reservado", "Vendible", "Vendidas 30 días", "Estado" })
        {
            Assert.Contains($">{columna}</th>", principal, StringComparison.Ordinal);
        }

        Assert.Contains("Los ríos profundos", principal, StringComparison.Ordinal);
        Assert.Contains("ISBN 9786124000015", principal, StringComparison.Ordinal);
        Assert.Contains("Título no disponible", principal, StringComparison.Ordinal);
        Assert.Contains("0A1B2C3D", principal, StringComparison.Ordinal);
        Assert.Contains("Stock bajo", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{raiz}/ajustes/nuevo?edicion={conocida.Libro.EdicionId:D}\"", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{raiz}/ajustes\"", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{raiz}/inventario?pagina=2\"", principal, StringComparison.Ordinal);
        Assert.Contains("25 ediciones", principal, StringComparison.Ordinal);
        Assert.Equal(new ConsultaDeInventarioEnPantalla("ayacucho", null, null, 1), pantallas.UltimaConsultaDeInventario);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-08")]
    public async Task LaBusquedaYElFiltro_LleganJuntos_SeConservanAlPasarDePaginaYSeAvisaQueSeAfine()
    {
        var pantallas = new PantallasFalsas
        {
            Inventario = c => Con(EstadoDeLaBusqueda.Recortada, Muestras.Con(Muestras.Pagina<FilaDeInventario>([Fila("La catedral", 3, 0, 0, EstadoDeStockDeGestion.Bajo)], c.Pagina, 41))),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/inventario?q=La+catedral&estado=bajo&pagina=2");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(new ConsultaDeInventarioEnPantalla("ayacucho", "La catedral", EstadoDeStockDeGestion.Bajo, 2), pantallas.UltimaConsultaDeInventario);
        Assert.Contains("value=\"La catedral\"", principal, StringComparison.Ordinal);
        Assert.Contains("afina la búsqueda", principal, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/ayacucho/inventario?q=La%20catedral&estado=bajo&pagina=3\"", principal, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-08")]
    public async Task UnFiltroVacio_NoFiltra_YSinCoincidenciasLoDice()
    {
        var pantallas = new PantallasFalsas { Inventario = _ => Con(EstadoDeLaBusqueda.SinCoincidencias, Muestras.Con(Muestras.Pagina<FilaDeInventario>([]))) };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/inventario?q=zzz&estado=");

        Assert.Equal(new ConsultaDeInventarioEnPantalla("ayacucho", "zzz", null, 1), pantallas.UltimaConsultaDeInventario);
        Assert.Contains("Sin coincidencias", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConElCatalogoCaido_LaBusquedaNoDiceSinCoincidenciasYNoHayCifras()
    {
        var pantallas = new PantallasFalsas { Inventario = _ => Con(EstadoDeLaBusqueda.NoDisponible, BloqueDePantalla<PaginaEnPantalla<FilaDeInventario>>.NoDisponible()) };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/inventario?q=rios");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("La búsqueda no está disponible", html, StringComparison.Ordinal);
        Assert.Contains("Existencias: no disponible", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    // ---------- El buscador común (web-busqueda-en-listas T15) ----------

    [Fact]
    [Trait("Criterio", "AC-BUS-04")]
    [Trait("Criterio", "AC-BUS-05")]
    public async Task ElEmbudo_DiceCuantosFiltrosHay_YPermiteQuitarlosSinPerderElTexto()
    {
        var pantallas = new PantallasFalsas
        {
            Inventario = c => Con(EstadoDeLaBusqueda.Completa, Muestras.Con(Muestras.Pagina<FilaDeInventario>([Fila("La catedral", 3, 0, 0, EstadoDeStockDeGestion.Bajo)]))),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/inventario?q=catedral&estado=bajo");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Contains("<details class=\"bh-embudo\">", principal, StringComparison.Ordinal);
        Assert.Contains("1 aplicado", principal, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/ayacucho/inventario?q=catedral\">Quitar todos los filtros</a>", principal, StringComparison.Ordinal);
        Assert.Contains("<option value=\"bajo\" selected>", principal, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">1 edición</p>", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"pagina\"", principal, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-09")]
    public async Task SinGuiones_EsUnFormularioNormal_SinControlesDeSugerencias()
    {
        var pantallas = new PantallasFalsas { Inventario = _ => Con(EstadoDeLaBusqueda.SinTexto, Muestras.Con(Muestras.Pagina<FilaDeInventario>([]))) };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/inventario");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Contains("<form method=\"get\" action=\"/sucursal/ayacucho/inventario\" role=\"search\"", principal, StringComparison.Ordinal);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=inventario-de-sucursal&sucursal=ayacucho\"", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("role=\"combobox\"", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("role=\"listbox\"", principal, StringComparison.Ordinal);
        Assert.Contains("ninguno aplicado", principal, StringComparison.Ordinal);
        // La lista sin registros conserva su estado vacío de siempre (AC-BUS-06).
        Assert.DoesNotContain("Sin coincidencias", principal, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-06")]
    public async Task SinCoincidencias_SeDistingueDeLaListaVacia_YOfreceQuitarLaBusquedaYLosFiltros()
    {
        var pantallas = new PantallasFalsas { Inventario = _ => Con(EstadoDeLaBusqueda.SinCoincidencias, Muestras.Con(Muestras.Pagina<FilaDeInventario>([]))) };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/inventario?q=zzz&estado=bajo");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Contains("Sin coincidencias", principal, StringComparison.Ordinal);
        Assert.Contains("Quitar la búsqueda y los filtros", principal, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/ayacucho/inventario\"", principal, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    public async Task UnTextoDemasiadoLargoOUnFiltroDesconocido_SeExplicanSinBuscarNiRepetirElValor()
    {
        var pantallas = new PantallasFalsas
        {
            Inventario = _ => Resultado<InventarioEnPantalla>.Fallo(RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoLargo)),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);
        var largo = new string('z', 101);

        var (estadoDelLargo, htmlDelLargo, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/inventario?q=" + largo);
        pantallas.Llamadas.Clear();
        var (estadoDelFiltro, htmlDelFiltro, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/inventario?estado=rarisimo");

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (estadoDelLargo, estadoDelFiltro));
        Assert.Contains("demasiado largo", htmlDelLargo, StringComparison.Ordinal);
        Assert.DoesNotContain(largo, htmlDelLargo, StringComparison.Ordinal);
        Assert.Contains("no existe en esta lista", htmlDelFiltro, StringComparison.Ordinal);
        Assert.DoesNotContain("rarisimo", htmlDelFiltro, StringComparison.Ordinal);
        Assert.Empty(pantallas.Llamadas);
    }

    [Theory]
    [InlineData("estado=otro")]
    [InlineData("pagina=0")]
    [InlineData("x=1")]
    public async Task UnaConsultaInvalida_NoLlamaANadie(string consulta)
    {
        var pantallas = new PantallasFalsas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, _, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/inventario?" + consulta);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Empty(pantallas.Llamadas);
    }
}
