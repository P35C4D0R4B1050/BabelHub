using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Domain.Pedidos;
using BabelHub.Ecommerce.UnitTests.Plataforma;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

/// <summary><c>ecommerce-comprobantes</c> T05: la emisión dentro de la confirmación de la compra, su auditoría, la falla por excepción, la compra sin datos y las reglas que Carrito pide por su puerto.</summary>
public sealed class EmisionDeComprobantesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private readonly RepositorioDePedidosFalso _pedidos = new();
    private readonly RepositorioDeDocumentosEnMemoria _documentos = new();
    private readonly AuditoriaDePedidosEspia _auditoria = new();

    private ConfirmarCompra Caso(bool conEmisor = true) =>
        new(
            _pedidos, new MarcaDeCancelacionFalsa(), new AccesosDeBibliotecaFalsos(), new GeneradorDeNumerosFalso(), _auditoria, new NotificadorDePedidosEspia(), new RelojFijo(Ahora),
            conEmisor ? new EmisionDeComprobantes(_documentos, new GeneradorDeCodigosFalso(), new EmisorFalso(), _auditoria, new RelojFijo(Ahora)) : null);

    private static CompraAprobada Compra(DatosDeComprobante? comprobante, bool anterior = false) =>
        new(
            Guid.NewGuid(), Guid.NewGuid(), TipoDeEntregaDeCompra.Recojo, "LIM", null, 0m, 50m, null,
            [new(TextoLegalDeCompra.Terminos, "t-1", Ahora), new(TextoLegalDeCompra.Privacidad, "p-1", Ahora)],
            [new LineaDeCompraAprobada(Guid.NewGuid(), Guid.NewGuid(), false, "Estructuras de datos", "9780000000001", 1, 50m, 50m, "LIM", false, null, null)],
            Comprobante: comprobante, CompraAnterior: anterior);

    private static DatosDeComprobante Boleta() => DatosDeComprobante.Boleta("Nombre-Centinela", TipoDeDocumentoDeCompra.Dni, "87654321");

    private static DatosDeComprobante Factura() => DatosDeComprobante.Factura("20123456786", "Razon-Centinela SAC", "Av. Centinela 123, Lima");

    [Fact]
    [Trait("Criterio", "AC-CPB-04")]
    public async Task UnaCompraConDatosEmiteUnSoloComprobantePorPedido_ConSuSeriePropia_AunqueSeRepitaElAviso()
    {
        var boleta = Compra(Boleta());
        var factura = Compra(Factura());

        Assert.Equal(ResultadoDeConfirmarCompra.Creado, await Caso().Confirmar(boleta));
        Assert.Equal(ResultadoDeConfirmarCompra.Creado, await Caso().Confirmar(boleta));
        Assert.Equal(ResultadoDeConfirmarCompra.Creado, await Caso().Confirmar(factura));

        Assert.Equal(["B001-1", "F001-1"], _documentos.Documentos.Select(d => d.Numero.ToString()));
        Assert.Equal([boleta.PedidoId, factura.PedidoId], _documentos.Documentos.Select(d => d.PedidoId));
        Assert.Equal(50m, _documentos.Documentos[0].Importes.Total);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-21")]
    public async Task LaEmisionSeAuditaConTipoYNumeroSinDatosPersonales()
    {
        var compra = Compra(Factura());

        await Caso().Confirmar(compra);

        var registro = Assert.Single(_auditoria.Solicitudes, s => s.Accion == AccionesAuditables.DocumentoDeCompraEmitido);
        Assert.Equal(("pedido", compra.PedidoId.ToString("D")), (registro.ObjetoTipo, registro.ObjetoId));
        Assert.Equal(["numero:F001-1", "tipo:factura"], registro.Detalle!.Select(d => $"{d.Key}:{d.Value}").Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-21")]
    public async Task ConLaAuditoriaCaidaLaCompraConDatosLanza_EnVezDeResponderFallo()
    {
        _auditoria.Caida = true;

        await Assert.ThrowsAsync<AuditoriaNoDisponibleException>(() => Caso().Confirmar(Compra(Boleta())));
        // La que no los trae conserva su respuesta de siempre.
        Assert.Equal(ResultadoDeConfirmarCompra.Fallo, await Caso().Confirmar(Compra(null, anterior: true)));

        // Cae justo al auditar el documento: también lanza.
        _auditoria.Caida = false;
        _auditoria.CaeDespuesDe = _auditoria.Solicitudes.Count + 1;
        await Assert.ThrowsAsync<AuditoriaNoDisponibleException>(() => Caso().Confirmar(Compra(Boleta())));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-06")]
    public async Task UnaEmisionQueFallaLanzaSinRepetirLosDatos_YSinQuienEmitaTambien()
    {
        _documentos.FallosAlAgregar = 1;

        var alGuardar = await Assert.ThrowsAsync<InvalidOperationException>(() => Caso().Confirmar(Compra(Boleta())));
        var sinEmisor = await Assert.ThrowsAsync<InvalidOperationException>(() => Caso(conEmisor: false).Confirmar(Compra(Boleta())));
        var invalidos = await Assert.ThrowsAsync<InvalidOperationException>(() => Caso().Confirmar(Compra(DatosDeComprobante.Boleta("Nombre-Centinela", TipoDeDocumentoDeCompra.Dni, "123"))));

        Assert.All(new[] { alGuardar, sinEmisor, invalidos }, e => Assert.DoesNotContain("Centinela", e.ToString(), StringComparison.Ordinal));
        Assert.Empty(_documentos.Documentos);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-23")]
    public async Task UnaCompraAnteriorSinDatosCreaSuPedidoSinDocumento()
    {
        Assert.Equal(ResultadoDeConfirmarCompra.Creado, await Caso().Confirmar(Compra(null, anterior: true)));

        Assert.Single(_pedidos.Pedidos);
        Assert.Empty(_documentos.Documentos);
        Assert.DoesNotContain(_auditoria.Solicitudes, s => s.Accion == AccionesAuditables.DocumentoDeCompraEmitido);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-06")]
    [Trait("Criterio", "AC-CPB-23")]
    public async Task UnaCompraNuevaSinDatosNoCreaElPedido_YLaRepeticionDeUnPedidoYaCreadoSigueRespondiendoCreado()
    {
        var nueva = Compra(null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Caso().Confirmar(nueva));

        Assert.Empty(_pedidos.Pedidos);
        Assert.Empty(_documentos.Documentos);

        var anterior = Compra(null, anterior: true);
        await Caso().Confirmar(anterior);
        Assert.Equal(ResultadoDeConfirmarCompra.Creado, await Caso().Confirmar(anterior with { CompraAnterior = false }));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-02")]
    public void LasReglasAceptanLoValidoYaRecortado_YNombranSoloLosCamposQueNoCumplen()
    {
        var reglas = new ReglasDelComprobanteDePedidos();

        var boleta = reglas.Validar(DatosDeComprobante.Boleta("  Ana Pérez ", TipoDeDocumentoDeCompra.CarneDeExtranjeria, " ABC123456 ")).Valor;
        var factura = reglas.Validar(Factura()).Valor;
        var mala = reglas.Validar(DatosDeComprobante.Factura("20123456780", "", "corta")).Valor;
        var sinNada = reglas.Validar(DatosDeComprobante.Boleta(null, null, null)).Valor;

        Assert.Equal(("Ana Pérez", TipoDeDocumentoDeCompra.CarneDeExtranjeria, "ABC123456"), (boleta.Datos!.Nombre, boleta.Datos.TipoDeDocumento!.Value, boleta.Datos.NumeroDeDocumento));
        Assert.Empty(boleta.CamposInvalidos);
        Assert.Equal(TipoDeComprobanteDeCompra.Factura, factura.Datos!.Tipo);
        Assert.Null(mala.Datos);
        Assert.Equal([CampoDelComprobante.Ruc, CampoDelComprobante.RazonSocial, CampoDelComprobante.DireccionFiscal], mala.CamposInvalidos);
        Assert.Equal([CampoDelComprobante.Nombre, CampoDelComprobante.TipoDeDocumento, CampoDelComprobante.NumeroDeDocumento], sinNada.CamposInvalidos);
    }
}
