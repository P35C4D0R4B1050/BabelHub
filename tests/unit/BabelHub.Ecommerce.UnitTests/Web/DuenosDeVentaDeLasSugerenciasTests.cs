using BabelHub.Ecommerce.Application.Devoluciones.Interno;
using BabelHub.Ecommerce.Application.Envios.Interno;
using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Devoluciones;
using BabelHub.Ecommerce.UnitTests.Envios;
using BabelHub.Ecommerce.UnitTests.Pedidos;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>web-busqueda-en-listas</c> T08: Pedidos, Envíos y Devoluciones como dueños de sus sugerencias: primero el acceso y solo los números que cada lista muestra a quien escribe (BUS-19, BUS-21).</summary>
public sealed class DuenosDeVentaDeLasSugerenciasTests
{
    private readonly RepositorioDePedidosFalso _pedidos = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();

    private ProveedorDeSugerenciasDePedidos Pedidos(ActorDePrueba actor) =>
        new(new AutorizadorDePedidos(actor, _denegaciones, new ResolucionDeSucursalFalsa()), _pedidos);

    [Fact]
    [Trait("Criterio", "AC-BUS-21")]
    public async Task LosPedidosSePidenDentroDelAlcanceDeCadaLista_SinTituloNiIsbn()
    {
        var cuenta = Guid.NewGuid();

        await Pedidos(ActorDePrueba.DeCliente(cuenta)).Sugerir(new PeticionDeSugerencias("mis-pedidos", "a2b"));
        await Pedidos(ActorDePrueba.DeEncargadoDe(ResolucionDeSucursalFalsa.Lima)).Sugerir(new PeticionDeSugerencias("pedidos-de-recojo", "a2b", "LIM"));
        await Pedidos(ActorDePrueba.DePersonalDeLogistica()).Sugerir(new PeticionDeSugerencias("pedidos-a-domicilio", "a2b"));
        await Pedidos(ActorDePrueba.DeAdministradorCentral()).Sugerir(new PeticionDeSugerencias("operaciones-fallidas", "a2b"));
        var corto = await Pedidos(ActorDePrueba.DeAdministradorCentral()).Sugerir(new PeticionDeSugerencias("pedidos", "a2"));

        var criterios = _pedidos.Criterios;
        Assert.Equal(((Guid?)cuenta, (string?)null, false), (criterios[0].CuentaId, criterios[0].CodigoDeSucursalDelEncargado, criterios[0].SoloADomicilio));
        Assert.Equal(((Guid?)null, "LIM"), (criterios[1].CuentaId, criterios[1].CodigoDeSucursalDelEncargado));
        Assert.True(criterios[2].SoloADomicilio);
        Assert.All(criterios, c => Assert.Equal(("a2b", (string?)null, (string?)null, 8), (c.Busqueda!.Numero, c.Busqueda.Titulo, c.Busqueda.Isbn, c.Tamano)));
        Assert.Equal([("a2b", (string?)null)], _pedidos.BusquedasDeFallidas);
        Assert.Equal(3, criterios.Count);
        Assert.Empty(corto.Valor);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-19")]
    [InlineData("pedidos-de-recojo", "CUS")]
    [InlineData("pedidos-de-recojo", null)]
    [InlineData("pedidos", null)]
    [InlineData("mis-pedidos", null)]
    public async Task UnEncargadoNoRecibeSugerenciasDeOtraListaNiDeOtraSucursal(string lista, string? sucursal)
    {
        var resultado = await Pedidos(ActorDePrueba.DeEncargadoDe(ResolucionDeSucursalFalsa.Lima)).Sugerir(new PeticionDeSugerencias(lista, "a2b", sucursal));

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
        Assert.Empty(_pedidos.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-21")]
    public async Task EnviosYDevolucionesSugierenElNumeroCortoSoloAQuienVeLaLista()
    {
        var envios = new EntornoDeEnvios();
        var duenoDeEnvios = new ProveedorDeSugerenciasDeLaListaDeEnvios(new AutorizadorDeEnvios(envios.Actor, envios.Denegaciones), envios.Envios);
        var devoluciones = new EntornoDeDevoluciones(ActorDePrueba.DeCliente(Guid.NewGuid()));
        var duenoDeDevoluciones = new ProveedorDeSugerenciasDeDevoluciones(devoluciones.Autorizador, devoluciones.Localizador, devoluciones.Repositorio);

        var buscados = await duenoDeEnvios.Sugerir(new PeticionDeSugerencias("envios", "ab12"));
        var noHexadecimal = await duenoDeEnvios.Sugerir(new PeticionDeSugerencias("envios", "lima"));
        var deLaAdministracion = await duenoDeDevoluciones.Sugerir(new PeticionDeSugerencias("devoluciones-y-reportes", "ab12"));
        var deOtroRol = await new ProveedorDeSugerenciasDeLaListaDeEnvios(new AutorizadorDeEnvios(ActorDePrueba.DeCliente(), envios.Denegaciones), envios.Envios)
            .Sugerir(new PeticionDeSugerencias("envios", "ab12"));

        Assert.True(buscados.EsExito && noHexadecimal.EsExito);
        Assert.Equal((true, "ab12"), (Assert.Single(envios.Envios.Criterios)!.Busca, envios.Envios.Criterios[0]!.PrefijoDeNumero));
        Assert.Equal((CategoriaDeError.Prohibido, CategoriaDeError.Prohibido), (deLaAdministracion.Error!.Categoria, deOtroRol.Error!.Categoria));
        Assert.Empty(devoluciones.Repositorio.Busquedas);
        Assert.Single(envios.Denegaciones.Eventos);
    }
}
