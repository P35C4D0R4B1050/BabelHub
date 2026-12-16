using System.Text.Json;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using Dominio = BabelHub.Ecommerce.Domain.Identidad;
using BabelHub.Ecommerce.Infrastructure.Web;

namespace BabelHub.IntegrationTests.Web;

/// <summary>
/// La política de privacidad de la v0.1.8 (T18 de <c>asistente-compra-ia</c>, D15; ASI-29, AC-ASI-29): nombra al proveedor del asistente, su país, la finalidad, los datos que recibe, cuánto los conserva y si
/// los usa para entrenar; declara los avisos por WhatsApp; corrige lo que prometía de los avisos de pago; y, como es una versión nueva, una cuenta que aceptó la anterior debe aceptarla otra vez.
/// </summary>
public sealed class PoliticaDePrivacidadDeLaV018Tests
{
    /// <summary>La versión de la política publicada con la v0.1.7 (nombraba a Mercado Pago); la que la reemplaza debe ser otra.</summary>
    private const string VersionAnterior = "2026-12-04-24859938";

    private static async Task<CuerpoDeTextoLegal> Cuerpo()
    {
        var cuerpo = await new ContenidoDeTextosEmbebido().Obtener(TipoDeTextoLegal.Privacidad);
        Assert.NotNull(cuerpo);
        return cuerpo;
    }

    private static string Seccion(CuerpoDeTextoLegal cuerpo, string titulo) =>
        string.Join('\n', Assert.Single(cuerpo.Secciones, s => s.Titulo.Contains(titulo, StringComparison.Ordinal)).Parrafos);

    private static Dictionary<string, string> Referencia() =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(RaizDelRepositorio.Raiz, "tests", "integration", "BabelHub.IntegrationTests", "Web", "versiones-de-referencia-de-textos.json")))!;

    [Fact]
    [Trait("Criterio", "AC-ASI-29")]
    public async Task La_politica_nombra_al_proveedor_del_asistente_su_pais_la_finalidad_los_datos_la_conservacion_y_si_entrena()
    {
        var asistente = Seccion(await Cuerpo(), "asistente de compra");

        Assert.Contains("Anthropic", asistente, StringComparison.Ordinal);
        Assert.Contains("Estados Unidos", asistente, StringComparison.Ordinal);
        Assert.Contains("Finalidad: solo responder tu pregunta", asistente, StringComparison.Ordinal);
        Assert.Contains("el texto de tu pregunta", asistente, StringComparison.Ordinal);
        Assert.Contains("Nunca le enviamos tu nombre", asistente, StringComparison.Ordinal);
        Assert.Contains("BabelHub no guarda tus preguntas", asistente, StringComparison.Ordinal);
        Assert.Contains("30 días", asistente, StringComparison.Ordinal);
        Assert.Contains("no usa lo que le enviamos ni sus respuestas para entrenar", asistente, StringComparison.Ordinal);
        Assert.Contains("consultadas el 16 de diciembre de 2026", asistente, StringComparison.Ordinal);
        Assert.Contains("no escribas datos personales en tus preguntas", asistente, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-29")]
    public async Task La_politica_declara_las_transferencias_fuera_del_Peru_y_los_avisos_por_WhatsApp_sin_prometer_importe_ni_enlace()
    {
        var cuerpo = await Cuerpo();
        var avisos = Seccion(cuerpo, "avisos por correo y por WhatsApp");
        var proveedores = Seccion(cuerpo, "Proveedores");
        var pago = Seccion(cuerpo, "Mercado Pago");

        Assert.Contains("Meta", avisos, StringComparison.Ordinal);
        Assert.Contains("Nunca lleva importes, enlaces", avisos, StringComparison.Ordinal);
        Assert.Contains("desmarcando la casilla", avisos, StringComparison.Ordinal);
        Assert.Contains("se envían a Anthropic", proveedores, StringComparison.Ordinal);
        Assert.Contains("se envían a WhatsApp", proveedores, StringComparison.Ordinal);
        Assert.Contains("WhatsApp no es un proveedor de BabelHub", proveedores, StringComparison.Ordinal);

        // La versión anterior prometía «el estado, el importe y un enlace a tu pedido» en los avisos de pago, que las plantillas no llevan (D15).
        Assert.DoesNotContain("un enlace a tu pedido", pago, StringComparison.Ordinal);
        Assert.Contains("ni enlaces", pago, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-29")]
    public async Task Cada_seccion_empieza_en_su_propia_linea_y_ningun_parrafo_arrastra_el_titulo_de_otra()
    {
        var cuerpo = await Cuerpo();

        Assert.Equal(13, cuerpo.Secciones.Count);
        Assert.All(cuerpo.Secciones, s => Assert.All(s.Parrafos, p => Assert.DoesNotContain("## ", p, StringComparison.Ordinal)));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-29")]
    public void Una_cuenta_que_acepto_la_politica_anterior_debe_aceptar_la_nueva()
    {
        var referencia = Referencia();
        var nueva = referencia["privacidad"];
        Assert.NotEqual(VersionAnterior, nueva);

        var vigentes = new Dominio.VersionesDeTextos(referencia["terminos"], nueva, referencia["reembolso"]);
        var ahora = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
        var aceptacion = Dominio.AceptacionDeTextos.Restaurar(
            ahora.AddYears(-1),
            [(Dominio.TextoLegal.Terminos, referencia["terminos"], ahora.AddDays(-10)), (Dominio.TextoLegal.Privacidad, VersionAnterior, ahora.AddDays(-10)), (Dominio.TextoLegal.Reembolso, referencia["reembolso"], ahora.AddDays(-10))]);

        Assert.Equal([Dominio.TextoLegal.Privacidad], aceptacion.Pendientes(vigentes));
        Assert.False(aceptacion.PuedeIniciarPagosOHacerCambiosSensibles(vigentes));
        Assert.Equal(Dominio.ResultadoDeAceptacion.VersionNoVigente, aceptacion.Aceptar(vigentes, Dominio.TextoLegal.Privacidad, VersionAnterior, ahora));
        Assert.Equal(Dominio.ResultadoDeAceptacion.Aceptada, aceptacion.Aceptar(vigentes, Dominio.TextoLegal.Privacidad, nueva, ahora));
        Assert.True(aceptacion.EstaAlDia(vigentes));
    }
}
