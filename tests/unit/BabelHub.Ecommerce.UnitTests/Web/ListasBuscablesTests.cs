using System.Reflection;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Domain.Plataforma;
using BabelHub.Ecommerce.Domain.Web;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>web-busqueda-en-listas</c> T05: la tabla §5 de la spec como dato (por qué se busca y qué se sugiere en cada lista) y el orden de las sugerencias.</summary>
public sealed class ListasBuscablesTests
{
    private static IReadOnlyList<string> Claves() =>
        [.. typeof(ClavesDeListas).GetFields(BindingFlags.Public | BindingFlags.Static).Where(c => c.IsLiteral).Select(c => (string)c.GetRawConstantValue()!)];

    [Fact]
    public void CadaClavePublicadaEsUnaListaDelCatalogo_YAlReves()
    {
        Assert.Equal(29, ListaBuscable.Todas.Count);
        Assert.Equal(ListaBuscable.Todas.Select(l => l.Clave).Order(StringComparer.Ordinal), Claves().Order(StringComparer.Ordinal));
        Assert.All(Claves(), c => Assert.Matches("^[a-z][a-z-]+$", c));
        Assert.Null(ListaBuscable.De("otra"));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-08")]
    public void CadaListaSugiereSoloLosTiposPorLosQueBusca_NuncaDatosDePersonas()
    {
        IReadOnlyList<CampoDeBusqueda> Sugeridos(string clave) => ListaBuscable.De(clave)!.CamposSugeridos;

        Assert.Equal([CampoDeBusqueda.Titulo], Sugeridos(ClavesDeListas.MiBiblioteca));
        Assert.Equal([CampoDeBusqueda.NumeroDePedido, CampoDeBusqueda.Sucursal], Sugeridos(ClavesDeListas.Envios));
        Assert.Equal([CampoDeBusqueda.Titulo, CampoDeBusqueda.Autor, CampoDeBusqueda.Isbn], Sugeridos(ClavesDeListas.CatalogoDeLaTienda));
        Assert.Equal([CampoDeBusqueda.NumeroDeTraslado, CampoDeBusqueda.Titulo, CampoDeBusqueda.Isbn, CampoDeBusqueda.Sucursal], Sugeridos(ClavesDeListas.TrasladosDeLaRed));
        Assert.Empty(Sugeridos(ClavesDeListas.Usuarios));
        Assert.Empty(Sugeridos(ClavesDeListas.MisHojas));
        Assert.Empty(Sugeridos(ClavesDeListas.Hojas));
        Assert.Empty(Sugeridos(ClavesDeListas.AyudasDeLaBiblioteca));
        Assert.Empty(Sugeridos(ClavesDeListas.MisSolicitudesSobreDatos));
        Assert.Empty(Sugeridos(ClavesDeListas.Alertas));
        // Solo el catálogo de la tienda se ve sin sesión.
        Assert.Equal([ClavesDeListas.CatalogoDeLaTienda], ListaBuscable.Todas.Where(l => l.Publica).Select(l => l.Clave));
        // Solo Usuarios busca por nombre o correo.
        Assert.Equal([ClavesDeListas.Usuarios], ListaBuscable.Todas.Where(l => l.Campos.Contains(CampoDeBusqueda.NombreOCorreo)).Select(l => l.Clave));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-07")]
    public void LasSugerenciasVanPrimeroLasQueEmpiezanPorLoEscrito_SinRepetirYHastaOcho()
    {
        static IReadOnlyList<string> Ordenar(string escrito, IEnumerable<string> candidatas)
        {
            var texto = TextoBuscado.Leer(escrito).Texto!;
            return OrdenDeSugerencias.Ordenar(candidatas, TextoBuscado.Comparar, c => texto.EsComienzoDeTexto(c) || texto.EsComienzoDeIsbn(c));
        }

        var ordenadas = Ordenar("cat", ["La Catedral", "Catálogo", "Educación", "cátedra", "Catálogo", "CATÁLOGO", "9786120000000", "Gato y gata"]);

        Assert.Equal(["Catálogo", "cátedra", "La Catedral", "Educación", "9786120000000", "Gato y gata"], ordenadas);
        Assert.Equal(8, Ordenar("cat", Enumerable.Range(0, 20).Select(i => $"cat {i:00}")).Count);
        Assert.Equal(["9786120000000", "obra 978-61"], Ordenar("978-61", ["obra 978-61", "9786120000000"]));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    public void ElContratoPublicoLeeElTextoComoElDominio_SinImprimirlo()
    {
        var de120 = new string('c', 108) + "@ejemplo.com";

        Assert.True(TextoBuscado.Leer(de120).DemasiadoLargo);
        Assert.Equal(de120, TextoBuscado.Leer(de120, ReglasDeBusqueda.MaximoEnUsuarios).Texto!.Valor);
        Assert.Null(TextoBuscado.Leer("   ").Texto);
        var texto = TextoBuscado.Leer(" A1b2 ").Texto!;
        Assert.Equal(("A1b2", "a1b2", "a1b2", string.Empty, true), (texto.Valor, texto.Comparable, texto.PrefijoDeNumeroCorto, texto.Isbn, texto.AdmiteSugerencias));
        Assert.True(texto.EsComienzoDeNumero("A1B2C3D4E5") && texto.SeEncuentraEn("el a1b2") && !texto.ToString().Contains("a1b2", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("A1B2C3D4", NumerosDeLista.Corto(Guid.Parse("a1b2c3d4-e5f6-4000-8000-000000000001")));
    }

    [Fact]
    public void LasReglasPublicadasSonLasDelDominio()
    {
        Assert.Equal(
            (TextoDeBusqueda.MaximoDeCaracteres, TextoDeBusqueda.MaximoEnUsuarios, TextoDeBusqueda.MinimoParaSugerir, OrdenDeSugerencias.Maximo),
            (ReglasDeBusqueda.MaximoDeCaracteres, ReglasDeBusqueda.MaximoEnUsuarios, ReglasDeBusqueda.MinimoParaSugerir, ReglasDeBusqueda.MaximoDeSugerencias));
        Assert.Equal((PoliticasDeSeguridad.SugerenciasPorUsuario.Nombre, PoliticasDeSeguridad.SugerenciasPorOrigen.Nombre), (PoliticasDeLimite.SugerenciasPorUsuario.Valor, PoliticasDeLimite.SugerenciasPorOrigen.Valor));
    }
}
