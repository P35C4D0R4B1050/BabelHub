using System.Net;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.IntegrationTests.Pagos;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Web;

/// <summary><c>ecommerce-comprobantes</c> T19: la pantalla pública de verificación, con las cabeceras de seguridad reales y el contrato de Pedidos doblado.</summary>
public sealed class PantallaDeVerificacionDeComprobantesTests
{
    private const string Codigo = "0123456789abcdef0123456789abcdef";

    private static readonly Guid Pedido = Guid.Parse("a1000000-0000-0000-0000-000000000001");
    private static readonly Guid Documento = Guid.Parse("c1000000-0000-0000-0000-000000000001");

    private static Resultado<VerificacionDeDocumento> Vigente(bool delTitular = false) => Resultado<VerificacionDeDocumento>.Exito(new VerificacionDeDocumento(
        ClaseDeDocumento.Boleta, "B001-1", new DateOnly(2026, 11, 28), 85.50m, EstadoDeDocumento.Vigente, delTitular ? new DocumentoDelTitular(Pedido, Documento) : null));

    private static Resultado<VerificacionDeDocumento> Falla(CategoriaDeError categoria) => Resultado<VerificacionDeDocumento>.Fallo(new ErrorDeAplicacion(categoria, "no-encontrado"));

    private static Task<AnfitrionWeb> Iniciar(Func<Resultado<VerificacionDeDocumento>> respuesta, List<string?> codigos, int intentosPermitidos = int.MaxValue)
    {
        var intentos = 0;
        var limites = DobleDeMetodos.Crear<IControlDeLimites>(out var control);
        control.Con(nameof(IControlDeLimites.Reservar), a => Task.FromResult(++intentos <= intentosPermitidos
            ? ResultadoDeLimite.PermitidoSinContar()
            : ResultadoDeLimite.Excedido(((ClaveDePolitica)a[0]!).Valor, 30, new DateTimeOffset(2026, 11, 28, 15, 0, 0, TimeSpan.Zero))));
        var comprobantes = DobleDeMetodos.Crear<IComprobantesDelPedido>(out var doble);
        doble.Con(nameof(IComprobantesDelPedido.Verificar), a =>
        {
            codigos.Add((string?)a[0]);
            return Task.FromResult(respuesta());
        });
        return AnfitrionConSesion.Iniciar(
            new SesionesWebDePrueba(),
            HostWeb.Tienda,
            servicios: s =>
            {
                s.AddSingleton(comprobantes);
                s.AgregarCabecerasDeSeguridad();
                s.AddSingleton(limites);
                s.AgregarLimitesHttp(new OpcionesDeLimitesHttp { SinSesionPorOrigen = PoliticasDeLimite.SolicitudesSinSesionPorOrigen });
            },
            antesDeLasRutas: app =>
            {
                app.UsarCabecerasDeSeguridad();
                app.UsarLimitesGenerales();
            });
    }

    private static async Task<(HttpResponseMessage Respuesta, string Html)> Pedir(AnfitrionWeb anfitrion, string ruta)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        return (respuesta, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
    }

    private static void SinCacheNiReferencia(HttpResponseMessage respuesta)
    {
        Assert.Contains("no-store", respuesta.Headers.CacheControl!.ToString(), StringComparison.Ordinal);
        Assert.Equal("no-referrer", respuesta.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal("noindex", respuesta.Headers.GetValues("X-Robots-Tag").Single());
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-14")]
    [Trait("Criterio", "AC-CPB-10")]
    public async Task UnVisitanteVeSoloLosDatosPublicosConSuLeyenda_SinElCodigoEnLaPagina()
    {
        var codigos = new List<string?>();
        await using var anfitrion = await Iniciar(() => Vigente(), codigos);

        var (respuesta, html) = await Pedir(anfitrion, $"/comprobante/{Codigo}?utm=1");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal([Codigo], codigos);
        foreach (var texto in new[] { "Boleta de venta", "B001-1", "28/11/2026", "Vigente", "Documento de demostración, sin valor tributario" })
        {
            Assert.Contains(texto, html, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Ver el comprobante completo", html, StringComparison.Ordinal);
        Assert.DoesNotContain(Codigo, html, StringComparison.Ordinal);
        // Sin referente, el navegador envía «Origin: null» y el formulario se rechazaría: estas pantallas no pintan ninguno.
        Assert.DoesNotContain("method=\"post\"", html, StringComparison.OrdinalIgnoreCase);
        SinCacheNiReferencia(respuesta);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-15")]
    public async Task ElTitularRecibeElEnlaceAlDocumentoCompleto()
    {
        await using var anfitrion = await Iniciar(() => Vigente(delTitular: true), []);

        var (_, html) = await Pedir(anfitrion, $"/comprobante/{Codigo}");

        Assert.Contains($"href=\"/cuenta/pedidos/{Pedido:D}/comprobantes/{Documento:D}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-16")]
    [Trait("Criterio", "AC-CPB-17")]
    public async Task LoQueNoExisteRespondeIgualSeaComoSeaElCodigo_YUnaCaidaSeDiceSinCache()
    {
        var respuesta = Falla(CategoriaDeError.NoEncontrado);
        await using var anfitrion = await Iniciar(() => respuesta, []);
        var vistos = new List<(HttpStatusCode, bool)>();
        foreach (var ruta in new[] { $"/comprobante/{Codigo}", "/comprobante/xyz", "/comprobante", "/comprobante/a/b/c", "/COMPROBANTE/" + new string('f', 200) })
        {
            var (recibida, html) = await Pedir(anfitrion, ruta);
            vistos.Add((recibida.StatusCode, html.Contains("No encontramos ese comprobante", StringComparison.Ordinal)));
            SinCacheNiReferencia(recibida);
        }

        respuesta = Falla(CategoriaDeError.NoDisponible);
        var (caida, texto) = await Pedir(anfitrion, $"/comprobante/{Codigo}");

        Assert.Equal((HttpStatusCode.NotFound, true), Assert.Single(vistos.Distinct()));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, caida.StatusCode);
        Assert.Contains("No podemos verificar comprobantes ahora", texto, StringComparison.Ordinal);
        SinCacheNiReferencia(caida);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-16")]
    public async Task ElExcesoDeIntentosDeUnVisitanteSeLimita_SinConsultarElDocumento()
    {
        var codigos = new List<string?>();
        await using var anfitrion = await Iniciar(() => Falla(CategoriaDeError.NoEncontrado), codigos, intentosPermitidos: 2);

        await Pedir(anfitrion, "/comprobante/xyz");
        await Pedir(anfitrion, $"/comprobante/{Codigo}");
        var (limitada, _) = await Pedir(anfitrion, $"/comprobante/{Codigo}");

        Assert.Equal(HttpStatusCode.TooManyRequests, limitada.StatusCode);
        Assert.Equal(2, codigos.Count);
        SinCacheNiReferencia(limitada);
    }
}
