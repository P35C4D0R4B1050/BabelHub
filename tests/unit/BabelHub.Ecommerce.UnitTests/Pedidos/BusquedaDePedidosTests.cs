using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Soporte;
using BabelHub.Ecommerce.UnitTests.Web;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

/// <summary><c>web-busqueda-en-listas</c> T06: lo que la Aplicación de Pedidos pide a su repositorio al buscar y filtrar, y lo que rechaza antes (BUS-02, BUS-14, BUS-15, BUS-17, BUS-24).</summary>
public sealed class BusquedaDePedidosTests
{
    private readonly RepositorioDePedidosFalso _repositorio = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();
    private readonly SucursalesDeLaGestionFalsas _sucursales = new() { Sucursales = [new("LIM", "Lima Centro", "lima"), new("CUS", "Cusco", "cusco"), new("AYA", "Ayacucho", "ayacucho")] };

    private (ConsultasDePedidos Consultas, OperacionesFallidasDePedidos Fallidas) Casos(ActorDePrueba actor)
    {
        var autorizador = new AutorizadorDePedidos(actor, _denegaciones, new ResolucionDeSucursalFalsa());
        var controles = new ControlesDeGestionDePedidos(new LimitesPermisivosDePedidos(), new EstadoDeCuentaFalso(), _repositorio);
        return (
            new ConsultasDePedidos(autorizador, controles, _repositorio, new ReembolsosFalsos(), new AuditoriaDeContactoFalsa(), _sucursales),
            new OperacionesFallidasDePedidos(autorizador, controles, _repositorio));
    }

    private static ActorDePrueba Administracion() => ActorDePrueba.DeAdministradorCentral();

    private static ActorDePrueba EncargadoDeLima() => ActorDePrueba.DeEncargadoDe(ResolucionDeSucursalFalsa.Lima);

    private static ActorDePrueba Cliente() => ActorDePrueba.DeCliente(Guid.NewGuid());

