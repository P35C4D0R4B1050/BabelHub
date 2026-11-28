using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Catalogo;
using BabelHub.Ecommerce.Infrastructure.Catalogo;
using static BabelHub.IntegrationTests.Catalogo.RepositoriosDelCatalogoPostgresTests;

namespace BabelHub.IntegrationTests.Catalogo;

/// <summary>La búsqueda de las listas del catálogo contra PostgreSQL real (<c>web-busqueda-en-listas</c> T12; BUS-01, BUS-03, BUS-08, BUS-20): texto único con ISBN, catálogo nacional, ediciones de la gestión y sugerencias.</summary>
[Collection(ColeccionPostgresDelCatalogo.Nombre)]
public sealed class BusquedaDelCatalogoPostgresTests(PostgresDelCatalogoFixture bd) : IAsyncLifetime
{
    /// <summary>También un ISBN-10 válido en sus diez primeros dígitos: se busca como comienzo y como ISBN completo.</summary>
    private const string IsbnDeLaCatedral = "9786120000007";

    private readonly LecturasDelCatalogoPostgres _lecturas = new(bd.AccesoAlEsquema);

    public Task InitializeAsync() => bd.Limpiar();

    public Task DisposeAsync() => Task.CompletedTask;

    private static TextoBuscado T(string escrito) => TextoBuscado.Leer(escrito).Texto!;

    private async Task<Obra> Guardar(string titulo, string autor = "Ana", string editorial = "Editorial Andina", string categoria = "Novela", params Edicion[] ediciones)
    {
        var obra = Obra.Registrar(
            Guid.NewGuid(),
            new DatosDeObra(titulo, autor, editorial, categoria),
            new PortadaDeObra(ClaveEnAlmacen.Nueva(), TipoDeArchivo.Jpeg, Huella()),
            ediciones.Length == 0 ? [Impresa()] : ediciones,
            new DateTimeOffset(2026, 11, 14, 10, 0, 0, TimeSpan.FromHours(-5))).Valor;
        Assert.Equal(ResultadoDeEscrituraDeObra.Escrita, await bd.Obras.Agregar(obra));
        return obra;
    }

    private async Task DarDeBaja(Obra obra)
    {
        var cargada = (await bd.Obras.Obtener(obra.Id, false))!;
        var versionLeida = cargada.Version;
        cargada.DarDeBaja(DateTimeOffset.UtcNow);
        await bd.Obras.Guardar(cargada, versionLeida);
    }

    private async Task Sembrar()
    {
        await Guardar("Conversación en La Catedral", "Mario Vargas Llosa", "Alfaguara", "Novela", Impresa(IsbnDeLaCatedral));
        await Guardar("Redes de computadoras", "Ana Quispe", "Fondo Andino", "Técnico", Digital());
        await DarDeBaja(await Guardar("Catedrales antiguas", "Beto Rojas", "Fondo Andino", "Historia"));
    }

    private async Task<string[]> EnLaTienda(string texto, FormatoDeEdicion? formato = null) =>
        [.. (await _lecturas.Buscar(new FiltrosDeObras(texto, null, null, null, formato, null, null), 1, 20)).Obras.Select(o => o.Titulo)];

    private async Task<string[]> EnLaAdministracion(string? texto, bool bajas = false, string? categoria = null, FormatoDeEdicion? formato = null) =>
        [.. (await _lecturas.BuscarParaAdministracion(new FiltrosDeAdministracionDeObras(texto, bajas, categoria, formato), 1, 20)).Obras.Select(o => o.Titulo)];

