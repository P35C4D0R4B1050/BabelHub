using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>web-paneles-de-gestion</c> T14: la composición del resumen de una sucursal y de su inventario (PNL-03, PNL-04, PNL-06, PNL-07, PNL-08, PNL-23, PNL-27).</summary>
public sealed class ResumenEInventarioDeLaGestionTests
{
    private static readonly Guid Ayacucho = IdentificadorDeSucursal.DesdeCodigo("ayacucho")!.Value;
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private readonly InventarioDeGestionFalso _inventario = new();
    private readonly EdicionesDeGestionFalsas _catalogo = new();
    private readonly PedidosDeLosPanelesFalsos _pedidos = new() { PorPreparar = 3 };
    private readonly SucursalesDeLaGestionFalsas _sucursales = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();

    private ResumenDeSucursalDeLaGestion Resumen(ActorDePrueba? actor = null) =>
        new(new AutorizadorDeLaGestion(actor ?? DeAyacucho(), _denegaciones), _inventario, _catalogo, _pedidos);

    private InventarioDeLaGestion Inventario(ActorDePrueba? actor = null) =>
        new(new AutorizadorDeLaGestion(actor ?? DeAyacucho(), _denegaciones), _inventario, _catalogo, _sucursales);

    private static ActorDePrueba DeAyacucho() => ActorDePrueba.DeEncargadoDe(Ayacucho);

    private static ResultadoDelInventario<PaginaDeGestion<T>> Pagina<T>(IReadOnlyList<T> elementos, int? total = null, int pagina = 1, int tamano = 20) =>
        ResultadoDelInventario<PaginaDeGestion<T>>.ConValor(new PaginaDeGestion<T>(elementos, pagina, tamano, total ?? elementos.Count));

    private static TrasladoDeGestion UnTraslado(Guid edicion, EstadoDeTrasladoDeGestion estado, long numero) =>
        new(Guid.NewGuid(), numero, edicion, 2, "ayacucho", "cusco", estado, "reposición", null, null, false, null, Ahora, null);

    private static ExistenciaDeGestion Existencia(Guid edicion, int fisico, int reservado, EstadoDeStockDeGestion estado = EstadoDeStockDeGestion.Normal, int? vendidas = 0) =>
        new(edicion, fisico, reservado, fisico - reservado, estado, vendidas);

