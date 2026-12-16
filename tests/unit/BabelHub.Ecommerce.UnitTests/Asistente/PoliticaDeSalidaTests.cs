using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.UnitTests.Asistente;

public sealed class PoliticaDeSalidaTests
{
    private static readonly PoliticaDeSalida Politica = new();

    [Fact]
    [Trait("Criterio", "AC-ASI-11")]
    public void Aplicar_ConMarcado_LoDejaComoTexto()
    {
        var salida = Politica.Aplicar("<b>Hola</b> <script>alert(1)</script>", [], 0);

        Assert.Equal("<b>Hola</b> <script>alert(1)</script>", salida);
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-11")]
    [InlineData("Mira https://babelhub.pe/catalogo ahora", "Mira … ahora")]
    [InlineData("Mira [la ficha](https://x.example/a) ahora", "Mira [la ficha](…) ahora")]
    [InlineData("Mira www.babelhub.pe ahora", "Mira … ahora")]
    [InlineData("Mira babelhub.pe ahora", "Mira … ahora")]
    [InlineData("Escribe a ayuda@babelhub.pe ahora", "Escribe a … ahora")]
    [InlineData("Escribe a @babelhub ahora", "Escribe a … ahora")]
    public void Aplicar_ConDireccionesWeb_LasOmite(string texto, string esperado)
    {
        Assert.Equal(esperado, Politica.Aplicar(texto, [], 0));
    }

    [Theory]
    [InlineData("Llama al 987 654 321 ya", "Llama al … ya")]
    [InlineData("Código 12.345.678 ya", "Código … ya")]
    [InlineData("Código (01) 234-5678 ya", "Código … ya")]
    public void Aplicar_ConSecuenciasLargasDeDigitosAjenas_LasOmite(string texto, string esperado)
    {
        Assert.Equal(esperado, Politica.Aplicar(texto, [], 0));
    }

    [Fact]
    public void Aplicar_ConSecuenciaLargaQueSaleDeLasFuentes_LaConserva()
    {
        Assert.Equal("El ISBN 9788437604947 está.", Politica.Aplicar("El ISBN 9788437604947 está.", ["ISBN 978-84-376-0494-7"], 0));
    }

    [Fact]
    public void Aplicar_ConCifrasCortas_LasConserva()
    {
        Assert.Equal("Hay 3 en Lima a S/ 45.90.", Politica.Aplicar("Hay 3 en Lima a S/ 45.90.", [], 0));
    }

    [Fact]
    public void Aplicar_ConNegritasDeMarkdown_LasQuita()
    {
        Assert.Equal("Te sugiero «Rayuela».", Politica.Aplicar("Te sugiero **«Rayuela»**.", [], 0));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-13")]
    public void Aplicar_ConMasDeMilQuinientosCaracteresEnTotal_Recorta()
    {
        var salida = Politica.Aplicar(new string('a', 3000), [], 100);

        Assert.Equal(1400, salida.Length);
        Assert.EndsWith("…", salida);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-13")]
    public void Aplicar_AlRecortar_NoPartePares()
    {
        var texto = new string('a', 1398) + "😀😀😀";

        var salida = Politica.Aplicar(texto, [], 100);

        Assert.True(salida.Length <= 1400);
        for (var i = 0; i < salida.Length; i++)
        {
            if (char.IsHighSurrogate(salida[i]))
            {
                Assert.True(i + 1 < salida.Length && char.IsLowSurrogate(salida[i + 1]));
            }
        }
    }

    [Fact]
    public void Aplicar_SinTextoQueQuede_DevuelveVacio()
    {
        Assert.Equal(string.Empty, Politica.Aplicar("   ", [], 0));
    }
}
