using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Catalogo;

/// <summary>
/// <c>web-paneles-de-gestion</c> T11: las ediciones para las pantallas de gestión (PNL-08, PNL-17): solo el personal, comprobado en la Aplicación; búsqueda de impresas por título, autor o ISBN con las dadas de baja, tope de 50 y descripción por
/// identificadores.
/// </summary>
public sealed class EdicionesParaLaGestionTests
{
    private static EdicionesParaLaGestionDeLaAplicacion Caso(EntornoDelCatalogo e, ActorDePrueba actor) =>
        new(new AutorizadorDelCatalogo(actor, e.Denegaciones), new LecturasDelCatalogoEnMemoria(e.Obras));

    public static TheoryData<string> Personal() => ["administracion", "encargado", "logistica"];

    /// <summary>Un ISBN-13 válido y distinto por número (el catálogo no admite repetidos).</summary>
    private static string Isbn(int numero)
    {
        var doce = "978000" + numero.ToString("000000", System.Globalization.CultureInfo.InvariantCulture);
        var suma = doce.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return doce + ((10 - (suma % 10)) % 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static ActorDePrueba Actor(string quien) => quien switch
    {
        "administracion" => ActorDePrueba.DeAdministradorCentral(),
        "encargado" => ActorDePrueba.DeEncargadoDe(Guid.NewGuid()),
        "logistica" => ActorDePrueba.DePersonalDeLogistica(),
        "cliente" => ActorDePrueba.DeCliente(),
        _ => ActorDePrueba.Anonimo(),
    };

    [Theory]
    [Trait("Criterio", "AC-PNL-08")]
    [MemberData(nameof(Personal))]
    public async Task ElPersonalBuscaImpresasPorTituloAutorOIsbn_TambienLasDadasDeBaja(string quien)
    {
        var e = new EntornoDelCatalogo();
        var catedral = await e.ObraRegistrada("La Catedral", e.EdicionImpresa(Isbn(1)), e.EdicionDigital(Isbn(2)));
        var baja = await e.ObraRegistrada("Otra Catedral antigua", e.EdicionImpresa(Isbn(3)));
        await e.ObraRegistrada("Rayuela", e.EdicionImpresa(Isbn(4)));
        Assert.True((await e.DarDeBajaObra().Ejecutar(new DarDeBajaObraEntrada(baja.Id, baja.Version))).EsExito);
        var caso = Caso(e, Actor(quien));
        var impresa = catedral.Ediciones.Single(x => !x.EsDigital);

        var porTitulo = (await caso.Buscar("catedral")).Valor;
        var porIsbn = (await caso.Buscar(impresa.Isbn.TextoIngresado)).Valor;
        var porAutor = (await caso.Buscar(catedral.Autor)).Valor;

        Assert.Equal(["La Catedral", "Otra Catedral antigua"], porTitulo.Ediciones.Select(x => x.Titulo));
        Assert.False(porTitulo.HayMas);
        Assert.Equal([false, true], porTitulo.Ediciones.Select(x => x.DadaDeBaja));
        Assert.All(porTitulo.Ediciones, x => Assert.Equal(FormatoDeEdicion.Impresa, x.Formato));
        Assert.Equal([impresa.Id], porIsbn.Ediciones.Select(x => x.EdicionId));
        Assert.Contains(porAutor.Ediciones, x => x.EdicionId == impresa.Id);
        Assert.Empty(e.Denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-08")]
    public async Task ConMasCoincidenciasQueElTopeSeEntreganLasPrimerasPorTituloYSeAvisa()
    {
        var e = new EntornoDelCatalogo();
        for (var i = 60; i > 0; i--)
        {
            await e.ObraRegistrada($"Atlas {i:00}", e.EdicionImpresa(Isbn(100 + i)));
        }

        var resultado = (await Caso(e, Actor("administracion")).Buscar("atlas")).Valor;
        var tres = (await Caso(e, Actor("administracion")).Buscar("atlas", 3)).Valor;

        Assert.Equal((50, true), (resultado.Ediciones.Count, resultado.HayMas));
        Assert.Equal("Atlas 01", resultado.Ediciones[0].Titulo);
        Assert.Equal(["Atlas 01", "Atlas 02", "Atlas 03"], tres.Ediciones.Select(x => x.Titulo));
        Assert.True(tres.HayMas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-08")]
    public async Task DescribirEntregaCualquierFormatoYOmiteLasQueNoExisten()
    {
        var e = new EntornoDelCatalogo();
        var obra = await e.ObraRegistrada("La Catedral", e.EdicionImpresa(Isbn(1)), e.EdicionDigital(Isbn(2)));
        var caso = Caso(e, Actor("encargado"));

        var descritas = await caso.Describir([.. obra.Ediciones.Select(x => x.Id), Guid.NewGuid()]);
        var ninguna = await caso.Describir([]);

        Assert.Equal(obra.Ediciones.Select(x => x.Id).Order(), descritas.Valor.Select(x => x.EdicionId).Order());
        Assert.All(descritas.Valor, x => Assert.Equal(("La Catedral", obra.Autor, false), (x.Titulo, x.Autor, x.DadaDeBaja)));
        Assert.Empty(ninguna.Valor);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-08")]
    [InlineData("cliente", CategoriaDeError.Prohibido)]
    [InlineData("visitante", CategoriaDeError.NoAutenticado)]
    public async Task QuienNoEsPersonalNoBuscaNiDescribe_ConUnEventoPorIntento(string quien, CategoriaDeError categoria)
    {
        var e = new EntornoDelCatalogo();
        var caso = Caso(e, Actor(quien));

        var buscar = await caso.Buscar("catedral");
        var describir = await caso.Describir([Guid.NewGuid()]);

        Assert.Equal((categoria, categoria), (buscar.Error!.Categoria, describir.Error!.Categoria));
        Assert.Equal(2, e.Denegaciones.Eventos.Count);
    }

    [Theory]
    [InlineData("", 50, "q")]
    [InlineData("   ", 50, "q")]
    [InlineData("a\u0000b", 50, "q")]
    [InlineData("atlas", 0, "maximo")]
    [InlineData("atlas", 51, "maximo")]
    public async Task LaEntradaSeValidaDespuesDelRol(string texto, int maximo, string campo)
    {
        var e = new EntornoDelCatalogo();

        var resultado = await Caso(e, Actor("administracion")).Buscar(texto, maximo);

        Assert.Equal((CategoriaDeError.Validacion, campo), (resultado.Error!.Categoria, resultado.Error.Errores.Single().Campo));
    }

    [Fact]
    public async Task UnTextoDemasiadoLargoYMasDe50IdentificadoresSonValidacion()
    {
        var caso = Caso(new EntornoDelCatalogo(), Actor("administracion"));

        var largo = await caso.Buscar(new string('a', 101));
        var muchos = await caso.Describir([.. Enumerable.Range(0, 51).Select(_ => Guid.NewGuid())]);

        Assert.All([largo.Error!, muchos.Error!], error => Assert.Equal(CategoriaDeError.Validacion, error.Categoria));
    }
}
