using System.Net;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>La pantalla del resumen de sucursal (web-paneles-de-gestion T18; AC-PNL-04, AC-PNL-06, AC-PNL-23).</summary>
public sealed class ResumenDeSucursalPantallaTests
{
    private static string Cifra(string html, string rotulo)
    {
        var encontrado = Regex.Match(html, $@"<dt[^>]*>\s*{Regex.Escape(rotulo)}\s*</dt>\s*<dd[^>]*>\s*(.*?)\s*</dd>", RegexOptions.Singleline);
        Assert.True(encontrado.Success, $"No está la cifra «{rotulo}».");
        return Regex.Replace(encontrado.Groups[1].Value, "<[^>]+>", string.Empty).Trim();
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-04")]
    public async Task ElResumen_MuestraLosTotalesLasVendidasLosPedidosYLosTraslados()
    {
        var pantallas = new PantallasFalsas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(["resumen:ayacucho"], pantallas.Llamadas);
        Assert.Contains("Resumen · Ayacucho", html, StringComparison.Ordinal);
        Assert.Equal("20", Cifra(html, "Stock físico"));
        Assert.Equal("3", Cifra(html, "Reservado"));
        Assert.Equal("17", Cifra(html, "Vendible"));
        Assert.Equal("5", Cifra(html, "Vendidas en 30 días"));
        Assert.Equal("3", Cifra(html, "Pedidos de recojo por preparar"));
        Assert.Equal("3", Cifra(html, "Traslados por atender"));
        Assert.Contains("No hay alertas", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.DoesNotContain(" style=", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-06")]
    public async Task CadaAlerta_LlevaSuTituloONumeroYUnEnlaceADondeSeAtiende()
    {
        var momento = new DateTimeOffset(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);
        var porAprobar = new AlertaDeTraslado(Guid.NewGuid(), 41, Muestras.Libro("Los ríos profundos"), 3, momento);
        var porDespachar = new AlertaDeTraslado(Guid.NewGuid(), 42, Muestras.Libro("Aves sin nido"), 4, momento);
        var enCamino = new AlertaDeTraslado(Guid.NewGuid(), 43, new LibroEnPantalla(Guid.Parse("0a1b2c3d-0000-0000-0000-000000000001"), null), 1, momento);
        var pantallas = new PantallasFalsas
        {
            Resumen = _ => Resultado<ResumenDeSucursalEnPantalla>.Exito(Muestras.Resumen() with
            {
                PorAprobar = Muestras.Con(Muestras.Grupo(porAprobar)),
                PorDespachar = Muestras.Con(Muestras.Grupo(porDespachar)),
                EnCamino = Muestras.Con(Muestras.Grupo(enCamino)),
                SinVendible = Muestras.Con(Muestras.Grupo(new AlertaDeStock(Muestras.Libro("La ciudad y los perros"), 2, 0))),
                StockBajo = Muestras.Con(new GrupoDeAlertas<AlertaDeStock>([new AlertaDeStock(Muestras.Libro("Matalaché"), 3, 1)], 3)),
            }),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Contains("TR-0041", principal, StringComparison.Ordinal);
        Assert.Contains("TR-0042", principal, StringComparison.Ordinal);
        Assert.Contains("TR-0043", principal, StringComparison.Ordinal);
        Assert.Contains("Título no disponible", principal, StringComparison.Ordinal);
        Assert.Contains("0A1B2C3D", principal, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/ayacucho/traslados?estado=solicitado\"", principal, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/ayacucho/traslados?estado=aprobado\"", principal, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/ayacucho/traslados?estado=en-transito\"", principal, StringComparison.Ordinal);
        Assert.Contains("La ciudad y los perros", principal, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/ayacucho/inventario?estado=sin-stock\"", principal, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/ayacucho/inventario?estado=bajo\"", principal, StringComparison.Ordinal);
        Assert.Contains("Hay 3 más", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("No hay alertas", principal, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConPartesCaidas_SoloEsasDicenNoDisponible_SinCerosNiDecirQueNoHayAlertas()
    {
        var pantallas = new PantallasFalsas
        {
            Resumen = _ => Resultado<ResumenDeSucursalEnPantalla>.Exito(Muestras.Resumen() with
            {
                PedidosPorPreparar = BloqueDePantalla<int>.NoDisponible(),
                StockBajo = BloqueDePantalla<GrupoDeAlertas<AlertaDeStock>>.NoDisponible(),
                SinVendible = BloqueDePantalla<GrupoDeAlertas<AlertaDeStock>>.Limitado(42),
            }),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal("No disponible", Cifra(html, "Pedidos de recojo por preparar"));
        Assert.Equal("20", Cifra(html, "Stock físico"));
        Assert.Contains("Alertas de stock bajo: no disponible", html, StringComparison.Ordinal);
        Assert.Contains("42 segundos", html, StringComparison.Ordinal);
        Assert.DoesNotContain("No hay alertas", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CategoriaDeError.Prohibido, HttpStatusCode.NotFound)]
    [InlineData(CategoriaDeError.NoDisponible, HttpStatusCode.ServiceUnavailable)]
    [Trait("Criterio", "AC-PNL-03")]
    public async Task SinPermisoOSinServicio_NoSeMuestraNingunDato(CategoriaDeError categoria, HttpStatusCode esperado)
    {
        var pantallas = new PantallasFalsas { Resumen = _ => Resultado<ResumenDeSucursalEnPantalla>.Fallo(new ErrorDeAplicacion(categoria, "fuera-de-sucursal")) };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/cusco");

        Assert.Equal(esperado, estado);
        Assert.DoesNotContain("Stock físico", html, StringComparison.Ordinal);
        Assert.Null(respuesta.Headers.Location);
        Assert.Equal(categoria == CategoriaDeError.Prohibido, html.Contains("No tienes acceso", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UnaConsultaConParametrosNoDeclarados_NoLlamaANadie()
    {
        var pantallas = new PantallasFalsas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, _, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho?otro=1");

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Empty(pantallas.Llamadas);
    }
}