    /// <summary>El caso de AC-PNL-04 y AC-PNL-06: un traslado por aprobar, uno por despachar, uno en camino, un título sin vendible y otro con stock bajo.</summary>
    private (Guid Sin, Guid Bajo, Guid Trasladado) SembrarElResumen()
    {
        var trasladado = _catalogo.Sembrar("Conversación en La Catedral");
        var sin = _catalogo.Sembrar("Los ríos profundos");
        var bajo = _catalogo.Sembrar("Redoble por Rancas");
        _inventario.Fuente = c => ResultadoDelInventario<FuenteConTotales>.ConValor(new FuenteConTotales(c, "Ayacucho", "ayacucho", false, 20, 3, 17));
        _inventario.Unidades = c => ResultadoDelInventario<UnidadesVendidasDeGestion>.ConValor(new UnidadesVendidasDeGestion(30, 5, [new VendidasDeFuente(c!, 5)]));
        _inventario.Traslados = f => Pagina<TrasladoDeGestion>([UnTraslado(trasladado, f.Estado!.Value, (int)f.Estado.Value + 1)]);
        _inventario.Existencias = (_, f) => f.Estado == EstadoDeStockDeGestion.SinStock
            ? Pagina<ExistenciaDeGestion>([Existencia(sin, 2, 2, EstadoDeStockDeGestion.SinStock)])
            : Pagina<ExistenciaDeGestion>([Existencia(bajo, 1, 0, EstadoDeStockDeGestion.Bajo)], total: 23);
        return (sin, bajo, trasladado);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-04")]
    public async Task ElResumenMuestraLosTotalesLasVendidasLosPedidosPorPrepararYLosTrasladosPorAtender()
    {
        SembrarElResumen();

        var resumen = (await Resumen().Consultar("ayacucho")).Valor;

        Assert.Equal(new SucursalEnPantalla("ayacucho", "Ayacucho"), resumen.Sucursal);
        Assert.Equal(new TotalesDeStock(20, 3, 17), resumen.Totales.Valor);
        Assert.Equal(5, resumen.UnidadesVendidas30.Valor);
        Assert.Equal(3, resumen.PedidosPorPreparar.Valor);
        Assert.Equal(3, resumen.TrasladosPorAtender.Valor);
        Assert.Equal(["contar ayacucho"], _pedidos.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-06")]
    public async Task CadaAlertaPideSuListaMasAntiguosPrimero_ConSuTituloYCuantasMasHay()
    {
        var (sin, bajo, trasladado) = SembrarElResumen();
        var filtrosDeTraslados = new System.Collections.Concurrent.ConcurrentBag<FiltroDeTrasladosDeGestion>();
        var filtrosDeStock = new System.Collections.Concurrent.ConcurrentBag<FiltroDeExistenciasDeGestion>();
        var traslados = _inventario.Traslados!;
        var existencias = _inventario.Existencias!;
        _inventario.Traslados = f => { filtrosDeTraslados.Add(f); return traslados(f); };
        _inventario.Existencias = (c, f) => { filtrosDeStock.Add(f); return existencias(c, f); };

        var resumen = (await Resumen().Consultar("ayacucho")).Valor;

        Assert.Equal(
            [
                new FiltroDeTrasladosDeGestion(EstadoDeTrasladoDeGestion.Solicitado, CodigoDeOrigen: "ayacucho", MasAntiguosPrimero: true),
                new FiltroDeTrasladosDeGestion(EstadoDeTrasladoDeGestion.Aprobado, CodigoDeOrigen: "ayacucho", MasAntiguosPrimero: true),
                new FiltroDeTrasladosDeGestion(EstadoDeTrasladoDeGestion.EnTransito, CodigoDeDestino: "ayacucho", MasAntiguosPrimero: true),
            ],
            filtrosDeTraslados.OrderBy(f => f.Estado));
        Assert.Contains(new FiltroDeExistenciasDeGestion(Estado: EstadoDeStockDeGestion.SinStock, ConFisico: true), filtrosDeStock);
        Assert.Contains(new FiltroDeExistenciasDeGestion(Estado: EstadoDeStockDeGestion.Bajo), filtrosDeStock);
        Assert.Equal(("Conversación en La Catedral", 1L), (Assert.Single(resumen.PorAprobar.Valor.Elementos).Libro.Ficha!.Titulo, resumen.PorAprobar.Valor.Elementos[0].Numero!.Value));
        Assert.Equal(trasladado, Assert.Single(resumen.PorDespachar.Valor.Elementos).Libro.EdicionId);
        Assert.Single(resumen.EnCamino.Valor.Elementos);
        Assert.Equal((sin, 2, 0), (Assert.Single(resumen.SinVendible.Valor.Elementos).Libro.EdicionId, resumen.SinVendible.Valor.Elementos[0].Fisico, resumen.SinVendible.Valor.Elementos[0].Vendible));
        Assert.Equal(bajo, Assert.Single(resumen.StockBajo.Valor.Elementos).Libro.EdicionId);
        Assert.Equal((0, 22), (resumen.SinVendible.Valor.Restantes, resumen.StockBajo.Valor.Restantes));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-06")]
    public async Task SinNadaQueAtenderNoHayAlertas()
    {
        SembrarElResumen();
        _inventario.Traslados = _ => Pagina<TrasladoDeGestion>([]);
        _inventario.Existencias = (_, _) => Pagina<ExistenciaDeGestion>([]);

        var resumen = (await Resumen().Consultar("ayacucho")).Valor;

        Assert.Empty(resumen.PorAprobar.Valor.Elementos);
        Assert.Empty(resumen.StockBajo.Valor.Elementos);
        Assert.Equal(0, resumen.TrasladosPorAtender.Valor);
        Assert.Empty(_catalogo.Lotes);
    }

    [Fact]
    public async Task ElResumenUsaALoSumo8LlamadasAlInventario_QueVanALaVez_YDescribeLosTitulosPorLotes()
    {
        SembrarElResumen();
        var ediciones = Enumerable.Range(0, 60).Select(i => _catalogo.Sembrar($"Libro {i:00}")).ToList();
        _inventario.Existencias = (_, f) => Pagina<ExistenciaDeGestion>(
            [.. ediciones.Skip(f.Estado == EstadoDeStockDeGestion.SinStock ? 0 : 20).Take(20).Select(id => Existencia(id, 1, 0, f.Estado!.Value))]);
        _inventario.Traslados = f => Pagina<TrasladoDeGestion>(
            [.. ediciones.Skip(40).Take(20).Select((id, i) => UnTraslado(id, f.Estado!.Value, i + 1))]);
        var soltar = new TaskCompletionSource();
        _inventario.Retener = soltar.Task;

        var enCurso = Resumen().Consultar("ayacucho");
        var aLaVez = _inventario.MaximoALaVez;
        soltar.SetResult();
        var resumen = (await enCurso).Valor;

        Assert.Equal(7, _inventario.Llamadas.Count);
        Assert.Equal(7, aLaVez);
        Assert.Equal([50, 10], _catalogo.Lotes);
        Assert.All(resumen.PorAprobar.Valor.Elementos, a => Assert.NotNull(a.Libro.Ficha));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConPedidosCaidoSoloFaltanLosPedidosPorPreparar()
    {
        SembrarElResumen();
        _pedidos.Caido = true;

        var resumen = (await Resumen().Consultar("ayacucho")).Valor;

        Assert.Equal(EstadoDeBloque.NoDisponible, resumen.PedidosPorPreparar.Estado);
        Assert.True(resumen.Totales.Disponible && resumen.TrasladosPorAtender.Disponible && resumen.StockBajo.Disponible);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConElCatalogoCaidoLasCifrasSeVenYLosTitulosQuedanSinFicha()
    {
        var (sin, _, _) = SembrarElResumen();
        _catalogo.Caido = true;

        var resumen = (await Resumen().Consultar("ayacucho")).Valor;

        Assert.Equal(new LibroEnPantalla(sin, null), Assert.Single(resumen.SinVendible.Valor.Elementos).Libro);
        Assert.Equal(new TotalesDeStock(20, 3, 17), resumen.Totales.Valor);
        Assert.Single(resumen.PorAprobar.Valor.Elementos);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConElInventarioCaidoNoHayCifrasNiCeros_YLosPedidosSeVen()
    {
        var resumen = (await Resumen().Consultar("ayacucho")).Valor;

        Assert.Equal(new SucursalEnPantalla("ayacucho", null), resumen.Sucursal);
        EstadoDeBloque[] estados =
        [
            resumen.Totales.Estado, resumen.UnidadesVendidas30.Estado, resumen.TrasladosPorAtender.Estado, resumen.PorAprobar.Estado,
            resumen.PorDespachar.Estado, resumen.EnCamino.Estado, resumen.SinVendible.Estado, resumen.StockBajo.Estado,
        ];
        Assert.All(estados, e => Assert.Equal(EstadoDeBloque.NoDisponible, e));
        Assert.Equal(3, resumen.PedidosPorPreparar.Valor);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task UnaListaDeTrasladosQueFallaDejaSinTotalDeTraslados_YUnLimiteSeMuestraConSuEspera()
    {
        SembrarElResumen();
        var traslados = _inventario.Traslados!;
        _inventario.Traslados = f => f.Estado == EstadoDeTrasladoDeGestion.Aprobado
            ? ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>.Limitada("INV-LIMITE-EXCEDIDO") with { Limite = new RechazoPorLimiteDelInventario("por-usuario", 40, Ahora) }
            : traslados(f);

        var resumen = (await Resumen().Consultar("ayacucho")).Valor;

        Assert.Equal((EstadoDeBloque.Limitado, 40), (resumen.PorDespachar.Estado, resumen.PorDespachar.EsperaEnSegundos!.Value));
        Assert.Equal((EstadoDeBloque.Limitado, 40), (resumen.TrasladosPorAtender.Estado, resumen.TrasladosPorAtender.EsperaEnSegundos!.Value));
        Assert.True(resumen.PorAprobar.Disponible && resumen.EnCamino.Disponible);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData("otra-sucursal", CategoriaDeError.Prohibido)]
    [InlineData("sin-sucursal", CategoriaDeError.Prohibido)]
    [InlineData("administracion", CategoriaDeError.Prohibido)]
    [InlineData("logistica", CategoriaDeError.Prohibido)]
    [InlineData("cliente", CategoriaDeError.Prohibido)]
    [InlineData("visitante", CategoriaDeError.NoAutenticado)]
    [InlineData("sin-contexto", CategoriaDeError.NoAutenticado)]
    public async Task ElResumenEsSoloDelEncargadoDeEsaSucursal_SinLlamarANadieYConUnSoloEvento(string quien, CategoriaDeError categoria)
    {
        SembrarElResumen();

        var resultado = await Resumen(Quien(quien)).Consultar("ayacucho");

        Assert.Equal(categoria, resultado.Error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
        Assert.Empty(_inventario.Llamadas);
        Assert.Empty(_pedidos.Llamadas);
        Assert.Empty(_catalogo.Lotes);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData("otra-sucursal", CategoriaDeError.Prohibido)]
    [InlineData("sin-sucursal", CategoriaDeError.Prohibido)]
    [InlineData("logistica", CategoriaDeError.Prohibido)]
    [InlineData("cliente", CategoriaDeError.Prohibido)]
    [InlineData("visitante", CategoriaDeError.NoAutenticado)]
    public async Task ElInventarioEsDelEncargadoDeEsaSucursalODeLaAdministracion(string quien, CategoriaDeError categoria)
    {
        var resultado = await Inventario(Quien(quien)).Consultar(new ConsultaDeInventarioEnPantalla("ayacucho", "Catedral"));

        Assert.Equal(categoria, resultado.Error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
        Assert.Empty(_inventario.Llamadas);
        Assert.Empty(_catalogo.Busquedas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData(404, CategoriaDeError.NoEncontrado)]
    [InlineData(403, CategoriaDeError.Prohibido)]
    [InlineData(401, CategoriaDeError.NoAutenticado)]
    public async Task SiElInventarioLoRechazaNoSeMuestraNada_SinRegistrarOtroEvento(int estado, CategoriaDeError categoria)
    {
        SembrarElResumen();
        _inventario.Fuente = _ => ResultadoDelInventario<FuenteConTotales>.Rechazo(estado, "INV-X");
        _inventario.Existencias = (_, _) => ResultadoDelInventario<PaginaDeGestion<ExistenciaDeGestion>>.Rechazo(estado, "INV-X");

        var resumen = await Resumen(ActorDePrueba.DeEncargadoDe(Ayacucho)).Consultar("ayacucho");
        var inventario = await Inventario(ActorDePrueba.DeAdministradorCentral()).Consultar(new ConsultaDeInventarioEnPantalla("ayacucho"));

        Assert.Equal((categoria, categoria), (resumen.Error!.Categoria, inventario.Error!.Categoria));
        Assert.Empty(_denegaciones.Eventos);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData("../fuentes")]
    [InlineData("Ayacucho")]
    [InlineData("a")]
    [InlineData("ayacucho-con-un-codigo-largo")]
    public async Task UnCodigoQueNoEsDeSucursalNoExiste_SinLlamarAlInventario(string codigo)
    {
        var inventario = await Inventario(ActorDePrueba.DeAdministradorCentral()).Consultar(new ConsultaDeInventarioEnPantalla(codigo));

        Assert.Equal(CategoriaDeError.NoEncontrado, inventario.Error!.Categoria);
        Assert.Empty(_inventario.Llamadas);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-03")]
    public async Task LaSucursalPropiaEscritaConMayusculasNoExiste_SinLlamarANadieNiDenegar()
    {
        var resumen = await Resumen().Consultar("Ayacucho");

        Assert.Equal(CategoriaDeError.NoEncontrado, resumen.Error!.Categoria);
        Assert.Empty(_inventario.Llamadas);
        Assert.Empty(_pedidos.Llamadas);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Fact]
    public async Task ElInventarioListaPaginasDe20ConTituloYVendidas_YLaDesconocidaSinFicha()
    {
        var conocida = _catalogo.Sembrar("Los ríos profundos");
        var desconocida = Guid.NewGuid();
        FiltroDeExistenciasDeGestion? pedido = null;
        _inventario.Existencias = (_, f) =>
        {
            pedido = f;
            return Pagina<ExistenciaDeGestion>([Existencia(conocida, 5, 1, vendidas: 2), Existencia(desconocida, 3, 0, vendidas: null)], total: 25, pagina: 2);
        };

        var pantalla = (await Inventario(ActorDePrueba.DeAdministradorCentral()).Consultar(new ConsultaDeInventarioEnPantalla("ayacucho", "  ", Pagina: 2))).Valor;

        Assert.Equal(new FiltroDeExistenciasDeGestion(Pagina: 2), pedido);
        Assert.Equal(EstadoDeLaBusqueda.SinTexto, pantalla.Busqueda);
        Assert.Equal(new SucursalEnPantalla("ayacucho", "Ayacucho"), pantalla.Sucursal);
        var pagina = pantalla.Existencias.Valor;
        Assert.Equal((2, 20, 25), (pagina.Pagina, pagina.Tamano, pagina.Total));
        Assert.Equal(new FilaDeInventario(new LibroEnPantalla(conocida, new FichaEnPantalla("Los ríos profundos", "Autora", "9786120000000", false)), 5, 1, 4, 2, EstadoDeStockDeGestion.Normal), pagina.Elementos[0]);
        Assert.Equal(new FilaDeInventario(new LibroEnPantalla(desconocida, null), 3, 0, 3, null, EstadoDeStockDeGestion.Normal), pagina.Elementos[1]);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-08")]
    public async Task LaBusquedaPideLasExistenciasDeLasCoincidenciasCombinadasConElEstado_TambienDeUnaDadaDeBaja()
    {
        var baja = _catalogo.Sembrar("Conversación en La Catedral", dadaDeBaja: true);
        _catalogo.Sembrar("Redoble por Rancas");
        FiltroDeExistenciasDeGestion? pedido = null;
        _inventario.Existencias = (_, f) =>
        {
            pedido = f;
            return Pagina<ExistenciaDeGestion>([Existencia(baja, 1, 0, EstadoDeStockDeGestion.Bajo)]);
        };

        var pantalla = (await Inventario().Consultar(new ConsultaDeInventarioEnPantalla("ayacucho", " Catedral ", EstadoDeStockDeGestion.Bajo))).Valor;

        Assert.Equal(["Catedral"], _catalogo.Busquedas);
        Assert.Equal([baja], pedido!.EdicionIds);
        Assert.Equal(EstadoDeStockDeGestion.Bajo, pedido.Estado);
        Assert.Equal(EstadoDeLaBusqueda.Completa, pantalla.Busqueda);
        Assert.True(Assert.Single(pantalla.Existencias.Valor.Elementos).Libro.Ficha!.DadaDeBaja);
        // La ficha ya vino con la búsqueda: no se pide dos veces.
        Assert.Empty(_catalogo.Lotes);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-08")]
    public async Task ConMasDe50CoincidenciasSeBuscaEnLasPrimeras50PorTituloYSeAvisa()
    {
        var ids = Enumerable.Range(0, 60).Select(i => _catalogo.Sembrar($"Tradiciones {i:00}")).ToList();
        FiltroDeExistenciasDeGestion? pedido = null;
        _inventario.Existencias = (_, f) =>
        {
            pedido = f;
            return Pagina<ExistenciaDeGestion>([]);
        };

        var pantalla = (await Inventario().Consultar(new ConsultaDeInventarioEnPantalla("ayacucho", "Tradiciones"))).Valor;

        Assert.Equal(ids.Take(50), pedido!.EdicionIds);
        Assert.Equal(EstadoDeLaBusqueda.Recortada, pantalla.Busqueda);
    }

    [Fact]
    public async Task SinCoincidenciasNoSeConsultaElInventario()
    {
        var pantalla = (await Inventario().Consultar(new ConsultaDeInventarioEnPantalla("ayacucho", "nada de esto"))).Valor;

        Assert.Equal(EstadoDeLaBusqueda.SinCoincidencias, pantalla.Busqueda);
        Assert.Empty(pantalla.Existencias.Valor.Elementos);
        Assert.Empty(_inventario.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    public async Task ElTextoBuscadoSeSaneaAntesDeBuscar_YUnoDeMasDe100SeExplicaSinBuscar()
    {
        await Inventario().Consultar(new ConsultaDeInventarioEnPantalla("ayacucho", "\u0007 ríos\r\n"));
        var largo = await Inventario().Consultar(new ConsultaDeInventarioEnPantalla("ayacucho", new string('a', 101)));

        var buscado = Assert.Single(_catalogo.Busquedas);
        Assert.Equal("ríos", buscado);
        Assert.Equal([CamposDeEdicion.Titulo | CamposDeEdicion.Autor | CamposDeEdicion.Isbn], _catalogo.Campos);
        Assert.Equal((CategoriaDeError.Validacion, "texto"), (largo.Error!.Categoria, Assert.Single(largo.Error.Errores).Campo));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConElCatalogoCaidoLaBusquedaYLasExistenciasNoEstanDisponibles_SinDecirSinCoincidencias()
    {
        _catalogo.Caido = true;

        var pantalla = (await Inventario().Consultar(new ConsultaDeInventarioEnPantalla("ayacucho", "Catedral"))).Valor;

        Assert.Equal(EstadoDeLaBusqueda.NoDisponible, pantalla.Busqueda);
        Assert.Equal(EstadoDeBloque.NoDisponible, pantalla.Existencias.Estado);
        Assert.Empty(_inventario.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task SinCatalogoNiListaDeSucursalesElInventarioSigueConSusCifras()
    {
        var edicion = Guid.NewGuid();
        _catalogo.Caido = true;
        _sucursales.Sucursales = null;
        _inventario.Existencias = (_, _) => Pagina<ExistenciaDeGestion>([Existencia(edicion, 5, 1)]);

        var pantalla = (await Inventario().Consultar(new ConsultaDeInventarioEnPantalla("ayacucho"))).Valor;

        Assert.Equal(new SucursalEnPantalla("ayacucho", null), pantalla.Sucursal);
        Assert.Equal(new LibroEnPantalla(edicion, null), Assert.Single(pantalla.Existencias.Valor.Elementos).Libro);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConElInventarioCaidoElInventarioNoEstaDisponible()
    {
        var pantalla = (await Inventario().Consultar(new ConsultaDeInventarioEnPantalla("ayacucho"))).Valor;

        Assert.Equal(EstadoDeBloque.NoDisponible, pantalla.Existencias.Estado);
    }

    private static ActorDePrueba Quien(string quien) => quien switch
    {
        "otra-sucursal" => ActorDePrueba.DeEncargadoDe(IdentificadorDeSucursal.DesdeCodigo("cusco")!.Value),
        "sin-sucursal" => ActorDePrueba.DeEncargadoDe(Guid.Empty),
        "administracion" => ActorDePrueba.DeAdministradorCentral(),
        "logistica" => ActorDePrueba.DePersonalDeLogistica(),
        "cliente" => ActorDePrueba.DeCliente(),
        "sin-contexto" => ActorDePrueba.SinContexto(),
        _ => ActorDePrueba.Anonimo(),
    };
}
