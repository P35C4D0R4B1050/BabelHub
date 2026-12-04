using System.Net;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Web;

/// <summary>T62: la CSP de <c>/checkout/pago</c> con Mercado Pago (PAG-55, D32, AC-PAG-47): orígenes exactos por directiva, estilos en línea solo en esa ruta y nunca <c>unsafe-inline</c> en scripts ni <c>unsafe-eval</c>.</summary>
public sealed class PoliticaDeContenidoDeMercadoPagoTests
{
    private static OpcionesDeContenidoWeb ConMercadoPago() =>
        OpcionesDeContenidoWeb.Leer(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Pagos:Pasarela"] = "mercadopago" }).Build());

    private static Task<AnfitrionWeb> Iniciar(OpcionesDeContenidoWeb opciones) =>
        AnfitrionConSesion.Iniciar(
            new SesionesWebDePrueba(),
            servicios: s => s.AgregarCabecerasDeSeguridad(opciones),
            antesDeLasRutas: app => app.UsarCabecerasDeSeguridad());

    private static string Directiva(string politica, string nombre) =>
        politica.Split("; ").SingleOrDefault(d => d.StartsWith(nombre + " ", StringComparison.Ordinal)) ?? string.Empty;

    private static string[] Orígenes(string directiva) => directiva.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).ToArray();

    [Fact]
    [Trait("Criterio", "AC-PAG-47")]
    public void Con_mercadopago_la_politica_de_la_ruta_del_pago_abre_cada_directiva_con_sus_origenes_exactos()
    {
        var opciones = ConMercadoPago();

        Assert.NotNull(opciones.PorDirectiva);
        Assert.Equal(["https://sdk.mercadopago.com", "https://http2.mlstatic.com"], opciones.PorDirectiva!.Scripts);
        Assert.Equal(["https://secure-fields.mercadopago.com"], opciones.PorDirectiva.Marcos);
        Assert.Contains("https://api.mercadopago.com", opciones.PorDirectiva.Conexiones);
        Assert.Contains("https://api.mercadolibre.com", opciones.PorDirectiva.Conexiones);
        Assert.Contains("https://www.mercadolibre.com", opciones.PorDirectiva.Imagenes);
        Assert.Contains("https://www.mercadolivre.com", opciones.PorDirectiva.Imagenes);
        Assert.True(opciones.PorDirectiva.EstilosEnLinea);

        var todos = opciones.PorDirectiva.Scripts.Concat(opciones.PorDirectiva.Conexiones).Concat(opciones.PorDirectiva.Marcos).Concat(opciones.PorDirectiva.Imagenes);
        Assert.All(todos, origen => Assert.Matches("^https://[a-z0-9.-]+$", origen));
        Assert.DoesNotContain(todos, origen => origen.Contains('*', StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-47")]
    public void Sin_mercadopago_no_hay_origenes_por_directiva()
    {
        Assert.Null(OpcionesDeContenidoWeb.Leer(new ConfigurationBuilder().Build()).PorDirectiva);
        Assert.Null(OpcionesDeContenidoWeb.Leer(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Pagos:Pasarela"] = "simulador" }).Build()).PorDirectiva);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-47")]
    public async Task La_ruta_del_pago_no_envia_la_direccion_a_terceros_y_el_resto_de_la_tienda_conserva_su_politica()
    {
        await using var anfitrion = await Iniciar(ConMercadoPago());

        var pago = await anfitrion.Cliente.GetAsync("/checkout/pago");
        var otra = await anfitrion.Cliente.GetAsync("/contacto");

        Assert.Equal("same-origin", pago.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal("strict-origin-when-cross-origin", otra.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-47")]
    public async Task La_politica_de_una_respuesta_con_mercadopago_sin_la_ruta_del_pago_no_abre_nada_de_la_pasarela()
    {
        await using var anfitrion = await Iniciar(ConMercadoPago());

        var respuesta = await anfitrion.Cliente.GetAsync("/contacto");
        var politica = respuesta.Headers.GetValues("Content-Security-Policy").Single();

        Assert.DoesNotContain("mercadopago", politica, StringComparison.Ordinal);
        Assert.DoesNotContain("mlstatic", politica, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-inline", politica, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-eval", politica, StringComparison.Ordinal);
        Assert.Equal("'self'", string.Join(' ', Orígenes(Directiva(politica, "style-src"))));
    }
}
