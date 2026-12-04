using BabelHub.Ecommerce.Application.Carrito.Interno;
using BabelHub.Ecommerce.Infrastructure.Carrito;

namespace BabelHub.IntegrationTests.Carrito;

/// <summary>
/// T74(a): el catálogo geográfico real incrustado (CAR-51 a CAR-55, CAR-60): las 25 regiones son exactamente los códigos de entrega que acepta el Inventario, las provincias y los distritos son los del ubigeo, un distrito
/// repetido en dos provincias no se confunde, y hay distritos con uno, con varios y sin código postal. No necesita Docker.
/// </summary>
public sealed class CatalogoGeograficoEmbebidoTests
{
    // La lista literal de los 25 códigos de RegionesDeEntrega del Inventario (el E-commerce no puede referenciarlo, regla 5).
    private static readonly string[] CodigosDelInventario =
    [
        "amazonas", "ancash", "apurimac", "arequipa", "ayacucho", "cajamarca", "callao", "cusco", "huancavelica", "huanuco", "ica", "junin", "la-libertad", "lambayeque",
        "lima", "loreto", "madre-de-dios", "moquegua", "pasco", "piura", "puno", "san-martin", "tacna", "tumbes", "ucayali",
    ];

    private static readonly CatalogoGeograficoEmbebido Catalogo = new();

    [Fact]
    [Trait("Criterio", "AC-CAR-49")]
    public void Las_25_regiones_son_los_codigos_de_entrega_del_inventario()
    {
        var codigos = Catalogo.Regiones().Select(r => r.Codigo).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(CodigosDelInventario.Order(StringComparer.Ordinal), codigos);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-43")]
    public void Hay_196_provincias_y_1892_distritos()
    {
        var provincias = Catalogo.Regiones().SelectMany(r => Catalogo.Provincias(r.Codigo).Select(p => (r.Codigo, p))).ToList();
        var distritos = provincias.Sum(x => Catalogo.Distritos(x.Codigo, x.p).Count);

        Assert.Equal(196, provincias.Count);
        Assert.Equal(1892, distritos);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-44")]
    public void Un_nombre_repetido_en_otra_provincia_no_se_acepta_en_la_equivocada()
    {
        // «Ayacucho» es un distrito de Huamanga y no existe en Huanta ni en Cusco.
        Assert.Equal(("ayacucho", "Huamanga", "Ayacucho"), Catalogo.Resolver("ayacucho", "Huamanga", "Ayacucho") is { } r ? (r.Region, r.Provincia, r.Distrito) : default);
        Assert.Null(Catalogo.Resolver("ayacucho", "Huanta", "Ayacucho").Distrito);
        Assert.Null(Catalogo.Resolver("cusco", "Huamanga", "Ayacucho").Provincia);
        Assert.Null(Catalogo.Resolver("ucayali", "Huamanga", "Ayacucho").Provincia);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-45")]
    public void Ayacucho_de_Huamanga_tiene_varios_codigos_postales()
    {
        var codigos = Catalogo.CodigosPostales("ayacucho", "Huamanga", "Ayacucho");

        Assert.Contains("05000", codigos);
        Assert.Contains("05003", codigos);
        Assert.True(codigos.Count > 1);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-45")]
    public void Hay_distritos_con_un_solo_codigo_y_distritos_sin_ninguno()
    {
        var todos = Catalogo.Regiones().SelectMany(r => Catalogo.Provincias(r.Codigo).SelectMany(p => Catalogo.Distritos(r.Codigo, p).Select(d => Catalogo.CodigosPostales(r.Codigo, p, d)))).ToList();

        Assert.Contains(todos, c => c.Count == 1);
        Assert.Equal(58, todos.Count(c => c.Count == 0));
        Assert.All(todos.SelectMany(c => c), c => Assert.True(c.Length == 5 && c.All(char.IsAsciiDigit)));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-44")]
    public void Resolver_devuelve_los_valores_canonicos_y_nulos_en_el_nivel_que_falla()
    {
        var bien = Catalogo.Resolver("la-libertad", "  trujillo ", "TRUJILLO");
        var mal = Catalogo.Resolver("la-libertad", "Trujillo", "Inexistente");

        Assert.Equal(("la-libertad", "Trujillo", "Trujillo"), (bien.Region, bien.Provincia, bien.Distrito));
        Assert.Equal(("la-libertad", "Trujillo", null), (mal.Region, mal.Provincia, mal.Distrito));
        Assert.Equal(new UbicacionResuelta(null, null, null), Catalogo.Resolver("La-Libertad", "Trujillo", "Trujillo"));
        Assert.Equal(new UbicacionResuelta(null, null, null), Catalogo.Resolver(null, null, null));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-52")]
    public void El_recurso_incrustado_no_contiene_ningun_ubigeo()
    {
        using var flujo = typeof(CatalogoGeograficoEmbebido).Assembly.GetManifestResourceStream(CatalogoGeograficoEmbebido.NombreDelRecurso)!;
        var json = new StreamReader(flujo).ReadToEnd();

        Assert.DoesNotContain("050101", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"ubigeo\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CC BY 4.0", json, StringComparison.Ordinal);
    }
}
