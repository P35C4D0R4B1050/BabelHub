using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.UnitTests.Asistente;

public sealed class RedactorDeDatosPersonalesTests
{
    private static readonly RedactorDeDatosPersonales Redactor = new();

    private static string Redactar(string texto)
    {
        Assert.True(Redactor.TryRedactar(texto, out var redactado));
        return redactado;
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-08")]
    [InlineData("escríbeme a ana.perez+libros@correo.com.pe", "escríbeme a [correo]")]
    [InlineData("soy ANA_99@Mail.org, gracias", "soy [correo], gracias")]
    public void Redactar_UnCorreo_LoSustituye(string texto, string esperado) => Assert.Equal(esperado, Redactar(texto));

    [Theory]
    [Trait("Criterio", "AC-ASI-08")]
    [InlineData("llámame al 987654321")]
    [InlineData("llámame al 987 654 321")]
    [InlineData("llámame al 987-654-321")]
    [InlineData("llámame al +51 987 654 321")]
    [InlineData("llámame al +51987654321")]
    [InlineData("llámame al 51987654321")]
    [InlineData("llámame al (01) 234-5678")]
    [InlineData("llámame al 4567890")]
    public void Redactar_UnTelefono_NoDejaSusDigitos(string texto)
    {
        var redactado = Redactar(texto);

        Assert.StartsWith("llámame al [", redactado);
        Assert.DoesNotContain(redactado, char.IsAsciiDigit);
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-08")]
    [InlineData("mi DNI es 45678912", "mi DNI es [documento]")]
    [InlineData("DNI45678912", "DNI[documento]")]
    [InlineData("RUC 20512345678 por favor", "RUC [documento] por favor")]
    [InlineData("carné 123456789", "carné [documento]")]
    public void Redactar_UnDocumento_LoSustituye(string texto, string esperado) => Assert.Equal(esperado, Redactar(texto));

    [Theory]
    [Trait("Criterio", "AC-ASI-08")]
    [InlineData("4111111111111111")]
    [InlineData("4111 1111 1111 1111")]
    [InlineData("5555-5555-5555-4444")]
    [InlineData("3782 822463 10005")]
    public void Redactar_UnaTarjeta_LaSustituye(string tarjeta) => Assert.Equal("pago con [tarjeta] hoy", Redactar($"pago con {tarjeta} hoy"));

    [Theory]
    [Trait("Criterio", "AC-ASI-08")]
    [InlineData("9788437604947")]
    [InlineData("978-84-376-0494-7")]
    [InlineData("978 84 376 0494 7")]
    [InlineData("84-376-0494-X")]
    [InlineData("0306406152")]
    public void Redactar_UnIsbnValido_LoDejaIntacto(string isbn)
    {
        Assert.Equal($"busco el ISBN {isbn}", Redactar($"busco el ISBN {isbn}"));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-08")]
    public void Redactar_UnIsbnSeguidoDeUnTelefono_SoloRedactaElTelefono()
    {
        Assert.Equal("9788437604947 [teléfono]", Redactar("9788437604947 987654321"));
    }

    [Theory]
    [InlineData("historia de 1914-1918")]
    [InlineData("novelas entre 1960 1970")]
    [InlineData("lo publicado el 12-05-2026")]
    [InlineData("lo publicado el 2026-05-12")]
    [InlineData("Fahrenheit 451 y los 100 años de 1984")]
    [InlineData("libros de menos de 120.50 soles")]
    public void Redactar_AniosFechasYCifrasCortas_NoLasToca(string texto) => Assert.Equal(texto, Redactar(texto));

    [Theory]
    [Trait("Criterio", "AC-ASI-08")]
    [InlineData("mi DNI es ４５６７８９１２", "mi DNI es [documento]")]
    [InlineData("mi DNI es 4567​8912", "mi DNI es [documento]")]
    [InlineData("mi DNI es 45‮678912", "mi DNI es [documento]")]
    [InlineData("mi DNI es ٤٥٦٧٨٩١٢", "mi DNI es [documento]")]
    public void Redactar_ConCaracteresQueDisfrazanElDato_LoDetecta(string texto, string esperado) => Assert.Equal(esperado, Redactar(texto));

    [Fact]
    public void Redactar_ConSaltosDeLineaYControles_LosNormaliza()
    {
        Assert.Equal("hola mundo", Redactar("hola\nmundo\u0007"));
    }

    [Fact]
    public void Redactar_ConUnSustitutoSuelto_NoFalla()
    {
        Assert.Equal("ab", Redactar("a\uD800b"));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-08")]
    public void Redactar_CuandoUnaExpresionAgotaSuTiempo_FallaCerrado()
    {
        var impaciente = new RedactorDeDatosPersonales(TimeSpan.FromTicks(1));
        var texto = string.Concat(Enumerable.Repeat(new string('a', 200) + "@", 2000));

        var resuelto = impaciente.TryRedactar(texto, out var redactado);

        Assert.False(resuelto);
        Assert.Equal(string.Empty, redactado);
    }
}
