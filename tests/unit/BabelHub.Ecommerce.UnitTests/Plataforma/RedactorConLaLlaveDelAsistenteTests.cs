using System.Globalization;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.UnitTests.Plataforma;

/// <summary>
/// La llave del proveedor del asistente nunca llega a un registro (<c>asistente-compra-ia</c> T01, ASI-18, SEG-10): el redactor reconoce su forma (<c>sk-ant-…</c>) aunque nadie la nombre y trata el nombre
/// de su variable como sensible. La llave de prueba se arma en tiempo de ejecución y es ficticia.
/// </summary>
public sealed class RedactorConLaLlaveDelAsistenteTests
{
    private static readonly string LlaveFicticia = "sk-" + "ant-" + "api03-" + new string('Q', 24) + "_" + new string('7', 20) + "-xY";

    [Theory]
    [Trait("Criterio", "AC-ASI-17")]
    [InlineData("el proveedor rechazó la llave {0} por vencida")]
    [InlineData("x-api-key: {0}")]
    [InlineData("{{\"llave\":\"{0}\"}}")]
    [InlineData("Asistente:Credencial:Llave={0}")]
    [InlineData("BABELHUB__Asistente__Credencial__Llave={0}")]
    [InlineData("({0})")]
    public void Redactar_ConLaLlaveDelProveedor_NoConservaNingunaParte(string plantilla)
    {
        var texto = string.Format(CultureInfo.InvariantCulture, plantilla, LlaveFicticia);

        var redactado = RedactorDeDatosProhibidos.Redactar(texto);

        Assert.DoesNotContain("api03-", redactado, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('Q', 24), redactado, StringComparison.Ordinal);
        Assert.Contains(ValorSecreto.Redactado, redactado, StringComparison.Ordinal);
        Assert.True(RedactorDeDatosProhibidos.ContieneDatosProhibidos(texto));
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-17")]
    [InlineData("Asistente:Credencial:Llave")]
    [InlineData("asistente:credencial:llave")]
    [InlineData("BABELHUB__Asistente__Credencial__Llave")]
    [InlineData("x-api-key")]
    public void ElNombreDeLaVariableYDeLaCabeceraDeLaLlave_EsSensible(string nombre)
    {
        Assert.True(RedactorDeDatosProhibidos.EsNombreSensible(nombre));

        var pares = RedactorDeDatosProhibidos.RedactarPares([new(nombre, "valor-que-no-debe-verse")]);

        Assert.Equal(ValorSecreto.Redactado, Assert.Single(pares).Value);
    }

    [Theory]
    [InlineData("La oferta del desk-ant-iguo sigue igual")]
    [InlineData("Recomendación: «El sk» de Ana Pérez")]
    public void Redactar_ConTextoParecidoQueNoEsUnaLlave_NoLoAltera(string texto)
    {
        Assert.Equal(texto, RedactorDeDatosProhibidos.Redactar(texto));
    }
}
