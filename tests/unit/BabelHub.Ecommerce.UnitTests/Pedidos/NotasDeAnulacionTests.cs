using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;
using BabelHub.Ecommerce.UnitTests.Auditoria;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Plataforma;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

/// <summary><c>ecommerce-comprobantes</c> T06: las notas de los reembolsos completados, las pendientes, el reintento, la alerta y su consulta.</summary>
public sealed class NotasDeAnulacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private readonly RepositorioDeDocumentosEnMemoria _documentos = new();
    private readonly ReembolsosCompletadosFalsos _reembolsos = new();
    private readonly AuditoriaDePedidosEspia _auditoria = new();
    private readonly AlertasTecnicasEspia _alertas = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();
    private readonly RelojFijo _reloj = new(Ahora);

    private AutorizadorDePedidos Autorizador(ActorDePrueba actor) => new(actor, _denegaciones, new ResolucionDeSucursalFalsa());

    private EmitirNotasDeAnulacion Trabajo(ActorDePrueba? actor = null) =>
        new(Autorizador(actor ?? ActorDePrueba.DelSistema()), new RepositorioDePedidosFalso(), _documentos, _reembolsos, new UnidadDeTrabajoEspia(), new GeneradorDeCodigosFalso(), new EmisorFalso(), _auditoria, _alertas, _reloj);

    private ControlesDeGestionDePedidos Controles() => new(new LimitesPermisivosDePedidos(), new EstadoDeCuentaFalso(), new RepositorioDePedidosFalso());

    /// <summary>Un comprobante de 100,00: una línea de 88,20 y el envío de 11,80.</summary>
    private Comprobante Sembrar()
    {
        var texto = new AceptacionDeTexto("t-1", Ahora);
        var pedido = Pedido.Crear(new DatosDePedidoNuevo(
            Guid.NewGuid(), "ABCD234567", Guid.NewGuid(), TipoDeEntregaDelPedido.Domicilio, null, "ayacucho", 11.80m, 100m,
            ContactoDeEntrega.Crear("Ana Pérez", "987654321", "Jr. Lima 123"), texto, texto, null,
            [new DatosDeLineaNueva(Guid.NewGuid(), Guid.NewGuid(), false, "Álgebra", "9780000000001", 1, 88.20m, 88.20m, "ayacucho", false, null, null)],
            Ahora, [new EnvioDeSucursal("ayacucho", 11.80m)])).Pedido!;
        var comprobante = Comprobante.Emitir(
            Guid.NewGuid(), pedido, DatosDelAdquirente.DeBoleta("Ana Pérez", TipoDeDocumentoDeIdentidad.Dni, "12345678").Datos!, new EmisorFalso().Actual,
            new NumeroDelDocumento(SerieDeDocumento.Boletas, _documentos.Documentos.Count + 1), CodigoDeVerificacion.DeBytes(new byte[16]), Ahora);
        _documentos.Documentos.Add(comprobante);
        return comprobante;
    }

    private ReembolsoDeLoComprado Reembolso(Comprobante comprobante, decimal deLaLinea, decimal envio = 0m, DateTimeOffset? completadoEn = null) =>
        _reembolsos.Agregar(new ReembolsoDeLoComprado(
            Guid.NewGuid(), comprobante.PedidoId, [new LineaReembolsada(comprobante.Filas[0].LineaDePedidoId!.Value, deLaLinea)], envio, deLaLinea + envio, completadoEn ?? Ahora));

    private IEnumerable<NotaDeAnulacion> Notas => _documentos.Documentos.OfType<NotaDeAnulacion>();

    [Fact]
    [Trait("Criterio", "AC-CPB-19")]
    public async Task CadaReembolsoDaUnaSolaNotaCorrelativa_YElDeUnPedidoSinComprobanteNingunaAunqueSeRecorraDosVeces()
    {
        var comprobante = Sembrar();
        var primero = Reembolso(comprobante, 28.20m, 11.80m);
        var segundo = Reembolso(comprobante, 60m);
        _reembolsos.Agregar(new ReembolsoDeLoComprado(Guid.NewGuid(), Guid.NewGuid(), [new LineaReembolsada(Guid.NewGuid(), 5m)], 0m, 5m, Ahora.AddDays(-3)));
        _reembolsos.TamanoDePagina = 1;

        var una = (await Trabajo().Emitir()).Valor;
        var otra = (await Trabajo().Emitir()).Valor;

        Assert.Equal((2, 0, 0, 0), (una.Emitidas, una.Pendientes, otra.Emitidas, otra.Pendientes));
        Assert.Equal(["BC01-1", "BC01-2"], Notas.Select(n => n.Numero.ToString()).Order(StringComparer.Ordinal));
        Assert.Equal(new[] { primero.ReembolsoId, segundo.ReembolsoId }.Order(), Notas.Select(n => n.ReembolsoId).Order());
        Assert.Equal(EstadoDelComprobante.Anulado, comprobante.EstadoCon(Notas.Sum(n => n.Importes.Total)));
        Assert.All(_documentos.Bloqueos, Assert.True);
        Assert.Empty(_documentos.Pendientes);
        Assert.Empty(_alertas.Alertas);
        // Una anotación que quedó de una pasada solapada se limpia al ver que la nota ya existe.
        await _documentos.AnotarNotaPendiente(new NotaPorEmitir(primero.ReembolsoId, comprobante.PedidoId, Ahora.AddDays(-3)));
        await Trabajo().Emitir();
        Assert.Empty(_documentos.Pendientes);
        Assert.Empty(_alertas.Alertas);
        Assert.Equal(2, _auditoria.Solicitudes.Count(s => s.Accion == AccionesAuditables.DocumentoDeCompraEmitido && s.Detalle!["tipo"] == "nota-de-boleta"));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-26")]
    public async Task UnaFallaLaDejaPendienteSinRepetirla_AlertaPasadas24Horas_YAlVolverSeEmiteUnaSola()
    {
        var comprobante = Sembrar();
        var reembolso = Reembolso(comprobante, 40m, completadoEn: Ahora.AddHours(-23));
        _documentos.FallosAlAgregar = 2;

        var primera = (await Trabajo().Emitir()).Valor;
        var sinAlerta = _alertas.Alertas.Count;
        _reloj.Ahora = _reloj.Ahora.AddHours(2);
        await Trabajo().Emitir();
        var vista = (await new ConsultaDeNotasPendientes(Autorizador(ActorDePrueba.DeAdministradorCentral()), Controles(), _documentos, _reloj).Listar()).Valor;

        Assert.Equal((0, 1, 0), (primera.Emitidas, primera.Pendientes, sinAlerta));
        Assert.Equal(EmitirNotasDeAnulacion.AlertaPendiente, Assert.Single(_alertas.Alertas).Motivo);
        Assert.Equal((reembolso.ReembolsoId, comprobante.PedidoId, true), vista.Select(n => (n.ReembolsoId, n.PedidoId, n.Atrasada)).Single());
        Assert.Empty(Notas);

        comprobante.Anonimizar(_reloj.Ahora);
        await Trabajo().Emitir();
        await Trabajo().Emitir();

        var nota = Assert.Single(Notas);
        Assert.Equal((null, null), (nota.Adquirente, nota.CodigoDeCliente));
        Assert.Empty(_documentos.Pendientes);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-26")]
    public async Task SiPagosNoRespondeLaPasadaFalla_YSoloElSistemaYLaAdministracionLlegan()
    {
        _reembolsos.Caido = true;

        var sinPagos = await Trabajo().Emitir();
        var porUnaPersona = await Trabajo(ActorDePrueba.DeAdministradorCentral()).Emitir();
        var deUnCliente = await new ConsultaDeNotasPendientes(Autorizador(ActorDePrueba.DeCliente()), Controles(), _documentos, _reloj).Listar();

        Assert.Equal(CategoriaDeError.NoDisponible, sinPagos.Error!.Categoria);
        Assert.Equal((CategoriaDeError.Prohibido, CategoriaDeError.Prohibido), (porUnaPersona.Error!.Categoria, deUnCliente.Error!.Categoria));
    }
}