    [Theory]
    [InlineData("conversacion")]
    [InlineData("CATEDRAL")]
    [InlineData("vargas")]
    [InlineData("alfagua")]
    [InlineData("978612")]
    [InlineData("9786120000")]
    [InlineData("978-612-00-0000")]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-03")]
    public async Task LaTienda_BuscaConUnSoloTexto_PorTituloAutorEditorialOIsbn(string texto)
    {
        await Sembrar();

        Assert.Equal(["Conversación en La Catedral"], await EnLaTienda(texto));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task LaTienda_AplicaElTextoYLosFiltrosALaVez_YNoBuscaElIsbnPorElMedio()
    {
        await Sembrar();

        Assert.Equal(["Redes de computadoras"], await EnLaTienda("andino", FormatoDeEdicion.Digital));
        Assert.Empty(await EnLaTienda("andino", FormatoDeEdicion.Impresa));
        Assert.Empty(await EnLaTienda("612000000"));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task ElCatalogoNacional_BuscaPorTituloAutorOIsbn_ConCategoriaFormatoYDadasDeBaja()
    {
        await Sembrar();

        Assert.Equal(["Conversación en La Catedral"], await EnLaAdministracion("catedral"));
        Assert.Equal(["Catedrales antiguas", "Conversación en La Catedral"], await EnLaAdministracion("catedral", bajas: true));
        Assert.Equal(["Redes de computadoras"], await EnLaAdministracion("quispe"));
        Assert.Equal(["Conversación en La Catedral"], await EnLaAdministracion("978612"));
        Assert.Empty(await EnLaAdministracion("alfaguara"));
        Assert.Equal(["Redes de computadoras"], await EnLaAdministracion(null, categoria: "tecnico"));
        Assert.Equal(["Redes de computadoras"], await EnLaAdministracion(null, formato: FormatoDeEdicion.Digital));
        Assert.Equal(["Catedrales antiguas"], await EnLaAdministracion("rojas", bajas: true, categoria: "Historia", formato: FormatoDeEdicion.Impresa));
        Assert.Empty(await EnLaAdministracion("quispe", categoria: "Novela"));
    }

    [Theory]
    [InlineData("'")]
    [InlineData("\"")]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("*")]
    [InlineData("\\")]
    [InlineData("％")]
    [InlineData("＿")]
    [InlineData("%_*")]
    [Trait("Criterio", "AC-BUS-20")]
    public async Task TodoCaracterEscrito_ValeSoloComoTexto(string texto)
    {
        await Guardar("Sin nada raro", "Ana");
        await Guardar($"Con {texto} dentro", "Beto");
        var esperado = $"Con {texto} dentro";

        Assert.Equal([esperado], await EnLaTienda(texto));
        Assert.Equal([esperado], await EnLaAdministracion(texto));
        Assert.Equal([esperado], (await _lecturas.BuscarImpresasPorCampos(T(texto), CamposDeEdicion.Titulo, 50)).Select(e => e.Obra.Titulo));
        Assert.Equal([esperado], await _lecturas.Sugerir(TipoDeSugerencia.Titulo, T(texto), soloPublicadas: true, 8));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task LasEdicionesDeLaGestion_SeBuscanSoloPorLosCamposPedidos_ImpresasYTambienDadasDeBaja()
    {
        await Sembrar();

        async Task<string[]> Buscar(string texto, CamposDeEdicion campos, int maximo = 50) =>
            [.. (await _lecturas.BuscarImpresasPorCampos(T(texto), campos, maximo)).Select(e => e.Obra.Titulo)];

        Assert.Equal(["Catedrales antiguas", "Conversación en La Catedral"], await Buscar("catedral", CamposDeEdicion.Titulo));
        Assert.Equal(["Catedrales antiguas"], await Buscar("catedral", CamposDeEdicion.Titulo, maximo: 1));
        Assert.Empty(await Buscar("vargas", CamposDeEdicion.Titulo | CamposDeEdicion.Isbn));
        Assert.Equal(["Conversación en La Catedral"], await Buscar("vargas", CamposDeEdicion.Autor));
        Assert.Equal(["Conversación en La Catedral"], await Buscar("9786120000", CamposDeEdicion.Titulo | CamposDeEdicion.Isbn));
        Assert.Empty(await Buscar("9786120000", CamposDeEdicion.Titulo));
        Assert.Empty(await Buscar("catedral", CamposDeEdicion.Isbn));

        // La edición digital no es de estas pantallas.
        Assert.Empty(await Buscar("redes", CamposDeEdicion.Titulo));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-08")]
    public async Task LasSugerenciasDelCatalogo_NoOfrecenEnLaTiendaLaObraDadaDeBaja_YEnLaGestionSi()
    {
        await Sembrar();

        Assert.Equal(["Conversación en La Catedral"], await _lecturas.Sugerir(TipoDeSugerencia.Titulo, T("catedral"), soloPublicadas: true, 8));
        Assert.Equal(["Catedrales antiguas", "Conversación en La Catedral"], await _lecturas.Sugerir(TipoDeSugerencia.Titulo, T("catedral"), soloPublicadas: false, 8));
        Assert.Empty(await _lecturas.Sugerir(TipoDeSugerencia.Autor, T("rojas"), soloPublicadas: true, 8));
        Assert.Equal(["Beto Rojas"], await _lecturas.Sugerir(TipoDeSugerencia.Autor, T("rojas"), soloPublicadas: false, 8));
        Assert.Equal([IsbnDeLaCatedral], await _lecturas.Sugerir(TipoDeSugerencia.Isbn, T("978-612"), soloPublicadas: true, 8));
        Assert.Empty(await _lecturas.Sugerir(TipoDeSugerencia.Isbn, T("catedral"), soloPublicadas: false, 8));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-08")]
    public async Task LasSugerencias_PonenPrimeroLasQueEmpiezanAsi_SinRepetirYConTope()
    {
        await Guardar("El arte de la guerra", "Sun");
        await Guardar("Guerra y paz", "León");
        await Guardar("Guerra y paz", "León");
        for (var i = 0; i < 10; i++)
        {
            await Guardar($"Posguerra {i}", "León");
        }

        var sugeridas = await _lecturas.Sugerir(TipoDeSugerencia.Titulo, T("guerra"), soloPublicadas: true, 8);

        Assert.Equal(8, sugeridas.Count);
        Assert.Equal("Guerra y paz", sugeridas[0]);
        Assert.Equal(8, sugeridas.Distinct().Count());
        Assert.Equal(["León"], await _lecturas.Sugerir(TipoDeSugerencia.Autor, T("león"), soloPublicadas: true, 8));
    }
}
