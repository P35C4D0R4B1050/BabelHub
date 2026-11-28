using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>web-paneles-de-gestion</c> T15: la composición de los ajustes de una sucursal (PNL-03, PNL-10 a PNL-13, PNL-18, PNL-23, PNL-24, PNL-28).</summary>
public sealed class AjustesDeLaGestionTests
{
    private const string Envio = "0123456789abcdef0123456789abcdef";
    private static readonly Guid Ayacucho = IdentificadorDeSucursal.DesdeCodigo("ayacucho")!.Value;
    private static readonly Guid Yo = Guid.NewGuid();
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private readonly InventarioDeGestionFalso _inventario = new();
    private readonly EdicionesDeGestionFalsas _catalogo = new();
    private readonly PedidosDeLosPanelesFalsos _pedidos = new();
    private readonly SucursalesDeLaGestionFalsas _sucursales = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();

    private AjustesDeLaGestion Caso(ActorDePrueba? actor = null) =>
        new(new AutorizadorDeLaGestion(actor ?? Encargado(), _denegaciones), _inventario, _catalogo, _pedidos, _sucursales);

    private static ActorDePrueba Encargado() => ActorDePrueba.DeEncargadoDe(Ayacucho, Yo);

    private static AjusteDeGestion Ajuste(Guid edicion, Guid? usuario, string? nota = "se mojaron") =>
        new(Guid.NewGuid(), "ayacucho", edicion, MotivoDeAjusteDeGestion.Merma, usuario, Ahora, 9, 7, nota);

    private static RegistrarAjusteEnPantallaEntrada Merma(Guid edicion, string envio = Envio) =>
        new("ayacucho", edicion, MotivoDeAjusteDeGestion.Merma, 2, 55, "se mojaron", envio);

    private void ElInventarioRechaza(int estado, string codigo, RechazoDeConteoDelInventario? conteo = null) =>
        _inventario.Ajuste = (_, _) => ResultadoDelInventario<AjusteDeGestion>.Rechazo(estado, codigo) with { Conteo = conteo };

