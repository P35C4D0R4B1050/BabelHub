using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Soporte;
using Accion = BabelHub.Ecommerce.Application.Web.AccionDeTraslado;
using Estado = BabelHub.Ecommerce.Application.Plataforma.EstadoDeTrasladoDeGestion;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>web-paneles-de-gestion</c> T15: la composición de los traslados (PNL-03, PNL-14 a PNL-17, PNL-19, PNL-23, PNL-24, PNL-29, PNL-30).</summary>
public sealed class TrasladosDeLaGestionTests
{
    private static readonly Guid Ayacucho = IdentificadorDeSucursal.DesdeCodigo("ayacucho")!.Value;
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private readonly InventarioDeGestionFalso _inventario = new();
    private readonly EdicionesDeGestionFalsas _catalogo = new();
    private readonly SucursalesDeLaGestionFalsas _sucursales = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();

    private TrasladosDeLaGestion Caso(ActorDePrueba actor) => new(new AutorizadorDeLaGestion(actor, _denegaciones), _inventario, _catalogo, _sucursales);

    private static ActorDePrueba Quien(string quien) => quien switch
    {
        "encargado" => ActorDePrueba.DeEncargadoDe(Ayacucho),
        "encargado-de-cusco" => ActorDePrueba.DeEncargadoDe(IdentificadorDeSucursal.DesdeCodigo("cusco")!.Value),
        "logistica" => ActorDePrueba.DePersonalDeLogistica(),
        "administracion" => ActorDePrueba.DeAdministradorCentral(),
        "cliente" => ActorDePrueba.DeCliente(),
        _ => ActorDePrueba.Anonimo(),
    };

    private static TrasladoDeGestion Traslado(Estado estado, string origen = "ayacucho", string destino = "cusco", bool vinculado = false, Guid? id = null, Guid? edicion = null) =>
        new(id ?? Guid.NewGuid(), 42, edicion ?? Guid.NewGuid(), 2, origen, destino, estado, "reposición", null, vinculado ? Guid.NewGuid() : null, false, null, Ahora, null);

    private static ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>> Pagina(params TrasladoDeGestion[] traslados) =>
        ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>.ConValor(new PaginaDeGestion<TrasladoDeGestion>(traslados, 1, 20, traslados.Length));

    // ---------- Acciones ofrecidas (PNL-15) ----------

    [Theory]
    [Trait("Criterio", "AC-PNL-15")]
    [InlineData("encargado", Estado.Solicitado, "saliente", false, new[] { Accion.Aprobar, Accion.Rechazar, Accion.Cancelar })]
    [InlineData("encargado", Estado.Aprobado, "saliente", false, new[] { Accion.Cancelar, Accion.Despachar })]
    [InlineData("encargado", Estado.EnTransito, "saliente", false, new Accion[0])]
    [InlineData("encargado", Estado.Solicitado, "entrante", false, new Accion[0])]
    [InlineData("encargado", Estado.Aprobado, "entrante", false, new Accion[0])]
    [InlineData("encargado", Estado.EnTransito, "entrante", false, new[] { Accion.Recibir })]
    [InlineData("encargado", Estado.Solicitado, "saliente", true, new[] { Accion.Aprobar })]
    [InlineData("encargado", Estado.Aprobado, "saliente", true, new[] { Accion.Despachar })]
    [InlineData("encargado", Estado.Recibido, "entrante", false, new Accion[0])]
    [InlineData("logistica", Estado.Solicitado, "saliente", false, new Accion[0])]
    [InlineData("logistica", Estado.Aprobado, "saliente", false, new[] { Accion.RegistrarGuia })]
    [InlineData("logistica", Estado.EnTransito, "saliente", true, new[] { Accion.RegistrarGuia })]
    [InlineData("administracion", Estado.Solicitado, "saliente", false, new[] { Accion.Aprobar, Accion.Rechazar, Accion.Cancelar })]
    [InlineData("administracion", Estado.Aprobado, "saliente", false, new[] { Accion.Cancelar, Accion.Despachar, Accion.RegistrarGuia })]
    [InlineData("administracion", Estado.EnTransito, "entrante", false, new[] { Accion.Recibir, Accion.RegistrarGuia })]
    [InlineData("administracion", Estado.Solicitado, "saliente", true, new[] { Accion.Aprobar })]
    [InlineData("administracion", Estado.Cancelado, "saliente", false, new Accion[0])]
    public async Task CadaQuienVeSoloLasAccionesDeLaTablaParaEseEstado(string quien, Estado estado, string sentido, bool vinculado, Accion[] esperadas)
    {
        var traslado = sentido == "saliente" ? Traslado(estado, vinculado: vinculado) : Traslado(estado, "cusco", "ayacucho", vinculado);
        _inventario.Traslados = f => f.CodigoDeOrigen is not null && f.CodigoDeOrigen != traslado.CodigoDeOrigen || f.CodigoDeDestino is not null && f.CodigoDeDestino != traslado.CodigoDeDestino
            ? Pagina()
            : Pagina(traslado);

        FilaDeTraslado fila;
        if (quien == "encargado")
        {
            var pantalla = (await Caso(Quien(quien)).ConsultarDeSucursal(new ConsultaDeTrasladosDeSucursal("ayacucho"))).Valor;
            fila = Assert.Single((sentido == "saliente" ? pantalla.Salientes : pantalla.Entrantes).Valor.Elementos);
        }
        else
        {
            fila = Assert.Single((await Caso(Quien(quien)).ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed())).Valor.Traslados.Valor.Elementos);
        }

