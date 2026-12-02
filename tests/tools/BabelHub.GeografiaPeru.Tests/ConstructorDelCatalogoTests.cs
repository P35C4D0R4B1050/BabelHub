using BabelHub.Tools.GeografiaPeru;

namespace BabelHub.GeografiaPeru.Tests;

/// <summary>T74(a): el generador del catálogo geográfico (CAR-51 a CAR-53, CAR-60) une por <c>ubigeo_distrito</c>, no por nombre, y no deja el ubigeo en el resultado.</summary>
public sealed class ConstructorDelCatalogoTests
{
    private const string Departamentos = "\"id\",\"departamento\",\"ubigeo\"\n1,AYACUCHO,\"05\"\n2,LA LIBERTAD,\"13\"\n3,LIMA,\"15\"\n";

    private const string Provincias = "\"id\",\"provincia\",\"ubigeo\",\"departamento_id\"\n1,HUAMANGA,\"0501\",1\n2,HUANTA,\"0502\",1\n3,TRUJILLO,\"1301\",2\n4,LIMA,\"1501\",3\n5,HUARAL,\"1506\",3\n";

    // «SAN JUAN» está repetido en dos provincias (Huanta y Huaral): solo el ubigeo los distingue.
    private const string Distritos =
        "\"id\",\"distrito\",\"ubigeo\",\"provincia_id\",\"departamento_id\"\n1,AYACUCHO,\"050101\",1,1\n2,SAN JUAN BAUTISTA,\"050108\",1,1\n3,HUANTA,\"050201\",2,1\n4,SAN JUAN,\"050210\",2,1\n"
        + "5,TRUJILLO,\"130101\",3,2\n6,LIMA,\"150101\",4,3\n7,SAN JUAN,\"150610\",5,3\n8,SIN CODIGO,\"150611\",5,3\n";

    private const string Postales =
        "codigo_postal;departamento;provincia;distrito;ubigeo_distrito\n05000;Ayacucho;Huamanga;Ayacucho;050101\n05001;Ayacucho;Huamanga;Ayacucho;050101\n05003;Ayacucho;Huamanga;Ayacucho;050101\n"
        + "05100;Ayacucho;Huanta;Huanta;050201\n05110;Ayacucho;Huanta;San Juan;050210\n13001;La Libertad;Trujillo;Trujillo;130101\n15001;Lima;Lima;Lima;150101\n15170;Lima;Huaral;San Juan;150610\n";

    private static CatalogoGenerado Generar() => ConstructorDelCatalogo.Construir(Departamentos, Provincias, Distritos, Postales);

    [Fact]
    [Trait("Criterio", "AC-CAR-43")]
    public void Los_codigos_de_entrega_de_las_regiones_son_el_nombre_sin_tildes_en_minusculas_y_con_guiones()
    {
        Assert.Equal(["ayacucho", "la-libertad", "lima"], Generar().Regiones.Select(r => r.Codigo));
        Assert.Equal("madre-de-dios", ConstructorDelCatalogo.Codigo("MADRE DE DIOS"));
        Assert.Equal("junin", ConstructorDelCatalogo.Codigo("Junín"));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-44")]
    public void Un_nombre_de_distrito_repetido_se_une_por_ubigeo_y_cada_provincia_conserva_sus_codigos()
    {
        var regiones = Generar().Regiones;
        var sanJuanDeHuanta = regiones.Single(r => r.Codigo == "ayacucho").Provincias.Single(p => p.Nombre == "Huanta").Distritos.Single(d => d.Nombre == "San Juan");
        var sanJuanDeHuaral = regiones.Single(r => r.Codigo == "lima").Provincias.Single(p => p.Nombre == "Huaral").Distritos.Single(d => d.Nombre == "San Juan");

        Assert.Equal(["05110"], sanJuanDeHuanta.Codigos);
        Assert.Equal(["15170"], sanJuanDeHuaral.Codigos);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-45")]
    public void Un_distrito_puede_tener_uno_varios_o_ningun_codigo_postal()
    {
        var ayacucho = Generar().Regiones.Single(r => r.Codigo == "ayacucho");
        var huamanga = ayacucho.Provincias.Single(p => p.Nombre == "Huamanga");

        Assert.Equal(["05000", "05001", "05003"], huamanga.Distritos.Single(d => d.Nombre == "Ayacucho").Codigos);
        Assert.Empty(huamanga.Distritos.Single(d => d.Nombre == "San Juan Bautista").Codigos);
        Assert.Equal(["05100"], ayacucho.Provincias.Single(p => p.Nombre == "Huanta").Distritos.Single(d => d.Nombre == "Huanta").Codigos);
    }

    [Fact]
    public void Los_nombres_para_mostrar_son_los_de_la_tabla_postal_y_si_no_el_del_ubigeo_en_formato_titulo()
    {
        var catalogo = Generar();

        Assert.Equal("La Libertad", catalogo.Regiones.Single(r => r.Codigo == "la-libertad").Nombre);
        Assert.Contains(catalogo.Regiones.Single(r => r.Codigo == "lima").Provincias.Single(p => p.Nombre == "Huaral").Distritos, d => d.Nombre == "Sin Codigo");
    }

    [Theory]
    [InlineData("SAN JUAN DE LURIGANCHO", "San Juan de Lurigancho")]
    [InlineData("MADRE DE DIOS", "Madre de Dios")]
    [InlineData("LA LIBERTAD", "La Libertad")]
    public void El_formato_titulo_deja_los_conectores_en_minuscula(string entrada, string esperado) => Assert.Equal(esperado, ConstructorDelCatalogo.Titulo(entrada));

    [Fact]
    [Trait("Criterio", "AC-CAR-52")]
    public void El_json_no_contiene_ningun_ubigeo_y_lleva_las_atribuciones_y_las_huellas()
    {
        var json = ConstructorDelCatalogo.ComoJson(Generar(), new Dictionary<string, string> { ["x.csv"] = "abc" }, "2026-11-01");

        Assert.DoesNotContain("050101", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"ubigeo\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CC BY 4.0", json, StringComparison.Ordinal);
        Assert.Contains("codigopostal.pe", json, StringComparison.Ordinal);
        Assert.Contains("\"x.csv\":\"abc\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void El_informe_cuenta_los_distritos_sin_codigo_y_con_varios()
    {
        var informe = Generar().Informe;

        Assert.Equal((3, 5, 8), (informe.Regiones, informe.Provincias, informe.Distritos));
        Assert.Equal(1, informe.DistritosConVarios);
        Assert.True(informe.DistritosSinCodigo >= 1);
    }
}
