using BabelHub.Ecommerce.Application.Devoluciones;
using BabelHub.Ecommerce.Application.Envios;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Devoluciones;
using BabelHub.Ecommerce.UnitTests.Envios;
using BabelHub.Ecommerce.UnitTests.Plataforma;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>web-busqueda-en-listas</c> T07: la búsqueda de envíos, devoluciones y reembolsos en la Aplicación (BUS-01, BUS-15, BUS-17, BUS-19).</summary>
public sealed class BusquedaEnListasDeVentaTests
{
    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task LosEnviosBuscanElNumeroCortoYLasSucursalesPorSuNombre_YFiltranPorUnaQueExista()
    {
        var entorno = new EntornoDeEnvios();

        await entorno.Listar.Ejecutar(new ListarEnviosEntrada(Texto: " AB12 "));
        await entorno.Listar.Ejecutar(new ListarEnviosEntrada(Texto: "cusc", CodigoDeSucursalDeOrigen: "lima"));
        await entorno.Listar.Ejecutar(new ListarEnviosEntrada());
        var inexistente = await entorno.Listar.Ejecutar(new ListarEnviosEntrada(CodigoDeSucursalDeOrigen: "puno"));
        var largo = await entorno.Listar.Ejecutar(new ListarEnviosEntrada(Texto: new string('a', 101)));
        entorno.Sucursales.Sucursales = null;
        var sinLista = await entorno.Listar.Ejecutar(new ListarEnviosEntrada(Texto: "ab12"));

        var criterios = entorno.Envios.Criterios;
        Assert.Equal((true, "ab12", (string?)null), (criterios[0]!.Busca, criterios[0]!.PrefijoDeNumero, criterios[0]!.CodigoDeOrigen));
        Assert.Empty(criterios[0]!.CodigosDeSucursales!);
        Assert.Equal((true, (string?)null, "lima"), (criterios[1]!.Busca, criterios[1]!.PrefijoDeNumero, criterios[1]!.CodigoDeOrigen));
        Assert.Equal(["cusco"], criterios[1]!.CodigosDeSucursales);
        Assert.Null(criterios[2]);
        Assert.Equal(3, criterios.Count);
        Assert.Equal(("sucursal", "texto"), (inexistente.Error!.Errores[0].Campo, largo.Error!.Errores[0].Campo));
        Assert.Equal(CategoriaDeError.NoDisponible, sinLista.Error!.Categoria);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-19")]
    public async Task UnRolQueNoVeLosEnviosNoBusca_NiLlamaANadie()
    {
        var entorno = new EntornoDeEnvios(ActorDePrueba.DeCliente(Guid.NewGuid()));

        var resultado = await entorno.Listar.Ejecutar(new ListarEnviosEntrada(Texto: "ab12"));

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Empty(entorno.Envios.Criterios);
        Assert.Single(entorno.Denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-17")]
    public async Task LasDevolucionesResuelvenElTituloEnPedidos_YSinPedidosNoHayResultado()
    {
        var entorno = new EntornoDeDevoluciones(ActorDePrueba.DeAdministradorCentral());
        var linea = Guid.NewGuid();
        entorno.Busqueda.Lineas.Add(linea);

        await entorno.Consultas.ListarDeLaAdministracion(new ListarDevolucionesDeLaAdministracionEntrada(Texto: "Catedral"));
        await entorno.Consultas.ListarDeLaAdministracion(new ListarDevolucionesDeLaAdministracionEntrada());
        var largo = await entorno.Consultas.ListarDeLaAdministracion(new ListarDevolucionesDeLaAdministracionEntrada(Texto: new string('a', 101)));
        entorno.Busqueda.Falla = true;
        var sinPedidos = await entorno.Consultas.ListarDeLaAdministracion(new ListarDevolucionesDeLaAdministracionEntrada(Texto: "catedral"));

        var busquedas = entorno.Repositorio.Busquedas;
        Assert.Equal((true, (string?)null), (busquedas[0]!.Busca, busquedas[0]!.PrefijoDeNumero));
        Assert.Equal([linea], busquedas[0]!.LineasDePedido);
        Assert.Null(busquedas[1]);
        Assert.Equal(2, busquedas.Count);
        Assert.Equal("texto", largo.Error!.Errores[0].Campo);
        Assert.Equal(CategoriaDeError.NoDisponible, sinPedidos.Error!.Categoria);
        Assert.Equal(["lineas Catedral", "lineas catedral"], entorno.Busqueda.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-14")]
    public async Task ElTituloSoloSeComparaConLasLineasDelAlcance_YSinNingunaNoSePreguntaAPedidos()
    {
        var cliente = new EntornoDeDevoluciones(ActorDePrueba.DeCliente(Guid.NewGuid()));
        var encargado = new EntornoDeDevoluciones(ActorDePrueba.DeEncargadoDe(Guid.NewGuid()));
        var administracion = new EntornoDeDevoluciones(ActorDePrueba.DeAdministradorCentral());

        var sinPedidos = await cliente.Consultas.ListarMias(new ListarDevolucionesEntrada(Texto: "catedral"));
        await administracion.Consultas.ListarDeLaAdministracion(new ListarDevolucionesDeLaAdministracionEntrada(Texto: "catedral"));
        var ajena = await encargado.Consultas.ListarDeLaSucursal("lima-central", new ListarDevolucionesEntrada(Texto: "catedral"));

        Assert.True(sinPedidos.EsExito);
        Assert.Empty(cliente.Busqueda.Llamadas);
        Assert.Null(Assert.Single(administracion.Busqueda.Alcances));
        Assert.False(ajena.EsExito);
        Assert.Empty(encargado.Busqueda.Llamadas);
    }

    private sealed class ReembolsosEspia : IReembolsos
    {
        public List<FiltroDeReembolsos> Filtros { get; } = [];

        public List<ReembolsoPendienteVista> Filas { get; } = [];

        public ErrorDeAplicacion? Falla { get; set; }

        public Task<Resultado<PaginaDeReembolsos>> BuscarPendientes(FiltroDeReembolsos filtro, CancellationToken cancelacion = default)
        {
            Filtros.Add(filtro);
            return Task.FromResult(Falla is null ? Resultado<PaginaDeReembolsos>.Exito(new PaginaDeReembolsos(Filas, filtro.Pagina, filtro.Tamano, Filas.Count)) : Resultado<PaginaDeReembolsos>.Fallo(Falla));
        }

        public Task<Resultado<ReembolsoRegistrado>> Registrar(RegistrarReembolsoEntrada entrada, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<Resultado<EstadoDelReembolso>> Procesar(Guid reembolsoId, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<int> ContarPendientes(Guid cuentaId, OrigenDelReembolso origen, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<Resultado<ReembolsoPendienteVista?>> ConsultarPorOrigen(OrigenDelReembolso origen, string claveNatural, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<Resultado<PaginaDeReembolsos>> ListarPendientes(int pagina, int tamano, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<Resultado<EstadoDelReembolso>> Reintentar(Guid reembolsoId, CancellationToken cancelacion = default) => throw new NotSupportedException();
    }

    private static ReembolsoPendienteVista Fila(Guid? pedido) =>
        new(Guid.NewGuid(), OrigenDelReembolso.Devolucion, 10m, EstadoDelReembolso.Pendiente, null, DateTimeOffset.UnixEpoch, 0, pedido);

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task LosReembolsosSeBuscanPorElNumeroDelPedidoYLoMuestran()
    {
        var reembolsos = new ReembolsosEspia();
        var pedidos = new BusquedaEnPedidosFalsa();
        var (conPedido, sinPedido) = (Guid.NewGuid(), Guid.NewGuid());
        pedidos.Pedidos.Add(conPedido);
        pedidos.NumerosConocidos[conPedido] = "A2B3C4D5E6";
        reembolsos.Filas.AddRange([Fila(conPedido), Fila(sinPedido), Fila(null)]);
        var caso = new ReembolsosDeLaGestion(new AutorizadorDeLaGestion(ActorDePrueba.DeAdministradorCentral(), new DenegacionesDelCatalogoEspia()), reembolsos, pedidos);

        var pagina = (await caso.Consultar(new ConsultaDeReembolsos(" a2b3 ", EstadoDelReembolso.Pendiente, 2, 10))).Valor;
        await caso.Consultar(new ConsultaDeReembolsos());
        pedidos.Pedidos.Clear();
        await caso.Consultar(new ConsultaDeReembolsos("zzzz"));

        Assert.Equal(["A2B3C4D5E6", null, null], pagina.Reembolsos.Select(r => r.NumeroDePedido));
        Assert.Equal((EstadoDelReembolso.Pendiente, 2, 10), (reembolsos.Filtros[0].Estado, reembolsos.Filtros[0].Pagina, reembolsos.Filtros[0].Tamano));
        Assert.Equal([conPedido], reembolsos.Filtros[0].PedidoIds);
        Assert.Null(reembolsos.Filtros[1].PedidoIds);
        Assert.Empty(reembolsos.Filtros[2].PedidoIds!);
        Assert.Equal("pedidos a2b3", pedidos.Llamadas[0]);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-19")]
    public async Task SoloLaAdministracionBuscaReembolsos_ConUnEvento_YSinServicioNoHayResultado()
    {
        var reembolsos = new ReembolsosEspia();
        var pedidos = new BusquedaEnPedidosFalsa();
        var denegaciones = new DenegacionesDelCatalogoEspia();
        var logistica = new ReembolsosDeLaGestion(new AutorizadorDeLaGestion(ActorDePrueba.DePersonalDeLogistica(), denegaciones), reembolsos, pedidos);
        var administracion = new ReembolsosDeLaGestion(new AutorizadorDeLaGestion(ActorDePrueba.DeAdministradorCentral(), denegaciones), reembolsos, pedidos);

        var ajeno = await logistica.Consultar(new ConsultaDeReembolsos("a2"));
        Assert.Single(denegaciones.Eventos);
        Assert.Empty(pedidos.Llamadas);
        Assert.Empty(reembolsos.Filtros);
        pedidos.Falla = true;
        var sinPedidos = await administracion.Consultar(new ConsultaDeReembolsos("a2"));
        var sinNumeros = await administracion.Consultar(new ConsultaDeReembolsos());

        Assert.Equal(CategoriaDeError.Prohibido, ajeno.Error!.Categoria);
        Assert.Equal((CategoriaDeError.NoDisponible, CategoriaDeError.NoDisponible), (sinPedidos.Error!.Categoria, sinNumeros.Error!.Categoria));
    }
}
