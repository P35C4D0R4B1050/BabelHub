using System.Net;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Web;

/// <summary>
/// El rechazo por un límite de uso para quien navega (WEB-24; AC-WEB-19; SEG-18): una pantalla en español con el motivo y la espera en lugar del <c>application/problem+json</c>, que siguen recibiendo las integraciones y htmx.
/// </summary>
public sealed class PantallaDeLimiteTests
{
    private const string Navegador = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";

    private static Task<AnfitrionWeb> Iniciar(int espera = 42) =>
        AnfitrionWeb.Iniciar(antesDeLasRutas: app => app.Use((HttpContext contexto, Func<Task> _) =>
            ProblemasHttp.EscribirLimite(
                contexto,
                contexto.RequestServices.GetRequiredService<OpcionesDeErrores>(),
                ResultadoDeLimite.Excedido("solicitudes-sin-sesion-por-origen", espera, new DateTimeOffset(2026, 11, 28, 15, 0, 0, TimeSpan.Zero)))));

    private static async Task<(HttpResponseMessage Respuesta, string Cuerpo)> Pedir(AnfitrionWeb anfitrion, string ruta, string? accept = Navegador, HttpMethod? metodo = null, bool htmx = false, string? cookie = null)
    {
        using var solicitud = new HttpRequestMessage(metodo ?? HttpMethod.Get, new Uri(ruta, UriKind.RelativeOrAbsolute));
        if (accept is not null)
        {
            solicitud.Headers.TryAddWithoutValidation("Accept", accept);
        }

        if (htmx)
        {
            solicitud.Headers.Add("HX-Request", "true");
        }

        if (cookie is not null)
        {
            solicitud.Headers.Add("Cookie", cookie);
        }

        var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        return (respuesta, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
    }

    [Fact]
    [Trait("Criterio", "AC-WEB-19")]
    [Trait("Criterio", "AC-SEG-16")]
    public async Task Quien_navega_ve_una_pantalla_en_espanol_con_el_motivo_la_espera_y_reintentar()
    {
        await using var anfitrion = await Iniciar();

        var (respuesta, html) = await Pedir(anfitrion, "/catalogo?q=datos&pagina=2", cookie: "bh-tema=babelhub-dark");

        Assert.Equal(HttpStatusCode.TooManyRequests, respuesta.StatusCode);
        Assert.Equal("text/html", respuesta.Content.Headers.ContentType!.MediaType);
        Assert.Equal("42", Assert.Single(respuesta.Headers.GetValues("Retry-After")));
        Assert.True(respuesta.Headers.CacheControl!.NoStore);
        Assert.Contains("<html lang=\"es-PE\" data-theme=\"babelhub-dark\">", html, StringComparison.Ordinal);
        Assert.Contains("<h1 class=\"bh-subtitulo mb-4\">Espera un momento</h1>", html, StringComparison.Ordinal);
        Assert.Contains("Estás yendo muy rápido. Vuelve a intentarlo en 42 segundos.", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/catalogo?q=datos&pagina=2\">Reintentar</a>", html, StringComparison.Ordinal);
        Assert.Contains("ECO-LIMITE-EXCEDIDO", html, StringComparison.Ordinal);
        Assert.DoesNotContain("solicitudes-sin-sesion-por-origen", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.Ordinal);
        Assert.DoesNotContain("style=", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-WEB-19")]
    public async Task Un_formulario_enviado_no_se_reintenta_solo_y_explica_como_recuperar_lo_escrito()
    {
        await using var anfitrion = await Iniciar(150);

        var (respuesta, html) = await Pedir(anfitrion, "/carrito/lineas", metodo: HttpMethod.Post);

        Assert.Equal(HttpStatusCode.TooManyRequests, respuesta.StatusCode);
        Assert.Contains("Vuelve a intentarlo en 3 minutos.", html, StringComparison.Ordinal);
        Assert.Contains("vuelve atrás con tu navegador", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Reintentar</a>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/\">Ir al inicio</a>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("application/json", false)]
    [InlineData("*/*", false)]
    [InlineData(null, false)]
    [InlineData(Navegador, true)]
    [Trait("Criterio", "AC-SEG-16")]
    public async Task Una_integracion_o_htmx_siguen_recibiendo_el_problema_en_json(string? accept, bool htmx)
    {
        await using var anfitrion = await Iniciar();

        var (respuesta, cuerpo) = await Pedir(anfitrion, "/catalogo", accept, htmx: htmx);

        Assert.Equal(HttpStatusCode.TooManyRequests, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType!.MediaType);
        Assert.Contains("\"retryAfterSeconds\":42", cuerpo, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://localhost//otro.example/ruta")]
    [InlineData("https://localhost/%2F%2Fotro.example")]
    [InlineData("https://localhost/%5Cotro.example")]
    [Trait("Criterio", "AC-WEB-19")]
    public async Task El_enlace_de_reintento_nunca_sale_del_sitio(string direccion)
    {
        await using var anfitrion = await Iniciar();

        var (_, html) = await Pedir(anfitrion, direccion);

        var destino = System.Text.RegularExpressions.Regex.Match(html, "href=\"([^\"]*)\">Reintentar</a>").Groups[1].Value;
        Assert.StartsWith("/", destino, StringComparison.Ordinal);
        Assert.False(destino.StartsWith("//", StringComparison.Ordinal) || destino.StartsWith("/\\", StringComparison.Ordinal), destino);
    }

    [Fact]
    [Trait("Criterio", "AC-WEB-19")]
    public async Task Lo_escrito_en_la_direccion_sale_codificado()
    {
        await using var anfitrion = await Iniciar();
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/catalogo?q=%22%3E%3Cimg%20src=x%3E");
        solicitud.Headers.TryAddWithoutValidation("Accept", Navegador);

        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);

        Assert.DoesNotContain("<img", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