    [Theory]
    [Trait("Criterio", "AC-PNL-13")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ElHistorialDiceQuienFueSinNombres_YLaNotaSoloLlegaALaAdministracion(bool administracion)
    {
        var edicion = _catalogo.Sembrar("Los ríos profundos");
        var otra = Guid.NewGuid();
        (MotivoDeAjusteDeGestion? Motivo, int Pagina, int Tamano) pedido = default;
        _inventario.Ajustes = (_, motivo, pagina, tamano) =>
        {
            pedido = (motivo, pagina, tamano);
            return ResultadoDelInventario<PaginaDeGestion<AjusteDeGestion>>.ConValor(
                new PaginaDeGestion<AjusteDeGestion>([Ajuste(edicion, Yo), Ajuste(edicion, otra), Ajuste(edicion, null)], pagina, tamano, 23));
        };
        var actor = administracion ? ActorDePrueba.DeAdministradorCentral(Yo) : Encargado();

        var historial = (await Caso(actor).ConsultarHistorial(new ConsultaDeAjustesEnPantalla("ayacucho", MotivoDeAjusteDeGestion.Merma, 2))).Valor;

        Assert.Equal((MotivoDeAjusteDeGestion.Merma, 2, 20), (pedido.Motivo!.Value, pedido.Pagina, pedido.Tamano));
        Assert.Equal(administracion, historial.MuestraNotas);
        Assert.Equal(new SucursalEnPantalla("ayacucho", "Ayacucho"), historial.Sucursal);
        var filas = historial.Ajustes.Valor.Elementos;
        Assert.Equal(
            [new ResponsableEnPantalla(TipoDeResponsable.QuienMira), new ResponsableEnPantalla(TipoDeResponsable.OtraCuenta, otra), new ResponsableEnPantalla(TipoDeResponsable.Anonimizado)],
            filas.Select(f => f.Responsable));
        Assert.All(filas, f => Assert.Equal(administracion ? "se mojaron" : null, f.Nota));
        Assert.All(filas, f => Assert.Equal("Los ríos profundos", f.Libro.Ficha!.Titulo));
        Assert.Equal(23, historial.Ajustes.Valor.Total);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData("otra-sucursal", CategoriaDeError.Prohibido)]
    [InlineData("logistica", CategoriaDeError.Prohibido)]
    [InlineData("cliente", CategoriaDeError.Prohibido)]
    [InlineData("visitante", CategoriaDeError.NoAutenticado)]
    public async Task QuienNoPuedeAjustarEsaSucursalNoVeNiCambiaNada_ConUnEventoPorIntento(string quien, CategoriaDeError categoria)
    {
        var actor = quien switch
        {
            "otra-sucursal" => ActorDePrueba.DeEncargadoDe(IdentificadorDeSucursal.DesdeCodigo("cusco")!.Value),
            "logistica" => ActorDePrueba.DePersonalDeLogistica(),
            "cliente" => ActorDePrueba.DeCliente(),
            _ => ActorDePrueba.Anonimo(),
        };

        var historial = await Caso(actor).ConsultarHistorial(new ConsultaDeAjustesEnPantalla("ayacucho"));
        var formulario = await Caso(actor).PrepararFormulario("ayacucho", Guid.NewGuid());
        var registro = await Caso(actor).Registrar(Merma(Guid.NewGuid()));

        Assert.Equal((categoria, categoria, categoria), (historial.Error!.Categoria, formulario.Error!.Categoria, registro.Error!.Categoria));
        Assert.Equal(3, _denegaciones.Eventos.Count);
        Assert.Empty(_inventario.Llamadas);
        Assert.Empty(_catalogo.Lotes);
        Assert.Empty(_pedidos.Llamadas);
    }

    [Fact]
    public async Task ElFormularioMuestraElStockYLosTresMotivosManuales_ConUnaClaveNuevaCadaVez()
    {
        var edicion = _catalogo.Sembrar("Redoble por Rancas");
        FiltroDeExistenciasDeGestion? pedido = null;
        _inventario.Existencias = (_, f) =>
        {
            pedido = f;
            return ResultadoDelInventario<PaginaDeGestion<ExistenciaDeGestion>>.ConValor(
                new PaginaDeGestion<ExistenciaDeGestion>([new ExistenciaDeGestion(edicion, 9, 1, 8, EstadoDeStockDeGestion.Normal, 0)], 1, 1, 1));
        };

        var uno = (await Caso().PrepararFormulario("ayacucho", edicion)).Valor;
        var otro = (await Caso().PrepararFormulario("ayacucho", edicion)).Valor;

        Assert.Equal([edicion], pedido!.EdicionIds);
        Assert.Equal(new ExistenciaEnPantalla(true, new TotalesDeStock(9, 1, 8)), uno.Existencia.Valor);
        Assert.Equal("Redoble por Rancas", uno.Libro.Ficha!.Titulo);
        Assert.Equal([MotivoDeAjusteDeGestion.Merma, MotivoDeAjusteDeGestion.Danio, MotivoDeAjusteDeGestion.CorreccionDeConteo], uno.MotivosAdmitidos);
        Assert.Matches(new Regex("^[0-9a-f]{32}$"), uno.Envio);
        Assert.NotEqual(uno.Envio, otro.Envio);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task SinRegistroDeStockSeDiceAsi_YConElInventarioCaidoNoSeAfirmaCero()
    {
        var edicion = Guid.NewGuid();
        var caido = (await Caso().PrepararFormulario("ayacucho", edicion)).Valor;
        _inventario.Existencias = (_, _) => ResultadoDelInventario<PaginaDeGestion<ExistenciaDeGestion>>.ConValor(new PaginaDeGestion<ExistenciaDeGestion>([], 1, 1, 0));
        var sinRegistro = (await Caso().PrepararFormulario("ayacucho", edicion)).Valor;
        var sinEdicion = await Caso().PrepararFormulario("ayacucho", Guid.Empty);

        Assert.Equal(EstadoDeBloque.NoDisponible, caido.Existencia.Estado);
        Assert.Equal(new ExistenciaEnPantalla(false, new TotalesDeStock(0, 0, 0)), sinRegistro.Existencia.Valor);
        Assert.Equal(CategoriaDeError.NoEncontrado, sinEdicion.Error!.Categoria);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-10")]
    [InlineData(MotivoDeAjusteDeGestion.Merma, 2, null)]
    [InlineData(MotivoDeAjusteDeGestion.Danio, 2, null)]
    [InlineData(MotivoDeAjusteDeGestion.CorreccionDeConteo, null, 55)]
    public async Task ElAjusteEnviaSoloLoQueSuMotivoPideConLaClaveDelFormulario(MotivoDeAjusteDeGestion motivo, int? cantidad, int? conteo)
    {
        var edicion = Guid.NewGuid();
        (AjusteARegistrar Ajuste, string Clave) enviado = default;
        _inventario.Ajuste = (a, k) =>
        {
            enviado = (a, k);
            return ResultadoDelInventario<AjusteDeGestion>.ConValor(Ajuste(edicion, Yo));
        };

        var resultado = (await Caso().Registrar(new RegistrarAjusteEnPantallaEntrada("ayacucho", edicion, motivo, 2, 55, "  ", Envio))).Valor;

        Assert.Equal(new AjusteARegistrar("ayacucho", edicion, motivo, cantidad, conteo, null), enviado.Ajuste);
        Assert.Equal((Envio, Envio), (enviado.Clave, resultado.Envio));
        Assert.Equal(new AjusteAplicado(9, 7), resultado.Escritura.Valor);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-18")]
    [InlineData(409, "INV-STOCK-INSUFICIENTE", MotivoDeRechazoEnPantalla.StockInsuficiente, true)]
    [InlineData(422, "INV-CONTEO-MENOR-QUE-RESERVAS", MotivoDeRechazoEnPantalla.ConteoMenorQueReservas, true)]
    [InlineData(422, "INV-SIN-CAMBIOS", MotivoDeRechazoEnPantalla.SinCambios, true)]
    [InlineData(422, "INV-EDICION-NO-IMPRESA", MotivoDeRechazoEnPantalla.EdicionNoImpresa, true)]
    [InlineData(404, "INV-NO-ENCONTRADO", MotivoDeRechazoEnPantalla.NoEncontrado, true)]
    [InlineData(400, "INV-VALIDACION-INVALIDA", MotivoDeRechazoEnPantalla.DatoInvalido, false)]
    [InlineData(409, "INV-IDEMPOTENCIA-EN-CONFLICTO", MotivoDeRechazoEnPantalla.EnvioEnConflicto, false)]
    [InlineData(409, "INV-IDEMPOTENCIA-EN-CURSO", MotivoDeRechazoEnPantalla.EnvioEnCurso, false)]
    [InlineData(503, "INV-SERVICIO-NO-DISPONIBLE", MotivoDeRechazoEnPantalla.ServicioNoDisponible, false)]
    [InlineData(409, "INV-ALGO-NUEVO", MotivoDeRechazoEnPantalla.Otro, false)]
    [InlineData(409, null, MotivoDeRechazoEnPantalla.Otro, false)]
    public async Task LaClaveSoloCambiaAnteUnRechazoQueGarantizaQueNadaSeAplico(int estado, string? codigo, MotivoDeRechazoEnPantalla causa, bool cambia)
    {
        ElInventarioRechaza(estado, codigo!);

        var resultado = (await Caso().Registrar(Merma(Guid.NewGuid()))).Valor;

        Assert.Equal(causa, resultado.Escritura.Rechazo!.Causa);
        Assert.Equal(cambia, resultado.Envio != Envio);
        Assert.Matches(new Regex("^[0-9a-f]{32}$"), resultado.Envio);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-24")]
    public async Task ConLaRespuestaPerdidaQuedaSinConfirmarYSeConservaLaClave()
    {
        var resultado = (await Caso().Registrar(Merma(Guid.NewGuid()))).Valor;

        Assert.Equal((DesenlaceDeEscritura.SinConfirmar, Envio), (resultado.Escritura.Desenlace, resultado.Envio));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-11")]
    public async Task UnLimiteDiceCuantoEsperar_YUnDatoInvalidoSusCampos_ConLaMismaClave()
    {
        _inventario.Ajuste = (_, _) => ResultadoDelInventario<AjusteDeGestion>.Limitada("INV-LIMITE-EXCEDIDO") with { Limite = new RechazoPorLimiteDelInventario("ajustes-por-hora", 90, Ahora) };
        var limitado = (await Caso().Registrar(Merma(Guid.NewGuid()))).Valor;
        _inventario.Ajuste = (_, _) => ResultadoDelInventario<AjusteDeGestion>.Rechazo(400, "INV-VALIDACION-INVALIDA") with { CamposInvalidos = [new ErrorDeCampo("cantidad", "fuera-de-rango")] };
        var invalido = (await Caso().Registrar(Merma(Guid.NewGuid()))).Valor;

        Assert.Equal((MotivoDeRechazoEnPantalla.LimiteExcedido, 90, Envio), (limitado.Escritura.Rechazo!.Causa, limitado.Escritura.Rechazo.EsperaEnSegundos!.Value, limitado.Envio));
        Assert.Equal([new ErrorDeCampo("cantidad", "fuera-de-rango")], invalido.Escritura.Rechazo!.Campos);
        Assert.Equal(Envio, invalido.Envio);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-11")]
    [InlineData("motivo", null, 2, null, Envio)]
    [InlineData("motivo", MotivoDeAjusteDeGestion.Devolucion, 2, null, Envio)]
    [InlineData("cantidad", MotivoDeAjusteDeGestion.Merma, null, 5, Envio)]
    [InlineData("conteoReal", MotivoDeAjusteDeGestion.CorreccionDeConteo, 5, null, Envio)]
    [InlineData("envio", MotivoDeAjusteDeGestion.Merma, 1, null, "corta")]
    public async Task LoQueFaltaSeRechazaSinLlamarAlInventario(string campo, MotivoDeAjusteDeGestion? motivo, int? cantidad, int? conteo, string envio)
    {
        var resultado = (await Caso().Registrar(new RegistrarAjusteEnPantallaEntrada("ayacucho", Guid.NewGuid(), motivo, cantidad, conteo, null, envio))).Valor;

        Assert.Equal(MotivoDeRechazoEnPantalla.DatoInvalido, resultado.Escritura.Rechazo!.Causa);
        Assert.Equal(campo, Assert.Single(resultado.Escritura.Rechazo.Campos).Campo);
        Assert.Equal(envio, resultado.Envio);
        Assert.Empty(_inventario.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-11")]
    [InlineData(401, CategoriaDeError.NoAutenticado)]
    [InlineData(403, CategoriaDeError.Prohibido)]
    public async Task SinSesionOSinPermisoSegunElInventarioNoSeMuestraElResultado_NiSeRegistraOtroEvento(int estado, CategoriaDeError categoria)
    {
        ElInventarioRechaza(estado, "INV-X");

        var resultado = await Caso().Registrar(Merma(Guid.NewGuid()));

        Assert.Equal(categoria, resultado.Error!.Categoria);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-28")]
    public async Task ElConteoDiceCuantosPedidosReservanYMuestraHasta20_ConNumeroSoloLosVisibles()
    {
        var pedidos = Enumerable.Range(0, 22).Select(_ => Guid.NewGuid()).ToList();
        _pedidos.Numeros[pedidos[1]] = "AAAA222222";
        ElInventarioRechaza(422, "INV-CONTEO-MENOR-QUE-RESERVAS", new RechazoDeConteoDelInventario(pedidos, 22));

        var reservan = (await Caso().Registrar(Merma(Guid.NewGuid()))).Valor.Escritura.Rechazo!.Pedidos!;

        Assert.Equal(22, reservan.Total);
        Assert.Equal(20, reservan.Mostrados.Count);
        Assert.Equal([null, "AAAA222222", null], reservan.Mostrados.Take(3).Select(p => p.Numero));
        Assert.Equal(["numeros ayacucho 20"], _pedidos.Llamadas);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-28")]
    public async Task ConPedidosCaidoSeDiceSoloCuantosSon()
    {
        _pedidos.Caido = true;
        ElInventarioRechaza(422, "INV-CONTEO-MENOR-QUE-RESERVAS", new RechazoDeConteoDelInventario([Guid.NewGuid()], 22));

        var rechazo = (await Caso().Registrar(Merma(Guid.NewGuid()))).Valor.Escritura.Rechazo!;

        Assert.Equal(22, rechazo.Pedidos!.Total);
        Assert.Empty(rechazo.Pedidos.Mostrados);
    }
}
