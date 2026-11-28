using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Biblioteca;
using BabelHub.Ecommerce.Application.Biblioteca.Interno;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Biblioteca;

/// <summary>La búsqueda en las bibliotecas y sus sugerencias (<c>web-busqueda-en-listas</c> T13; BUS-02, BUS-08, BUS-19, BUS-25).</summary>
public sealed class BusquedaEnLaBibliotecaTests
{
    private static ProveedorDeSugerenciasDeBiblioteca Proveedor(EntornoDeBiblioteca e) => new(e.Autorizador, new BuscadorEnLaBiblioteca(e.Accesos, e.Proyector), e.ConsultarDeUnCliente);

    private static void Sembrar(EntornoDeBiblioteca e, Guid? cuenta = null)
    {
        for (var i = 0; i < 60; i++)
        {
            e.SembrarLibro($"Relleno {i:00}", cuenta, compra: new DateTimeOffset(2026, 11, 10, 0, i, 0, TimeSpan.Zero));
        }

        e.SembrarLibro("La invención de Morel", cuenta, compra: new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), formato: FormatoDeArchivoDigital.Pdf);
        e.SembrarLibro("Morelia y otros cuentos", cuenta, compra: new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero));
        e.SembrarLibro("Morel de otra persona", Guid.NewGuid());
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task MiBiblioteca_BuscaPorTituloYFormato_SobreTodosLosLibrosPropios()
    {
        var e = new EntornoDeBiblioteca();
        Sembrar(e);

        async Task<PaginaDeAccesos> Buscar(FiltroDeBiblioteca filtro, int pagina = 1) => (await e.Listar.Ejecutar(new ListarMiBibliotecaEntrada(pagina, 1, filtro))).Valor;

        var primera = await Buscar(new FiltroDeBiblioteca("morel"));
        var segunda = await Buscar(new FiltroDeBiblioteca("morel"), pagina: 2);
        var enPdf = await Buscar(new FiltroDeBiblioteca("MOREL", FormatoDeArchivoDigital.Pdf));

        Assert.Equal(2, primera.Total);
        Assert.Equal(["Morelia y otros cuentos"], primera.Accesos.Select(a => a.Titulo));
        Assert.Equal(["La invención de Morel"], segunda.Accesos.Select(a => a.Titulo));
        Assert.Equal(["La invención de Morel"], enPdf.Accesos.Select(a => a.Titulo));
        Assert.Equal(62, (await Buscar(new FiltroDeBiblioteca("   "))).Total);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    public async Task UnTextoLargoOUnFiltroInexistente_NoSeBuscan()
    {
        var e = new EntornoDeBiblioteca();
        Sembrar(e);

        foreach (var filtro in new[] { new FiltroDeBiblioteca(new string('a', 101)), new FiltroDeBiblioteca(Formato: (FormatoDeArchivoDigital)9), new FiltroDeBiblioteca(Estado: (EstadoDelAccesoDigital)9) })
        {
            Assert.Equal(CategoriaDeError.Validacion, (await e.Listar.Ejecutar(new ListarMiBibliotecaEntrada(1, 20, filtro))).Error!.Categoria);
        }
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-25")]
    public async Task LaBibliotecaDeUnCliente_SeAuditaIgualAlBuscar_YFallaCerradaSinAuditoria()
    {
        var cliente = Guid.NewGuid();
        var e = new EntornoDeBiblioteca(ActorDePrueba.DeAdministradorCentral());
        Sembrar(e, cliente);

        var encontrados = await e.ConsultarDeUnCliente.Consultar(cliente, new FiltroDeBiblioteca("morel", Estado: EstadoDelAccesoDigital.Vigente));
        var revocados = await e.ConsultarDeUnCliente.Consultar(cliente, new FiltroDeBiblioteca(Estado: EstadoDelAccesoDigital.Revocado));

        Assert.Equal(2, encontrados.Valor.Count);
        Assert.Empty(revocados.Valor);
        Assert.Equal(2, e.Auditoria.Solicitudes.Count);
        Assert.All(e.Auditoria.Solicitudes, s => Assert.Equal(AccionesAuditables.BibliotecaDeClienteConsultada, s.Accion));

        e.Auditoria.Caida = true;

        Assert.Equal(CategoriaDeError.NoDisponible, (await e.ConsultarDeUnCliente.Consultar(cliente, new FiltroDeBiblioteca("morel"))).Error!.Categoria);
        Assert.Equal(CategoriaDeError.NoDisponible, (await Proveedor(e).Sugerir(new PeticionDeSugerencias("biblioteca-de-un-cliente", "morel", CuentaDeLaPantalla: cliente))).Error!.Categoria);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-08")]
    public async Task LasSugerencias_SonSoloTitulosDeEsaBiblioteca_PrimeroLosQueEmpiezanAsi()
    {
        var e = new EntornoDeBiblioteca();
        Sembrar(e);

        var propias = (await Proveedor(e).Sugerir(new PeticionDeSugerencias("mi-biblioteca", "morel"))).Valor;
        var relleno = (await Proveedor(e).Sugerir(new PeticionDeSugerencias("mi-biblioteca", "relleno"))).Valor;
        var cortas = (await Proveedor(e).Sugerir(new PeticionDeSugerencias("mi-biblioteca", "mo"))).Valor;

        Assert.Equal(["Morelia y otros cuentos", "La invención de Morel"], propias.Select(s => s.Texto));
        Assert.All(propias, s => Assert.Equal(TipoDeSugerencia.Titulo, s.Tipo));
        Assert.Equal(8, relleno.Count);
        Assert.Empty(cortas);
        Assert.Empty(e.Auditoria.Solicitudes);
    }

    [Theory]
    [InlineData("morel")]
    [InlineData("mo")]
    [Trait("Criterio", "AC-BUS-19")]
    public async Task LasSugerenciasDeLaBibliotecaDeUnCliente_SonSoloDeLaAdministracion(string texto)
    {
        var e = new EntornoDeBiblioteca();

        var resultado = await Proveedor(e).Sugerir(new PeticionDeSugerencias("biblioteca-de-un-cliente", texto, CuentaDeLaPantalla: Guid.NewGuid()));

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Single(e.Denegaciones.Eventos);
        Assert.Empty(e.Auditoria.Solicitudes);
    }
}
