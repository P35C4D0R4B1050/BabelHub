using BabelHub.Ecommerce.Domain.Plataforma;

namespace BabelHub.Ecommerce.UnitTests.Plataforma;

/// <summary><c>web-busqueda-en-listas</c> T05: cómo se lee y se compara lo que se escribe en una búsqueda (BUS-03, BUS-15, BUS-20), el número corto y la política de las sugerencias.</summary>
public sealed class TextoDeBusquedaTests
{
    private static TextoDeBusqueda Leido(string escrito) => TextoDeBusqueda.Leer(escrito).Texto!;

    [Theory]
    [Trait("Criterio", "AC-BUS-03")]
    [InlineData("conversacion")]
    [InlineData("catedral")]
    [InlineData("  CONVERSACIÓN en la ")]
    [InlineData("Catédral")]
    public void UnTituloSeEncuentraPorUnaParteSinDistinguirMayusculasNiTildes(string escrito)
    {
        Assert.True(Leido(escrito).SeEncuentraEn("Conversación en La Catedral"));
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-03")]
    [InlineData("978612", true)]
    [InlineData("9786120000", true)]
    [InlineData("978-612 00", true)]
    [InlineData("612000", false)]
    [InlineData("catedral", false)]
    public void UnIsbnSeEncuentraPorSuComienzoSinGuionesNiEspacios(string escrito, bool coincide)
    {
        Assert.Equal(coincide, Leido(escrito).EsComienzoDeIsbn("978-612-00-0000-0"));
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-03")]
    [InlineData("a1b2", true)]
    [InlineData("A1B2C3D4E5", true)]
    [InlineData("b2c3", false)]
    [InlineData("a1b2c3d4e5f", false)]
    public void UnNumeroSeEncuentraPorSuComienzoSinDistinguirMayusculas(string escrito, bool coincide)
    {
        Assert.Equal(coincide, Leido(escrito).EsComienzoDeNumero("A1B2C3D4E5"));
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-20")]
    [InlineData("\"")]
    [InlineData("'")]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("*")]
    [InlineData("\\")]
    [InlineData("100% _real_ *ya* 'x' \"y\"")]
    public void CadaCaracterEsLiteral(string escrito)
    {
        var texto = Leido(escrito);

        Assert.Equal(escrito, texto.Valor);
        Assert.True(texto.SeEncuentraEn($"antes {escrito} después"));
        Assert.False(texto.SeEncuentraEn("Conversacion en La Catedral"));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-20")]
    public void LosComodinesDeUnPatronSeEscapan()
    {
        Assert.Equal(@"100\% \_a\_ \\b", TextoDeBusqueda.EscaparComodines(@"100% _a_ \b"));
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-20")]
    [InlineData("a\0b", "a b")]
    [InlineData("a\tb\r\n", "a b")]
    public void LoQueLaBaseNoPuedeGuardarNoRompeLaBusqueda(string escrito, string leido)
    {
        var texto = Leido(escrito);

        Assert.Equal(leido, texto.Valor);
        Assert.False(texto.SeEncuentraEn("Conversación"));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-20")]
    public void UnNoCaracterSeReemplazaSinRomperLaBusqueda()
    {
        var reemplazo = ((char)0xFFFD).ToString();

        foreach (var punto in new[] { 0xFFFE, 0xFFFF, 0xFDD0, 0x1FFFE, 0x10FFFF })
        {
            Assert.Equal("a" + reemplazo + "b", Leido("a" + char.ConvertFromUtf32(punto) + "b").Valor);
        }
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-20")]
    public void UnSustitutoSueltoSeReemplaza_YUnoCompletoSeConserva()
    {
        var suelto = (char)0xD800;
        var completo = char.ConvertFromUtf32(0x1F4DA);

        var reemplazo = ((char)0xFFFD).ToString();

        Assert.Equal("a" + reemplazo + "b", Leido("a" + suelto + "b").Valor);
        Assert.Equal(reemplazo, Leido(((char)0xDC00).ToString()).Valor);
        Assert.Equal(completo, Leido(completo).Valor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    [InlineData("\t\n")]
    public void UnTextoVacioOSoloConEspaciosNoEsUnaBusqueda(string? escrito)
    {
        var lectura = TextoDeBusqueda.Leer(escrito);

        Assert.Null(lectura.Texto);
        Assert.False(lectura.DemasiadoLargo);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    public void MasDeCienCaracteresNoSeBusca_YEnUsuariosCabeUnCorreoDe120()
    {
        var de100 = new string('a', 100);
        var correo = new string('c', 108) + "@ejemplo.com";

        Assert.NotNull(TextoDeBusqueda.Leer($"  {de100}  ").Texto);
        Assert.Equal((null, true), (TextoDeBusqueda.Leer(de100 + "b").Texto, TextoDeBusqueda.Leer(de100 + "b").DemasiadoLargo));
        Assert.True(TextoDeBusqueda.Leer(correo).DemasiadoLargo);
        Assert.Equal(correo, TextoDeBusqueda.Leer(correo, TextoDeBusqueda.MaximoEnUsuarios).Texto!.Valor);
        Assert.True(TextoDeBusqueda.Leer(new string('c', 255), TextoDeBusqueda.MaximoEnUsuarios).DemasiadoLargo);
    }

    [Theory]
    [InlineData("ab", false)]
    [InlineData("  ab  ", false)]
    [InlineData("abc", true)]
    public void LasSugerenciasPidenTresCaracteres(string escrito, bool admite)
    {
        Assert.Equal(admite, Leido(escrito).AdmiteSugerencias);
    }

    [Fact]
    public void ElTextoNuncaSeImprime()
    {
        Assert.DoesNotContain("secreto", Leido("secreto").ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ElNumeroCortoSonLosOchoPrimerosHexadecimalesEnMayusculas_YSeBuscaPorSuComienzo()
    {
        var id = Guid.Parse("a1b2c3d4-e5f6-4000-8000-000000000001");

        Assert.Equal("A1B2C3D4", NumeroCorto.De(id));
        Assert.Equal("a1b2", NumeroCorto.PrefijoDe(Leido("A1b2")));
        Assert.Equal("a1b2c3d4", NumeroCorto.PrefijoDe(Leido("a1b2c3d4")));
        Assert.Null(NumeroCorto.PrefijoDe(Leido("a1b2c3d4e")));
        Assert.Null(NumeroCorto.PrefijoDe(Leido("a1-2")));
        Assert.Null(NumeroCorto.PrefijoDe(Leido("xyz")));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-22")]
    public void LasSugerenciasTienenSuPropioLimiteDe20PorMinuto_PorUsuarioYPorOrigen_ConRespaldoLocal()
    {
        var politicas = new[] { PoliticasDeSeguridad.SugerenciasPorUsuario, PoliticasDeSeguridad.SugerenciasPorOrigen };

        Assert.Equal([("sugerencias-por-usuario", TipoDeSujetoDeLimite.Usuario), ("sugerencias-por-origen", TipoDeSujetoDeLimite.Origen)], politicas.Select(p => (p.Nombre, p.Tipo)));
        Assert.All(politicas, p => Assert.Equal((20, TimeSpan.FromMinutes(1), true), (p.Maximo, p.Ventana, p.RespaldoLocal)));
        Assert.All(politicas, p => Assert.Contains(p, PoliticasDeSeguridad.Generales));
    }
}
