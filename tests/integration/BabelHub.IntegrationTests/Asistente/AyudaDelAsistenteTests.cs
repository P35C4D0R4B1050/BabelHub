using System.Text;
using BabelHub.Ecommerce.Application.Asistente.Interno;
using BabelHub.Ecommerce.Infrastructure.Asistente;

namespace BabelHub.IntegrationTests.Asistente;

/// <summary>
/// La versión de referencia de la ayuda publicada del asistente (D10). <b>Solo se cambia con la aprobación de la persona responsable</b> (T17), junto con el texto de
/// <c>Infrastructure/Asistente/Ayuda/ayuda-del-asistente.md</c>; mientras tanto, cualquier cambio del texto hace fallar la prueba.
/// </summary>
internal static class VersionDeReferenciaDeLaAyuda
{
    /// <summary>Texto de prueba de T13, aún no aprobado (T17 lo reemplaza).</summary>
    public const string Version = "2026-12-16-1db2cd62";
}

public sealed class AyudaDelAsistenteTests
{
    private static AyudaPublicada Leer(string texto) => AyudaEmbebidaDelAsistente.Leer(Encoding.UTF8.GetBytes(texto));

    [Fact]
    [Trait("Criterio", "AC-ASI-21")]
    public void Publicada_TieneLaVersionDeReferenciaFijada()
    {
        Assert.Equal(VersionDeReferenciaDeLaAyuda.Version, new AyudaEmbebidaDelAsistente().Publicada.Version);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-21")]
    public void ElEnsamblado_SoloEmbebeLaAyudaPublicada()
    {
        var recursos = typeof(AyudaEmbebidaDelAsistente).Assembly.GetManifestResourceNames().Where(n => n.Contains("Asistente", StringComparison.OrdinalIgnoreCase)).ToList();

        Assert.Equal(AyudaEmbebidaDelAsistente.NombreDelRecurso, Assert.Single(recursos));
        Assert.DoesNotContain(typeof(AyudaEmbebidaDelAsistente).Assembly.GetManifestResourceNames(), n => n.Contains("borrador", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-20")]
    [Trait("Criterio", "AC-ASI-21")]
    public void Publicada_TieneSeccionesConPantallasDeLaListaYRemiteALosTextosLegales()
    {
        var ayuda = new AyudaEmbebidaDelAsistente().Publicada;

        Assert.All(ayuda.Secciones, s => Assert.NotNull(EnlacesDelAsistente.PorRuta(s.Pantalla)));
        Assert.Contains(ayuda.Secciones, s => s.Pantalla == "/legal/cambios-y-devoluciones");
        Assert.Contains(ayuda.Secciones, s => s.Pantalla == "/legal/privacidad");
        Assert.Contains(ayuda.Secciones, s => s.Id == "devoluciones" && s.Texto.Contains("«Cambios y devoluciones»", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-21")]
    public void Leer_UnTextoBienFormado_ArmaLasSeccionesYLaVersion()
    {
        var ayuda = Leer("# Ayuda\nPublicada: 2026-12-01\n\n## [pagos] Pagos\nPantalla: /carrito\nPagas con tarjeta.\nO con Yape.\n\n## [biblioteca] Biblioteca\nPantalla: /biblioteca\nTus libros.\n");

        Assert.StartsWith("2026-12-01-", ayuda.Version, StringComparison.Ordinal);
        Assert.Equal(19, ayuda.Version.Length);
        Assert.Equal(new[] { "pagos", "biblioteca" }, ayuda.Secciones.Select(s => s.Id));
        Assert.Equal("Pagas con tarjeta.\nO con Yape.", ayuda.Secciones[0].Texto);
        Assert.Equal("/carrito", ayuda.Secciones[0].Pantalla);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-21")]
    public void Leer_UnCambioDeUnCaracter_CambiaLaVersion()
    {
        var a = Leer("# A\nPublicada: 2026-12-01\n## [pagos] Pagos\nPantalla: /carrito\nUno.\n");
        var b = Leer("# A\nPublicada: 2026-12-01\n## [pagos] Pagos\nPantalla: /carrito\nUna.\n");

        Assert.NotEqual(a.Version, b.Version);
    }

    [Theory]
    [InlineData("# A\n## [pagos] Pagos\nPantalla: /carrito\nUno.\n")]
    [InlineData("# A\nPublicada: 2026-13-01\n## [pagos] Pagos\nPantalla: /carrito\nUno.\n")]
    [InlineData("# A\nPublicada: 2026-12-01\n## [pagos] Pagos\nUno.\n")]
    [InlineData("# A\nPublicada: 2026-12-01\n## [pagos] Pagos\nPantalla: /administracion\nUno.\n")]
    [InlineData("# A\nPublicada: 2026-12-01\n## [pagos] Pagos\nPantalla: https://otra.example\nUno.\n")]
    [InlineData("# A\nPublicada: 2026-12-01\n## [Pagos!] Pagos\nPantalla: /carrito\nUno.\n")]
    [InlineData("# A\nPublicada: 2026-12-01\n## [pagos] Pagos\nPantalla: /carrito\n\n## [otra] Otra\nPantalla: /carrito\nDos.\n")]
    [InlineData("# A\nPublicada: 2026-12-01\n## [pagos] Pagos\nPantalla: /carrito\nUno.\n## [pagos] Otra\nPantalla: /carrito\nDos.\n")]
    [InlineData("# A\nPublicada: 2026-12-01\nSin secciones.\n")]
    public void Leer_UnTextoMalFormado_ImpideArrancar(string texto)
    {
        Assert.Throws<FormatException>(() => Leer(texto));
    }
}