    [Fact]
    [Trait("Criterio", "AC-BUS-02")]
    public async Task LaAdministracionYLogisticaBuscanNumeroTituloIsbnYSucursalPorSuNombre()
    {
        await Casos(Administracion()).Consultas.ListarDeLaAdministracion(new FiltroDePedidos(EstadoVisibleDelPedido.Entregado, 2, 20, "  Cús ", "AYA"), default);
        await Casos(ActorDePrueba.DePersonalDeLogistica()).Consultas.ListarADomicilio(new FiltroDePedidos(Texto: "978-61"), default);

        var (admin, logistica) = (_repositorio.Criterios[0], _repositorio.Criterios[1]);
        Assert.Equal(("Cús", "Cús", (string?)null, "AYA", 2), (admin.Busqueda!.Numero, admin.Busqueda.Titulo, admin.Busqueda.Isbn, admin.CodigoDeSucursalFiltrada, admin.Pagina));
        Assert.Equal(["CUS"], admin.Busqueda.CodigosDeSucursales);
        Assert.NotNull(admin.Estado);
        Assert.Equal(("978-61", "97861", true), (logistica.Busqueda!.Numero, logistica.Busqueda.Isbn, logistica.SoloADomicilio));
        Assert.Empty(logistica.Busqueda.CodigosDeSucursales!);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-14")]
    public async Task ElClienteYElEncargadoNoBuscanPorSucursal_YUnTextoEnBlancoNoEsUnaBusqueda()
    {
        _sucursales.Sucursales = null;

        var delCliente = await Casos(Cliente()).Consultas.ListarDelCliente(new FiltroDePedidos(Texto: "lima"), default);
        var delEncargado = await Casos(EncargadoDeLima()).Consultas.ListarDeRecojo("LIM", new FiltroDePedidos(Texto: "lima", CodigoDeSucursal: "LIM"), default);
        var sinTexto = await Casos(Administracion()).Consultas.ListarDeLaAdministracion(new FiltroDePedidos(Texto: "   "), default);

        Assert.True(delCliente.EsExito && delEncargado.EsExito && sinTexto.EsExito);
        Assert.Null(_repositorio.Criterios[0].Busqueda!.CodigosDeSucursales);
        Assert.Equal(("LIM", (string?)null), (_repositorio.Criterios[1].CodigoDeSucursalDelEncargado, _repositorio.Criterios[1].CodigoDeSucursalFiltrada));
        Assert.Null(_repositorio.Criterios[1].Busqueda!.CodigosDeSucursales);
        Assert.Null(_repositorio.Criterios[2].Busqueda);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-24")]
    [InlineData("cliente")]
    [InlineData("encargado")]
    public async Task ForzarOtraSucursalSeRechazaConUnEvento_SinLeerPedidos(string quien)
    {
        var resultado = quien == "cliente"
            ? await Casos(Cliente()).Consultas.ListarDelCliente(new FiltroDePedidos(CodigoDeSucursal: "LIM"), default)
            : await Casos(EncargadoDeLima()).Consultas.ListarDeRecojo("LIM", new FiltroDePedidos(CodigoDeSucursal: "CUS"), default);

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
        Assert.Empty(_repositorio.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData(101, null, null, "texto")]
    [InlineData(0, 99, null, "estado")]
    [InlineData(0, null, "PUNO", "sucursal")]
    public async Task UnTextoLargoOUnFiltroInexistenteSeExplicaSinBuscar(int largo, int? estado, string? sucursal, string campo)
    {
        var filtro = new FiltroDePedidos((EstadoVisibleDelPedido?)estado, Texto: new string('a', largo), CodigoDeSucursal: sucursal);

        var resultado = await Casos(Administracion()).Consultas.ListarDeLaAdministracion(filtro, default);

        Assert.Equal((CategoriaDeError.Validacion, campo), (resultado.Error!.Categoria, Assert.Single(resultado.Error.Errores).Campo));
        Assert.Empty(_repositorio.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-17")]
    public async Task SinLaListaDeSucursalesUnaListaQueBuscaPorEllasDiceNoDisponible()
    {
        _sucursales.Sucursales = null;

        var conTexto = await Casos(Administracion()).Consultas.ListarDeLaAdministracion(new FiltroDePedidos(Texto: "lima"), default);
        var conFiltro = await Casos(ActorDePrueba.DePersonalDeLogistica()).Consultas.ListarADomicilio(new FiltroDePedidos(CodigoDeSucursal: "LIM"), default);
        var sinNada = await Casos(Administracion()).Consultas.ListarDeLaAdministracion(new FiltroDePedidos(), default);

        Assert.Equal((CategoriaDeError.NoDisponible, CategoriaDeError.NoDisponible), (conTexto.Error!.Categoria, conFiltro.Error!.Categoria));
        Assert.True(sinNada.EsExito);
        Assert.Single(_repositorio.Criterios);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task LasOperacionesFallidasSeBuscanPorNumeroYOperacion_SoloLaAdministracion()
    {
        var bien = await Casos(Administracion()).Fallidas.Listar(new FiltroDeOperacionesFallidas(" a1b2 ", TipoDeOperacionFallida.Entrega), default);
        var largo = await Casos(Administracion()).Fallidas.Listar(new FiltroDeOperacionesFallidas(new string('a', 101)), default);
        var otra = await Casos(Administracion()).Fallidas.Listar(new FiltroDeOperacionesFallidas(Operacion: (TipoDeOperacionFallida)7), default);
        var cliente = await Casos(Cliente()).Fallidas.Listar(new FiltroDeOperacionesFallidas("a1"), default);

        Assert.True(bien.EsExito);
        Assert.Equal([("a1b2", "entrega")], _repositorio.BusquedasDeFallidas);
        Assert.Equal(("texto", "operacion"), (largo.Error!.Errores[0].Campo, otra.Error!.Errores[0].Campo));
        Assert.Equal(CategoriaDeError.Prohibido, cliente.Error!.Categoria);
    }
}
