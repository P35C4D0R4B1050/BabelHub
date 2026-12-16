using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Plataforma;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>ecommerce-indicadores</c> T11: la composición de los seis grupos (KPI-02, KPI-08, KPI-09, KPI-10, KPI-12, KPI-13, KPI-21, KPI-22, KPI-23).</summary>
public sealed class IndicadoresDeLaWebTests
{
    /// <summary>El 28 de noviembre de 2026 a las 20:00 en Lima.</summary>
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 1, 0, 0, TimeSpan.Zero);

    private static readonly Guid Ayacucho = IdentificadorDeSucursal.DesdeCodigo("ayacucho")!.Value;

    private readonly InventarioDeGestionFalso _inventario = new();
    private readonly SucursalesDeLaGestionFalsas _sucursales = new();
    private readonly CifrasDePagosFalsas _pagos = new();
    private readonly CifrasDeVentasFalsas _ventas = new();
    private readonly CatalogoDeLosIndicadores _catalogo = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();
    private TimeSpan _plazo = TimeSpan.FromSeconds(10);
    private readonly TemporizadorManual _temporizador = new();
    private readonly AuditoriaDeLosIndicadores _auditoria = new();

    public IndicadoresDeLaWebTests()
    {
        _inventario.Fuente = c => ResultadoDelInventario<FuenteConTotales>.ConValor(new FuenteConTotales(c, "Nombre " + c, c, false, 10, 2, 8, "987654321"));
        _inventario.ResumenDeTraslados = (_, _, _) => ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>.ConValor([]);
    }

    private IIndicadores Caso(ActorDePrueba? actor = null)
    {
        IndicadoresDeLaWeb? caso = null;
        caso = new IndicadoresDeLaWeb(
            new AutorizadorDeLaGestion(actor ?? ActorDePrueba.DeAdministradorCentral(), _denegaciones), _sucursales, _inventario, _pagos, _pagos, _ventas, _catalogo,
            new AlcanceDirecto(() => caso!), new OpcionesDeIndicadores(_plazo), new RelojFijo(Ahora), _auditoria, _temporizador);
        return caso;
    }

    /// <summary>Solo evita que una prueba rota se quede colgada: el plazo que se comprueba lo mueve <see cref="TemporizadorManual"/>, no el reloj del equipo.</summary>
    private static readonly TimeSpan MargenContraCuelgues = TimeSpan.FromSeconds(60);

    private static ActorDePrueba Encargado() => ActorDePrueba.DeEncargadoDe(Ayacucho);

    private async Task<IndicadoresEnPantalla> Red(string? sucursal = null, string? periodo = null) =>
        (await Caso().Consultar(new ConsultaDeIndicadores(null, sucursal, periodo))).Valor;

    private static (string Fila, int Unidades, decimal Importe) Resumida(VentaEnPantalla v) => (v.Fila.Sucursal?.Codigo ?? v.Fila.Tipo.ToString(), v.Unidades, v.Importe);

    [Fact]
    [Trait("Criterio", "AC-KPI-13")]
    public async Task SinMovimientoHayCerosEnCadaSucursalConocida_YElAvisoDeSinMovimiento()
    {
        var pantalla = await Red();

        Assert.Equal((30, new DateOnly(2026, 10, 30), new DateOnly(2026, 11, 28)), (pantalla.Periodo.Dias, pantalla.Periodo.Desde, pantalla.Periodo.Hasta));
        Assert.Equal((Ahora, false), (pantalla.CalculadoEn, pantalla.FaltanNombresOSucursales));
        Assert.Null(pantalla.Sucursal);
        Assert.Equal(["ayacucho", "cusco", "lima"], pantalla.Sucursales!.Select(s => s.Codigo));
        var ventas = pantalla.Ventas.Valor;
        Assert.Equal([("ayacucho", 0, 0m), ("cusco", 0, 0m), ("lima", 0, 0m), ("Digitales", 0, 0m), ("SinSucursal", 0, 0m)], ventas.Filas.Select(Resumida));
        Assert.True(ventas.SinMovimiento && pantalla.Pedidos.Valor.SinMovimiento && pantalla.Titulos.Valor.SinMovimiento && pantalla.Traslados.Valor.SinMovimiento && pantalla.Reembolsos.Valor.SinMovimiento);
        Assert.Equal(Enum.GetValues<EstadoVisibleDelPedido>().Length, pantalla.Pedidos.Valor.Estados.Count);
        Assert.Equal(3 * Enum.GetValues<EstadoDeTrasladoDeGestion>().Length, pantalla.Traslados.Valor.PorSucursal.Count);
        Assert.Equal(["ayacucho", "cusco", "lima", null, null, null, null], pantalla.Reembolsos.Valor.Filas.Select(f => f.Fila.Sucursal?.Codigo));
        // El periodo llega a las fuentes desde la medianoche de Lima del primer día hasta la del día siguiente a hoy.
        Assert.All(_pagos.Periodos, p => Assert.Equal((new DateTimeOffset(2026, 10, 30, 5, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 11, 29, 5, 0, 0, TimeSpan.Zero)), (p.Desde.ToUniversalTime(), p.Hasta.ToUniversalTime())));
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-08")]
    public async Task LaRedComponeVentasPedidosYTitulosPorObraEnLotesDe50()
    {
        var obra = Guid.NewGuid();
        var ediciones = Enumerable.Range(0, 60).Select(_ => Guid.NewGuid()).ToList();
        _catalogo.Obras[ediciones[0]] = obra;
        _catalogo.Obras[ediciones[1]] = obra;
        var porEdicion = ediciones.Select((id, i) => new VentaDeUnaEdicion(id, i == 1, i < 2 ? 5 : 1, 10m, i == 1 ? "La obra, título nuevo" : $"Libro {i:00}", Ahora.AddDays(i == 1 ? -1 : -2))).ToList();
        _ventas.ResponderVentas = _ => new VentasDeLosCobros(
            [new VentaPorSucursal("ayacucho", false, 3, 90m), new VentaPorSucursal("sede-sin-lista", false, 1, 5m), new VentaPorSucursal(null, true, 2, 40m), new VentaPorSucursal(null, false, 1, 7m)], 10m, porEdicion);
        _ventas.Estados.Add(new PedidosEnUnEstado(EstadoVisibleDelPedido.Entregado, 4));
        _pagos.Cobros.Add(new CobroAprobado(Guid.NewGuid(), Ahora));

        var pantalla = await Red();

        var ventas = pantalla.Ventas.Valor;
        Assert.Equal(
            [("ayacucho", 3, 90m), ("cusco", 0, 0m), ("lima", 0, 0m), ("sede-sin-lista", 1, 5m), ("Digitales", 2, 40m), ("SinSucursal", 1, 7m)], ventas.Filas.Select(Resumida));
        Assert.Equal((7, 142m, 10m, false), (ventas.Unidades, ventas.Importe, ventas.Envio!.Value, ventas.SinMovimiento));
        Assert.Equal([new TotalPorFormato(FormatoDeCifras.Impreso, 5, 102m), new TotalPorFormato(FormatoDeCifras.Digital, 2, 40m)], ventas.PorFormato);
        Assert.Equal((4, 4), (pantalla.Pedidos.Valor.Total, pantalla.Pedidos.Valor.Estados.Single(e => e.Estado == EstadoVisibleDelPedido.Entregado).Pedidos));
        Assert.Equal([50, 10], _catalogo.Lotes);
        var primero = pantalla.Titulos.Valor.Titulos[0];
        Assert.Equal(new TituloMasVendidoEnPantalla(1, "La obra, título nuevo", 10, 20m), primero);
        Assert.Equal(20, pantalla.Titulos.Valor.Titulos.Count);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-09")]
    [Trait("Criterio", "AC-KPI-10")]
    public async Task ElStockEsElDeCadaSucursalConSuTotal_YLosTrasladosPorEstadoYSucursal()
    {
        _inventario.ResumenDeTraslados = (_, _, _) => ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>.ConValor(
            [new("ayacucho", EstadoDeTrasladoDeGestion.Recibido, 0, 3), new("lima", EstadoDeTrasladoDeGestion.Recibido, 3, 0)]);

        var red = await Red(periodo: "7");

        Assert.Equal(["Nombre ayacucho", "Nombre cusco", "Nombre lima"], _sucursales.Sucursales!.Select(s => "Nombre " + s.Codigo));
        Assert.Equal(new TotalesDeStock(30, 6, 24), red.Stock.Valor.Total);
        Assert.Equal(["Ayacucho", "Cusco", "Lima"], red.Stock.Valor.Sucursales.Select(s => s.Sucursal.Nombre));
        Assert.Equal(3, red.Traslados.Valor.PorEstado.Single(e => e.Estado == EstadoDeTrasladoDeGestion.Recibido).Traslados);
        Assert.Equal(new TrasladosDeSucursalEnCifras(new SucursalEnPantalla("ayacucho", "Ayacucho"), EstadoDeTrasladoDeGestion.Recibido, 0, 3),
            red.Traslados.Valor.PorSucursal.Single(f => f.Sucursal.Codigo == "ayacucho" && f.Estado == EstadoDeTrasladoDeGestion.Recibido));
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-02")]
    public async Task ElEncargadoSoloRecibeLasCifrasDeSuSucursal_YSusCobrosSoloSirvenParaSusVentas()
    {
        var propia = Guid.NewGuid();
        var ajena = Guid.NewGuid();
        _pagos.Cobros.Add(new CobroAprobado(Guid.NewGuid(), Ahora));
        _pagos.Reembolsos.Add(new ReembolsoCompletado(Guid.NewGuid(), false, 38m, 8m, [new LineaAReembolsar(propia, 10m), new LineaAReembolsar(ajena, 20m)]));
        _pagos.Reembolsos.Add(new ReembolsoCompletado(Guid.NewGuid(), true, 99m, 0m, []));
        _ventas.Lineas.AddRange([new LineaClasificada(propia, "ayacucho", false), new LineaClasificada(ajena, "cusco", false)]);
        _ventas.ResponderVentas = s => new VentasDeLosCobros([new VentaPorSucursal(s, false, 2, 20m)], null, []);
        _inventario.ResumenDeTraslados = (_, _, s) => ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>.ConValor([new(s!, EstadoDeTrasladoDeGestion.Solicitado, 1, 2)]);

        var pantalla = (await Caso(Encargado()).Consultar(new ConsultaDeIndicadores("ayacucho"))).Valor;

        Assert.Equal(new SucursalEnPantalla("ayacucho", "Ayacucho"), pantalla.Sucursal);
        Assert.Null(pantalla.Sucursales);
        var ventas = pantalla.Ventas.Valor;
        Assert.Equal([("ayacucho", 2, 20m)], ventas.Filas.Select(Resumida));
        Assert.Null(ventas.Envio);
        Assert.Empty(ventas.PorFormato);
        var reembolsos = pantalla.Reembolsos.Valor;
        Assert.Equal((1, 10m, false), (reembolsos.Total, reembolsos.Importe, reembolsos.FilasPuedenRepetir));
        Assert.Equal(("ayacucho", 1, 10m), (Assert.Single(reembolsos.Filas).Fila.Sucursal!.Codigo, reembolsos.Filas[0].Reembolsos, reembolsos.Filas[0].Importe));
        Assert.Equal(3, pantalla.Traslados.Valor.PorEstado.Single(e => e.Estado == EstadoDeTrasladoDeGestion.Solicitado).Traslados);
        Assert.Equal("ayacucho", Assert.Single(pantalla.Stock.Valor.Sucursales).Sucursal.Codigo);
        Assert.Equal(["fuente ayacucho", "resumen-de-traslados ayacucho"], _inventario.Llamadas.Order());
        Assert.All(_ventas.Llamadas, l => Assert.Contains("ayacucho", l, StringComparison.Ordinal));
        Assert.Empty(_denegaciones.Eventos);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-02")]
    [InlineData("encargado", "cusco", null, CategoriaDeError.Prohibido)]
    [InlineData("encargado", null, null, CategoriaDeError.Prohibido)]
    [InlineData("encargado", "ayacucho", "cusco", CategoriaDeError.Prohibido)]
    [InlineData("sin-sucursal", "ayacucho", null, CategoriaDeError.Prohibido)]
    [InlineData("administracion", "ayacucho", null, CategoriaDeError.Prohibido)]
    [InlineData("logistica", null, null, CategoriaDeError.Prohibido)]
    [InlineData("logistica", "ayacucho", null, CategoriaDeError.Prohibido)]
    [InlineData("cliente", null, null, CategoriaDeError.Prohibido)]
    [InlineData("visitante", null, null, CategoriaDeError.NoAutenticado)]
    public async Task NadieMasVeCifrasNiLasDescarga_ConUnSoloEventoYSinLlamarANadie(string quien, string? pantalla, string? sucursal, CategoriaDeError categoria)
    {
        var actor = quien switch
        {
            "encargado" => Encargado(),
            "sin-sucursal" => ActorDePrueba.DeEncargadoDe(Guid.Empty),
            "administracion" => ActorDePrueba.DeAdministradorCentral(),
            "logistica" => ActorDePrueba.DePersonalDeLogistica(),
            "cliente" => ActorDePrueba.DeCliente(),
            _ => ActorDePrueba.Anonimo(),
        };

        var resultado = await Caso(actor).Consultar(new ConsultaDeIndicadores(pantalla, sucursal, "15"));

        Assert.Equal(categoria, resultado.Error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
        Assert.Empty(_inventario.Llamadas);
        Assert.Empty(_pagos.Periodos);
        Assert.Empty(_ventas.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-22")]
    [InlineData(null, "15", "periodo")]
    [InlineData("puno", null, "sucursal")]
    [InlineData("../x", null, "sucursal")]
    [InlineData("Ayacucho", null, "sucursal")]
    public async Task UnPeriodoOUnaSucursalQueNoValenSeRechazanSinCalcular(string? sucursal, string? periodo, string campo)
    {
        var resultado = await Caso().Consultar(new ConsultaDeIndicadores(null, sucursal, periodo));

        Assert.Equal((CategoriaDeError.Validacion, campo), (resultado.Error!.Categoria, Assert.Single(resultado.Error.Errores).Campo));
        Assert.Empty(_pagos.Periodos);
        Assert.Empty(_ventas.Llamadas);
        Assert.Empty(_inventario.Llamadas);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-12")]
    public async Task ConElStockCaidoSoloFaltanStockYTraslados_YUnaSucursalQueFallaNoDejaCifrasParciales()
    {
        _inventario.Fuente = c => c == "cusco" ? ResultadoDelInventario<FuenteConTotales>.SinRespuesta : ResultadoDelInventario<FuenteConTotales>.ConValor(new FuenteConTotales(c, c, c, false, 1, 0, 1));
        _inventario.ResumenDeTraslados = null;

        var pantalla = await Red();

        Assert.Equal((EstadoDeBloque.NoDisponible, EstadoDeBloque.NoDisponible), (pantalla.Stock.Estado, pantalla.Traslados.Estado));
        Assert.True(pantalla.Ventas.Disponible && pantalla.Pedidos.Disponible && pantalla.Titulos.Disponible && pantalla.Reembolsos.Disponible);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-12")]
    [InlineData("pagos", false, true, false, false)]
    [InlineData("pedidos", false, false, false, false)]
    [InlineData("catalogo", true, true, false, true)]
    public async Task CadaFuenteCaidaDejaSinCifrasSoloSusGrupos(string caida, bool ventas, bool pedidos, bool titulos, bool reembolsos)
    {
        _pagos.Caido = caida == "pagos";
        _ventas.Caido = caida == "pedidos";
        _catalogo.Caido = caida == "catalogo";
        var edicion = Guid.NewGuid();
        var linea = Guid.NewGuid();
        _ventas.ResponderVentas = _ => new VentasDeLosCobros([], 0m, [new VentaDeUnaEdicion(edicion, false, 1, 1m, "x", Ahora)]);
        _pagos.Reembolsos.Add(new ReembolsoCompletado(Guid.NewGuid(), false, 1m, 0m, [new LineaAReembolsar(linea, 1m)]));

        var pantalla = await Red();

        // Con Pedidos caído, un reembolso con líneas no se puede repartir.
        Assert.Equal((ventas, pedidos, titulos, reembolsos), (pantalla.Ventas.Disponible, pantalla.Pedidos.Disponible, pantalla.Titulos.Disponible, pantalla.Reembolsos.Disponible));
        Assert.True(pantalla.Stock.Disponible && pantalla.Traslados.Disponible);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-21")]
    public async Task SinLaListaSeVenPorCodigoLasSucursalesConCifras_YSoloEsasSePuedenElegir()
    {
        _sucursales.Sucursales = null;
        _ventas.ResponderVentas = _ => new VentasDeLosCobros([new VentaPorSucursal("lima", false, 1, 5m)], 0m, []);
        var linea = Guid.NewGuid();
        _pagos.Reembolsos.Add(new ReembolsoCompletado(Guid.NewGuid(), false, 2m, 0m, [new LineaAReembolsar(linea, 2m)]));
        _ventas.Lineas.Add(new LineaClasificada(linea, "cusco", false));

        var pantalla = await Red();

        Assert.True(pantalla.FaltanNombresOSucursales);
        Assert.Equal([("lima", 1, 5m), ("Digitales", 0, 0m), ("SinSucursal", 0, 0m)], pantalla.Ventas.Valor.Filas.Select(Resumida));
        Assert.Null(pantalla.Ventas.Valor.Filas[0].Fila.Sucursal!.Nombre);
        Assert.Equal(5m, pantalla.Ventas.Valor.Importe);
        Assert.Equal(["cusco", "lima"], pantalla.Sucursales!.Select(s => s.Codigo));
        Assert.Equal(EstadoDeBloque.NoDisponible, pantalla.Stock.Estado);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-21")]
    public async Task SinLaListaUnaSucursalPedidaSinNingunaCifraNoEstaDisponible_NuncaEnCeros()
    {
        _sucursales.Sucursales = null;
        _inventario.Fuente = _ => ResultadoDelInventario<FuenteConTotales>.Rechazo(404, "INV-NO-ENCONTRADO");

        var pantalla = await Red("puno");

        EstadoDeBloque[] estados = [pantalla.Ventas.Estado, pantalla.Pedidos.Estado, pantalla.Titulos.Estado, pantalla.Stock.Estado, pantalla.Traslados.Estado, pantalla.Reembolsos.Estado];
        Assert.All(estados, e => Assert.Equal(EstadoDeBloque.NoDisponible, e));
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-23")]
    public async Task UnGrupoQueNoRespondeVenceSuPlazo_UnLimiteSeVeConSuEspera_YLoDemasSeVe()
    {
        var nunca = new TaskCompletionSource();
        _ventas.RetenerVentas = nunca.Task;
        _inventario.ResumenDeTraslados = (_, _, _) => ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>.Limitada("INV-LIMITE-EXCEDIDO") with { Limite = new RechazoPorLimiteDelInventario("por-usuario", 35, Ahora) };

        var consulta = Red();
        _temporizador.Avanzar(_plazo - TimeSpan.FromMilliseconds(1));
        Assert.False(consulta.IsCompleted);
        _temporizador.Avanzar(TimeSpan.FromMilliseconds(1));
        var pantalla = await consulta.WaitAsync(MargenContraCuelgues);
        nunca.SetResult();

        Assert.Equal((EstadoDeBloque.NoDisponible, EstadoDeBloque.NoDisponible), (pantalla.Ventas.Estado, pantalla.Titulos.Estado));
        Assert.Equal((EstadoDeBloque.Limitado, 35), (pantalla.Traslados.Estado, pantalla.Traslados.EsperaEnSegundos!.Value));
        Assert.True(pantalla.Pedidos.Disponible && pantalla.Stock.Disponible && pantalla.Reembolsos.Disponible);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-23")]
    public async Task LaEsperaDeLaListaCuentaDentroDelPlazoDeLaPagina()
    {
        var nunca = new TaskCompletionSource();
        _sucursales.Retener = nunca.Task;
        _ventas.RetenerVentas = nunca.Task;
        var parteDeLaLista = _plazo / 5;

        var consulta = Red();
        _temporizador.Avanzar(parteDeLaLista - TimeSpan.FromMilliseconds(1));
        Assert.Empty(_ventas.Llamadas);
        _temporizador.Avanzar(TimeSpan.FromMilliseconds(1));
        // A la quinta parte del plazo se abandona la lista y empiezan los grupos.
        Assert.True(SpinWait.SpinUntil(() => _ventas.Anotadas > 0, MargenContraCuelgues), "Los grupos no empezaron al vencer la espera de la lista.");

        _temporizador.Avanzar(_plazo - parteDeLaLista - TimeSpan.FromMilliseconds(1));
        Assert.False(consulta.IsCompleted);
        _temporizador.Avanzar(TimeSpan.FromMilliseconds(1));
        // Si el plazo de la página empezara después de la lista, aquí no habría vencido y la consulta seguiría esperando.
        var pantalla = await consulta.WaitAsync(MargenContraCuelgues);
        nunca.SetResult();

        Assert.True(pantalla.FaltanNombresOSucursales && pantalla.Pedidos.Disponible);
        Assert.Equal(EstadoDeBloque.NoDisponible, pantalla.Ventas.Estado);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-24")]
    public async Task LosReembolsosDeLaRedSeRepartenPorFilas_ClasificandoPorLotesDe500_YUnoQueNoCuadraDejaElGrupoSinCifras()
    {
        var lineas = Enumerable.Range(0, 501).Select(_ => Guid.NewGuid()).ToList();
        _pagos.Reembolsos.Add(new ReembolsoCompletado(Guid.NewGuid(), false, 501m, 0m, [.. lineas.Select(l => new LineaAReembolsar(l, 1m))]));
        _pagos.Reembolsos.Add(new ReembolsoCompletado(Guid.NewGuid(), true, 40m, 0m, []));
        _ventas.Lineas.AddRange(lineas.Select(l => new LineaClasificada(l, "lima", false)));

        var bien = (await Red()).Reembolsos.Valor;
        _pagos.Reembolsos.Add(new ReembolsoCompletado(Guid.NewGuid(), false, 9m, 0m, []));
        var mal = (await Red()).Reembolsos;

        Assert.Equal([500, 1, 500, 1], _ventas.Lotes);
        Assert.Equal((2, 541m, true), (bien.Total, bien.Importe, bien.FilasPuedenRepetir));
        Assert.Equal(501m, bien.Filas.Single(f => f.Fila.Sucursal?.Codigo == "lima").Importe);
        Assert.Equal(40m, bien.Filas.Single(f => f.Fila.Tipo == TipoDeFilaDeCifras.SinPedido).Importe);
        Assert.Equal(bien.Importe, bien.Filas.Sum(f => f.Importe));
        Assert.Equal(EstadoDeBloque.NoDisponible, mal.Estado);
    }

    // ---------- Descarga (T12) ----------

    private static string TextoDe(ArchivoDeIndicadores archivo) => System.Text.Encoding.UTF8.GetString(archivo.Contenido.Span[3..]);

    [Fact]
    [Trait("Criterio", "AC-KPI-14")]
    public async Task ElArchivoNombraLosEstadosDelPedidoComoLaPantalla()
    {
        _ventas.Estados.Add(new PedidosEnUnEstado(EstadoVisibleDelPedido.Recibido, 2));

        var texto = TextoDe((await Caso().Descargar(new DescargaDeIndicadores(null, null, null, "pedidos"))).Valor);

        Assert.Contains("\"Recibido en la sucursal\",2", texto, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-14")]
    [InlineData("ventas", "\"Sucursal o fila\",\"Formato\",\"Unidades vendidas (sin descontar devoluciones)\",\"Importe (S/)\"")]
    [InlineData("pedidos", "\"Estado\",\"Pedidos\"")]
    [InlineData("titulos", "\"Puesto\",\"Título\",\"Unidades vendidas (sin descontar devoluciones)\",\"Importe (S/)\"")]
    [InlineData("stock", "\"Sucursal (stock actual, no depende del periodo)\",\"Físico\",\"Reservado\",\"Vendible\"")]
    [InlineData("traslados", "\"Sucursal\",\"Estado\",\"Como origen\",\"Como destino\"")]
    [InlineData("reembolsos", "\"Sucursal o fila\",\"Reembolsos\",\"Importe (S/)\"")]
    public async Task CadaGrupoSeDescargaConSusColumnasPeriodoAlcanceYHora_ComoAdministracionYComoEncargado(string grupo, string columnas)
    {
        var red = (await Caso().Descargar(new DescargaDeIndicadores(null, null, "7", grupo))).Valor;
        var sucursal = (await Caso(Encargado()).Descargar(new DescargaDeIndicadores("ayacucho", null, null, grupo))).Valor;

        Assert.Equal($"indicadores-{grupo}-red-20261122-20261128.csv", red.Nombre);
        Assert.Equal($"indicadores-{grupo}-ayacucho-20261030-20261128.csv", sucursal.Nombre);
        Assert.Equal([0xEF, 0xBB, 0xBF], red.Contenido.Span[..3].ToArray().Select(b => (int)b));
        Assert.StartsWith("\"Periodo\",\"22/11/2026 al 28/11/2026\"\r\n\"Alcance\",\"Toda la red\"\r\n\"Calculado\",\"28/11/2026 20:00 (hora de Lima)\"\r\n", TextoDe(red), StringComparison.Ordinal);
        Assert.Contains(columnas, TextoDe(red), StringComparison.Ordinal);
        Assert.Contains("\"Alcance\",\"Sucursal Ayacucho (ayacucho)\"", TextoDe(sucursal), StringComparison.Ordinal);
        Assert.DoesNotContain("cusco", TextoDe(sucursal), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("987654321", TextoDe(red) + TextoDe(sucursal), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-14")]
    public async Task ElArchivoDeVentasCoincideConLaPantalla()
    {
        _ventas.ResponderVentas = _ => new VentasDeLosCobros([new VentaPorSucursal("lima", false, 3, 90.5m), new VentaPorSucursal(null, true, 1, 20m)], 10m, []);

        var pantalla = await Red();
        var texto = TextoDe((await Caso().Descargar(new DescargaDeIndicadores(null, null, null, "ventas"))).Valor);

        Assert.Equal(110.5m, pantalla.Ventas.Valor.Importe);
        Assert.Contains("\"Lima (lima)\",\"Impreso\",3,90.50\r\n", texto, StringComparison.Ordinal);
        Assert.Contains("\"Total\",\"Todos\",4,110.50\r\n", texto, StringComparison.Ordinal);
        Assert.Contains("\"Total por formato\",\"Digital\",1,20.00\r\n", texto, StringComparison.Ordinal);
        Assert.EndsWith("\"Costo de envío (aparte de las ventas)\",\"\",,10.00\r\n", texto, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-16")]
    [Trait("Criterio", "AC-KPI-17")]
    public async Task UnaDescargaEntregadaDejaUnRegistroConElGrupoElAlcanceYElPeriodo_SinCifras()
    {
        await Caso(Encargado()).Descargar(new DescargaDeIndicadores("ayacucho", null, "90", "stock"));

        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal(BabelHub.Ecommerce.Application.Auditoria.AccionesAuditables.IndicadoresDescargados, registro.Accion);
        Assert.Equal(Ayacucho, registro.SucursalOrigen);
        Assert.Equal(
            new Dictionary<string, string?> { ["grupo"] = "stock", ["alcance"] = "ayacucho", ["dias"] = "90", ["desde"] = "2026-08-31", ["hasta"] = "2026-11-28" }, registro.Detalle);
        Assert.Null(registro.ObjetoId);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-16")]
    public async Task ConLaAuditoriaCaidaNoSeEntregaNada()
    {
        _auditoria.Caida = true;

        var resultado = await Caso().Descargar(new DescargaDeIndicadores(null, null, null, "ventas"));

        Assert.Equal(CategoriaDeError.NoDisponible, resultado.Error!.Categoria);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-18")]
    public async Task UnGrupoNoDisponibleOLimitadoNoEntregaArchivoNiDejaRegistro()
    {
        _inventario.Fuente = _ => ResultadoDelInventario<FuenteConTotales>.SinRespuesta;
        _inventario.ResumenDeTraslados = (_, _, _) => ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>.Limitada("INV-LIMITE-EXCEDIDO") with { Limite = new RechazoPorLimiteDelInventario("por-usuario", 35, Ahora) };

        var stock = await Caso().Descargar(new DescargaDeIndicadores(null, null, null, "stock"));
        var traslados = await Caso().Descargar(new DescargaDeIndicadores(null, null, null, "traslados"));

        Assert.Equal(CategoriaDeError.NoDisponible, stock.Error!.Categoria);
        Assert.Equal((CategoriaDeError.Limite, "35"), (traslados.Error!.Categoria, Assert.Single(traslados.Error.Errores).Clave));
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-21")]
    public async Task SinLaListaElArchivoDiceQueFaltan_YUnaSucursalPedidaSinCifrasNoTieneArchivo()
    {
        _sucursales.Sucursales = null;
        _ventas.ResponderVentas = s => new VentasDeLosCobros(s is null or "lima" ? [new VentaPorSucursal("lima", false, 1, 5m)] : [], s is null ? 0m : null, []);

        var red = (await Caso().Descargar(new DescargaDeIndicadores(null, null, null, "ventas"))).Valor;
        var conCifras = await Caso().Descargar(new DescargaDeIndicadores(null, "lima", null, "ventas"));
        var sinCifras = await Caso().Descargar(new DescargaDeIndicadores(null, "puno", null, "ventas"));

        Assert.Contains("lista de sucursales no disponible", TextoDe(red), StringComparison.Ordinal);
        Assert.Contains("\"lima\",\"Impreso\",1,5.00", TextoDe(red), StringComparison.Ordinal);
        Assert.True(conCifras.EsExito);
        Assert.Equal(CategoriaDeError.NoDisponible, sinCifras.Error!.Categoria);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-21")]
    public async Task SinLaListaLaDescargaSigueLaMismaReglaQueLaPantalla()
    {
        _sucursales.Sucursales = null;
        // «lima» tiene ventas y ningún traslado; «puno», traslados y ninguna venta, pedido ni reembolso.
        _ventas.ResponderVentas = s => new VentasDeLosCobros(s is "lima" ? [new VentaPorSucursal("lima", false, 1, 5m)] : [], null, []);
        _inventario.ResumenDeTraslados = (_, _, s) => ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>.ConValor(
            s == "puno" ? [new FilaDeResumenDeTraslados("puno", EstadoDeTrasladoDeGestion.EnTransito, 2, 0)] : []);

        var trasladosDeLima = await Caso().Descargar(new DescargaDeIndicadores(null, "lima", null, "traslados"));
        var trasladosDePuno = await Caso().Descargar(new DescargaDeIndicadores(null, "puno", null, "traslados"));
        var stockDePuno = await Caso().Descargar(new DescargaDeIndicadores(null, "puno", null, "stock"));

        Assert.True(trasladosDeLima.EsExito);
        Assert.Equal(CategoriaDeError.NoDisponible, trasladosDePuno.Error!.Categoria);
        // La pantalla muestra el stock que el Inventario reconoce aunque falte la lista: la descarga también.
        Assert.True(stockDePuno.EsExito);
        Assert.Equal(2, _auditoria.Registros.Count);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-22")]
    [InlineData(null, null, "compras", "grupo")]
    [InlineData(null, null, null, "grupo")]
    [InlineData(null, "15", "ventas", "periodo")]
    [InlineData("puno", null, "ventas", "sucursal")]
    public async Task UnaDescargaInvalidaSeRechazaSinCalcularNiRegistrar(string? sucursal, string? periodo, string? grupo, string campo)
    {
        var resultado = await Caso().Descargar(new DescargaDeIndicadores(null, sucursal, periodo, grupo));

        Assert.Equal((CategoriaDeError.Validacion, campo), (resultado.Error!.Categoria, Assert.Single(resultado.Error.Errores).Campo));
        Assert.Empty(_pagos.Periodos);
        Assert.Empty(_ventas.Llamadas);
        Assert.Empty(_auditoria.Registros);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-02")]
    [InlineData("encargado", "cusco")]
    [InlineData("encargado", null)]
    [InlineData("logistica", null)]
    [InlineData("cliente", null)]
    public async Task NadieMasDescarga_ConUnSoloEvento(string quien, string? pantalla)
    {
        var actor = quien == "encargado" ? Encargado() : quien == "logistica" ? ActorDePrueba.DePersonalDeLogistica() : ActorDePrueba.DeCliente();

        var resultado = await Caso(actor).Descargar(new DescargaDeIndicadores(pantalla, null, null, "ventas"));

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
        Assert.Empty(_pagos.Periodos);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-02")]
    public async Task SiUnModuloNiegaElPermisoNoSeMuestraNada()
    {
        _pagos.Falla = new ErrorDeAplicacion(CategoriaDeError.Prohibido, "prohibido");

        var resultado = await Caso().Consultar(new ConsultaDeIndicadores(null));

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
    }
}