        Assert.Equal(esperadas, fila.Acciones);
    }

    // ---------- Listas (PNL-14, PNL-19, PNL-30) ----------

    [Fact]
    [Trait("Criterio", "AC-PNL-14")]
    public async Task LaSucursalSeparaEntrantesYSalientesConSuFiltroYSusDatos()
    {
        var edicion = _catalogo.Sembrar("Yawar fiesta");
        var saliente = Traslado(Estado.Solicitado, edicion: edicion);
        var vinculado = Traslado(Estado.Solicitado, "lima", "ayacucho", vinculado: true);
        var filtros = new System.Collections.Concurrent.ConcurrentBag<FiltroDeTrasladosDeGestion>();
        _inventario.Traslados = f =>
        {
            filtros.Add(f);
            return Pagina(f.CodigoDeOrigen is null ? vinculado : saliente);
        };

        var pantalla = (await Caso(Quien("encargado")).ConsultarDeSucursal(new ConsultaDeTrasladosDeSucursal("ayacucho", Estado.Solicitado, PaginaDeEntrantes: 2, PaginaDeSalientes: 0))).Valor;

        Assert.Contains(new FiltroDeTrasladosDeGestion(Estado.Solicitado, CodigoDeDestino: "ayacucho", Pagina: 2), filtros);
        Assert.Contains(new FiltroDeTrasladosDeGestion(Estado.Solicitado, CodigoDeOrigen: "ayacucho"), filtros);
        var fila = Assert.Single(pantalla.Salientes.Valor.Elementos);
        Assert.Equal((42L, "Yawar fiesta", 2, "Ayacucho", "Cusco", "reposición"), (fila.Numero!.Value, fila.Libro.Ficha!.Titulo, fila.Cantidad, fila.Origen.Nombre, fila.Destino.Nombre, fila.Motivo));
        var entrante = Assert.Single(pantalla.Entrantes.Valor.Elementos);
        Assert.True(entrante.VinculadoAUnPedido);
        Assert.Null(entrante.FechaEstimadaDeLlegada);
        Assert.Equal(new SucursalEnPantalla("ayacucho", "Ayacucho"), pantalla.Sucursal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-19")]
    public async Task LaRedFiltraPorEstadoOrigenDestinoYDemorados()
    {
        var filtros = new List<FiltroDeTrasladosDeGestion>();
        _inventario.Traslados = f =>
        {
            filtros.Add(f);
            return Pagina();
        };
        var caso = Caso(Quien("logistica"));

        var filtrada = (await caso.ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed(Estado.Aprobado, "lima", "cusco", Pagina: 3))).Valor;
        await caso.ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed(Origen: "", Destino: " ", SoloDemorados: true));
        var imposible = (await caso.ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed(Estado.Recibido, SoloDemorados: true))).Valor;
        var forjado = (await caso.ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed(Origen: "../x"))).Valor;

        Assert.Equal(
            [
                new FiltroDeTrasladosDeGestion(Estado.Aprobado, CodigoDeOrigen: "lima", CodigoDeDestino: "cusco", Pagina: 3),
                new FiltroDeTrasladosDeGestion(Estado.Solicitado, Vinculado: true, DemoraMinimaEnHoras: 48),
            ],
            filtros);
        Assert.Equal(["ayacucho", "cusco", "lima"], filtrada.Sucursales.Valor.Select(s => s.Codigo));
        Assert.Empty(imposible.Traslados.Valor.Elementos);
        Assert.Empty(forjado.Traslados.Valor.Elementos);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task CadaListaFallaPorSuCuenta_YSinNombresLasFilasMuestranElCodigo()
    {
        _sucursales.Sucursales = null;
        _catalogo.Caido = true;
        _inventario.Traslados = f => f.CodigoDeOrigen is null ? ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>.SinRespuesta : Pagina(Traslado(Estado.Solicitado));

        var pantalla = (await Caso(Quien("encargado")).ConsultarDeSucursal(new ConsultaDeTrasladosDeSucursal("ayacucho"))).Valor;
        var red = (await Caso(Quien("logistica")).ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed())).Valor;

        Assert.Equal(EstadoDeBloque.NoDisponible, pantalla.Entrantes.Estado);
        var fila = Assert.Single(pantalla.Salientes.Valor.Elementos);
        Assert.Null(fila.Libro.Ficha);
        Assert.Equal(new SucursalEnPantalla("ayacucho", null), fila.Origen);
        Assert.Equal(EstadoDeBloque.NoDisponible, red.Sucursales.Estado);
        Assert.Equal(EstadoDeBloque.NoDisponible, red.Traslados.Estado);
    }

    // ---------- Permisos (PNL-03) ----------

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData("encargado-de-cusco", CategoriaDeError.Prohibido)]
    [InlineData("logistica", CategoriaDeError.Prohibido)]
    [InlineData("administracion", CategoriaDeError.Prohibido)]
    [InlineData("cliente", CategoriaDeError.Prohibido)]
    [InlineData("visitante", CategoriaDeError.NoAutenticado)]
    public async Task LaPantallaDeUnaSucursalYSusAccionesSonSoloDeSuEncargado(string quien, CategoriaDeError categoria)
    {
        var caso = Caso(Quien(quien));

        var lista = await caso.ConsultarDeSucursal(new ConsultaDeTrasladosDeSucursal("ayacucho"));
        var preparacion = await caso.PrepararSolicitud(new PreparacionDeSolicitud("ayacucho", "Yawar"));
        var solicitud = await caso.Solicitar(new SolicitarTrasladoEnPantallaEntrada("ayacucho", Guid.NewGuid(), "lima", "ayacucho", 1, "falta"));
        var accion = await caso.Actuar(new AccionSobreTrasladoEntrada("ayacucho", Guid.NewGuid(), Accion.Aprobar));

        Assert.All([lista.Error!, preparacion.Error!, solicitud.Error!, accion.Error!], e => Assert.Equal(categoria, e.Categoria));
        Assert.Equal(4, _denegaciones.Eventos.Count);
        Assert.Empty(_inventario.Llamadas);
        Assert.Empty(_catalogo.Busquedas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData("encargado", Accion.Aprobar)]
    [InlineData("encargado", Accion.RegistrarGuia)]
    [InlineData("logistica", Accion.Aprobar)]
    [InlineData("logistica", Accion.Recibir)]
    [InlineData("cliente", Accion.RegistrarGuia)]
    public async Task LaRedNoAdmiteAccionesFueraDeLaTabla(string quien, Accion accion)
    {
        var resultado = await Caso(Quien(quien)).Actuar(new AccionSobreTrasladoEntrada(null, Guid.NewGuid(), accion, "motivo", "GR-1"));

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
        Assert.Empty(_inventario.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-03")]
    public async Task ElEncargadoNoRegistraGuiasNiVeLaRed_YElClienteTampoco()
    {
        var guia = await Caso(Quien("encargado")).Actuar(new AccionSobreTrasladoEntrada("ayacucho", Guid.NewGuid(), Accion.RegistrarGuia, Guia: "GR-1"));
        var red = await Caso(Quien("encargado")).ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed());
        var solicitud = await Caso(Quien("encargado")).PrepararSolicitud(new PreparacionDeSolicitud(null));

        Assert.All([guia.Error!, red.Error!, solicitud.Error!], e => Assert.Equal(CategoriaDeError.Prohibido, e.Categoria));
        Assert.Equal(3, _denegaciones.Eventos.Count);
        Assert.Empty(_inventario.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-03")]
    public async Task UnDestinoForjadoEsAccesoDenegado_TambienAlPreparar_YNoUnDatoInvalido()
    {
        var caso = Caso(Quien("encargado"));

        var preparacion = await caso.PrepararSolicitud(new PreparacionDeSolicitud("ayacucho", Destino: "cusco"));
        var solicitud = await caso.Solicitar(new SolicitarTrasladoEnPantallaEntrada("ayacucho", Guid.Empty, null, "cusco", null, null));

        Assert.All([preparacion.Error!, solicitud.Error!], e => Assert.Equal(CategoriaDeError.Prohibido, e.Categoria));
        Assert.Equal(2, _denegaciones.Eventos.Count);
        Assert.Empty(_inventario.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData(403, CategoriaDeError.Prohibido)]
    [InlineData(404, CategoriaDeError.NoEncontrado)]
    [InlineData(401, CategoriaDeError.NoAutenticado)]
    public async Task LoQueSoloSabeElInventarioLoRechazaEl_SinOtroEventoNiConsultarElEstado(int estado, CategoriaDeError categoria)
    {
        _inventario.Accion = (_, _, _) => ResultadoDelInventario<TrasladoDeGestion>.Rechazo(estado, "INV-X");

        var resultado = await Caso(Quien("encargado")).Actuar(new AccionSobreTrasladoEntrada("ayacucho", Guid.NewGuid(), Accion.Despachar));

        Assert.Equal(categoria, resultado.Error!.Categoria);
        Assert.Empty(_denegaciones.Eventos);
        Assert.Equal(["despachar"], _inventario.Llamadas);
    }

    // ---------- Acciones (PNL-15, PNL-16, PNL-24, PNL-29) ----------

    [Theory]
    [Trait("Criterio", "AC-PNL-15")]
    [InlineData(Accion.Aprobar, "aprobar", null, Estado.Aprobado)]
    [InlineData(Accion.Rechazar, "rechazar", "no hay", Estado.Rechazado)]
    [InlineData(Accion.Cancelar, "cancelar", "no hay", Estado.Cancelado)]
    [InlineData(Accion.Despachar, "despachar", null, Estado.EnTransito)]
    [InlineData(Accion.Recibir, "recibir", null, Estado.Recibido)]
    public async Task UnaAccionAplicadaMuestraElTrasladoComoQuedo(Accion accion, string llamada, string? texto, Estado queda)
    {
        var id = Guid.NewGuid();
        string? enviado = null;
        _inventario.Accion = (_, _, t) =>
        {
            enviado = t;
            return ResultadoDelInventario<TrasladoDeGestion>.ConValor(Traslado(queda, id: id));
        };

        var resultado = (await Caso(Quien("encargado")).Actuar(new AccionSobreTrasladoEntrada("ayacucho", id, accion, texto is null ? "se ignora" : "  no hay ", "se ignora"))).Valor;

        Assert.Equal([llamada], _inventario.Llamadas);
        Assert.Equal(texto, enviado);
        Assert.Equal((id, queda), (resultado.Escritura.Valor!.TrasladoId, resultado.Escritura.Valor.Estado));
        Assert.Null(resultado.EstadoActual);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-19")]
    public async Task LogisticaRegistraLaGuia()
    {
        var id = Guid.NewGuid();
        _inventario.Accion = (_, _, guia) => ResultadoDelInventario<TrasladoDeGestion>.ConValor(Traslado(Estado.Aprobado, id: id) with { Guia = guia });

        var resultado = (await Caso(Quien("logistica")).Actuar(new AccionSobreTrasladoEntrada(null, id, Accion.RegistrarGuia, Guia: " GR-77 "))).Valor;

        Assert.Equal("GR-77", resultado.Escritura.Valor!.Guia);
        Assert.Equal([Accion.RegistrarGuia], resultado.Escritura.Valor.Acciones);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-15")]
    [InlineData(Accion.Rechazar, "motivo")]
    [InlineData(Accion.Cancelar, "motivo")]
    [InlineData(Accion.RegistrarGuia, "guia")]
    public async Task RechazarOCancelarSinMotivoYLaGuiaVaciaSeRechazanSinLlamar(Accion accion, string campo)
    {
        var resultado = (await Caso(Quien("administracion")).Actuar(new AccionSobreTrasladoEntrada(null, Guid.NewGuid(), accion, "  ", ""))).Valor;

        Assert.Equal(MotivoDeRechazoEnPantalla.DatoInvalido, resultado.Escritura.Rechazo!.Causa);
        Assert.Equal(campo, Assert.Single(resultado.Escritura.Rechazo.Campos).Campo);
        Assert.Empty(_inventario.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-16")]
    [InlineData("INV-TRASLADO-ESTADO-INVALIDO", MotivoDeRechazoEnPantalla.EstadoDeTrasladoCambiado)]
    [InlineData("INV-STOCK-INSUFICIENTE", MotivoDeRechazoEnPantalla.StockInsuficiente)]
    [InlineData("INV-TRASLADO-VINCULADO-NO-SE-RECHAZA", MotivoDeRechazoEnPantalla.TrasladoDePedidoNoSeDetiene)]
    public async Task UnaAccionQueYaNoEsPosibleSeExplicaConElEstadoActual(string codigo, MotivoDeRechazoEnPantalla causa)
    {
        var id = Guid.NewGuid();
        _inventario.Accion = (_, _, _) => ResultadoDelInventario<TrasladoDeGestion>.Rechazo(409, codigo);
        _inventario.Traslado = _ => ResultadoDelInventario<TrasladoDeGestion>.ConValor(Traslado(Estado.Cancelado, id: id));

        var resultado = (await Caso(Quien("encargado")).Actuar(new AccionSobreTrasladoEntrada("ayacucho", id, Accion.Despachar))).Valor;

        Assert.Equal(causa, resultado.Escritura.Rechazo!.Causa);
        Assert.Equal(Estado.Cancelado, resultado.EstadoActual!.Valor.Estado);
        Assert.Empty(resultado.EstadoActual.Valor.Acciones);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-24")]
    public async Task ConLaRespuestaPerdidaQuedaSinConfirmarConElEstadoQueSePuedaLeer()
    {
        var resultado = (await Caso(Quien("encargado")).Actuar(new AccionSobreTrasladoEntrada("ayacucho", Guid.NewGuid(), Accion.Despachar))).Valor;

        Assert.Equal(DesenlaceDeEscritura.SinConfirmar, resultado.Escritura.Desenlace);
        Assert.Equal(EstadoDeBloque.NoDisponible, resultado.EstadoActual!.Estado);
        Assert.Equal(["despachar", "traslado"], _inventario.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-29")]
    public async Task UnLimiteSobreUnaAccionNoVuelveAConsultar()
    {
        _inventario.Accion = (_, _, _) => ResultadoDelInventario<TrasladoDeGestion>.Limitada("INV-LIMITE-EXCEDIDO") with { Limite = new RechazoPorLimiteDelInventario("por-usuario", 30, Ahora) };

        var resultado = (await Caso(Quien("encargado")).Actuar(new AccionSobreTrasladoEntrada("ayacucho", Guid.NewGuid(), Accion.Aprobar))).Valor;

        Assert.Equal(30, resultado.Escritura.Rechazo!.EsperaEnSegundos);
        Assert.Null(resultado.EstadoActual);
        Assert.Equal(["aprobar"], _inventario.Llamadas);
    }

    // ---------- Solicitud (PNL-17, PNL-29) ----------

    [Fact]
    [Trait("Criterio", "AC-PNL-17")]
    public async Task ElEncargadoBuscaElLibroYEligeEntreLosOrigenesSinCantidades_ConSuSucursalComoDestino()
    {
        var edicion = _catalogo.Sembrar("Yawar fiesta");
        (Guid, string) pedido = default;
        _inventario.Origenes = (id, destino) =>
        {
            pedido = (id, destino);
            return ResultadoDelInventario<IReadOnlyList<OrigenDeTraslado>>.ConValor([new OrigenDeTraslado("lima", "Lima")]);
        };
        var caso = Caso(Quien("encargado"));

        var buscando = (await caso.PrepararSolicitud(new PreparacionDeSolicitud("ayacucho", "Yawar"))).Valor;
        var elegido = (await caso.PrepararSolicitud(new PreparacionDeSolicitud("ayacucho", "Yawar", edicion))).Valor;

        Assert.Equal(new SucursalEnPantalla("ayacucho", "Ayacucho"), buscando.DestinoFijo);
        Assert.Null(buscando.DestinosElegibles);
        Assert.Equal((EstadoDeLaBusqueda.Completa, edicion), (buscando.Busqueda, Assert.Single(buscando.Coincidencias).EdicionId));
        Assert.Null(buscando.Origenes);
        Assert.Equal((edicion, "ayacucho"), pedido);
        Assert.Equal("Yawar fiesta", elegido.Libro!.Ficha!.Titulo);
        Assert.Equal([new OpcionDeSucursal("lima", "Lima")], elegido.Origenes!.Valor);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-17")]
    public async Task LaEleccionDeLibroIncluyeUnaDadaDeBajaQueAunTieneStockVendible()
    {
        var edicion = _catalogo.Sembrar("Yawar fiesta", dadaDeBaja: true);
        _inventario.Origenes = (_, _) => ResultadoDelInventario<IReadOnlyList<OrigenDeTraslado>>.ConValor([new OrigenDeTraslado("lima", "Lima")]);

        var pantalla = (await Caso(Quien("encargado")).PrepararSolicitud(new PreparacionDeSolicitud("ayacucho", "Yawar", edicion))).Valor;

        Assert.True(Assert.Single(pantalla.Coincidencias).Ficha!.DadaDeBaja);
        Assert.Equal([new OpcionDeSucursal("lima", "Lima")], pantalla.Origenes!.Valor);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-03")]
    public async Task QuienCambioDeSucursal_PierdeLaAnterior_SinLlamarANadieYConUnSoloEvento()
    {
        // El actor ya trae su sucursal nueva (WEB-32): la anterior es ajena desde el primer intento.
        var resultado = await Caso(Quien("encargado-de-cusco")).ConsultarDeSucursal(new ConsultaDeTrasladosDeSucursal("ayacucho"));

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
        Assert.Empty(_inventario.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-17")]
    public async Task LaAdministracionEligeElDestinoAntesDeVerOrigenes()
    {
        var edicion = _catalogo.Sembrar("Yawar fiesta");
        _inventario.Origenes = (_, _) => ResultadoDelInventario<IReadOnlyList<OrigenDeTraslado>>.ConValor([]);
        var caso = Caso(Quien("administracion"));

        var sinDestino = (await caso.PrepararSolicitud(new PreparacionDeSolicitud(null, EdicionId: edicion))).Valor;
        var conDestino = (await caso.PrepararSolicitud(new PreparacionDeSolicitud(null, EdicionId: edicion, Destino: "cusco"))).Valor;

        Assert.Null(sinDestino.DestinoFijo);
        Assert.Equal(3, sinDestino.DestinosElegibles!.Valor.Count);
        Assert.Null(sinDestino.Origenes);
        Assert.Equal("cusco", conDestino.Destino);
        Assert.Empty(conDestino.Origenes!.Valor);
        Assert.Equal(["origenes cusco"], _inventario.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConElCatalogoCaidoLaEleccionDeLibroNoEstaDisponible_YElInventarioCaidoSoloAfectaLosOrigenes()
    {
        _catalogo.Caido = true;

        var pantalla = (await Caso(Quien("encargado")).PrepararSolicitud(new PreparacionDeSolicitud("ayacucho", "Yawar", Guid.NewGuid()))).Valor;

        Assert.Equal(EstadoDeLaBusqueda.NoDisponible, pantalla.Busqueda);
        Assert.Equal(EstadoDeBloque.NoDisponible, pantalla.Origenes!.Estado);
        Assert.Null(pantalla.Libro!.Ficha);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-17")]
    [InlineData("encargado", "ayacucho", null)]
    [InlineData("encargado", "ayacucho", "ayacucho")]
    [InlineData("administracion", null, "ayacucho")]
    public async Task LaSolicitudSaleConElDestinoQueCorresponde(string quien, string? pantalla, string? destino)
    {
        var edicion = Guid.NewGuid();
        SolicitudDeTraslado? enviada = null;
        _inventario.Solicitud = s =>
        {
            enviada = s;
            return ResultadoDelInventario<TrasladoDeGestion>.ConValor(Traslado(Estado.Solicitado, "lima", "ayacucho"));
        };

        var resultado = (await Caso(Quien(quien)).Solicitar(new SolicitarTrasladoEnPantallaEntrada(pantalla, edicion, "lima", destino, 2, " falta "))).Valor;

        Assert.Equal(new SolicitudDeTraslado(edicion, 2, "lima", "ayacucho", "falta"), enviada);
        Assert.Equal(42, resultado.Valor!.Numero);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-29")]
    public async Task UnaSolicitudIncompletaDiceSusCamposSinLlamar()
    {
        var resultado = (await Caso(Quien("administracion")).Solicitar(new SolicitarTrasladoEnPantallaEntrada(null, Guid.Empty, "a b", null, null, " "))).Valor;

        Assert.Equal(MotivoDeRechazoEnPantalla.DatoInvalido, resultado.Rechazo!.Causa);
        Assert.Equal(["edicion", "origen", "destino", "cantidad", "motivo"], resultado.Rechazo.Campos.Select(c => c.Campo));
        Assert.Empty(_inventario.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-29")]
    [InlineData(409, "INV-STOCK-INSUFICIENTE", MotivoDeRechazoEnPantalla.StockInsuficiente)]
    [InlineData(422, "INV-EDICION-NO-IMPRESA", MotivoDeRechazoEnPantalla.EdicionNoImpresa)]
    [InlineData(404, "INV-NO-ENCONTRADO", MotivoDeRechazoEnPantalla.NoEncontrado)]
    [InlineData(400, "INV-VALIDACION-INVALIDA", MotivoDeRechazoEnPantalla.DatoInvalido)]
    public async Task UnaSolicitudRechazadaSeExplica(int estado, string codigo, MotivoDeRechazoEnPantalla causa)
    {
        _inventario.Solicitud = _ => ResultadoDelInventario<TrasladoDeGestion>.Rechazo(estado, codigo);

        var resultado = (await Caso(Quien("encargado")).Solicitar(new SolicitarTrasladoEnPantallaEntrada("ayacucho", Guid.NewGuid(), "lima", null, 2, "falta"))).Valor;

        Assert.Equal(causa, resultado.Rechazo!.Causa);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-24")]
    public async Task UnaSolicitudConLaRespuestaPerdidaQuedaSinConfirmar()
    {
        var resultado = (await Caso(Quien("encargado")).Solicitar(new SolicitarTrasladoEnPantallaEntrada("ayacucho", Guid.NewGuid(), "lima", null, 2, "falta"))).Valor;

        Assert.Equal(DesenlaceDeEscritura.SinConfirmar, resultado.Desenlace);
    }
}
