using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

/// <summary><c>ecommerce-indicadores</c> T04: la atribución de las ventas por sucursal y formato y el estado de un pedido en una sucursal, con las reglas vigentes de Pedidos (PED-20, PED-43).</summary>
public sealed class CifrasDeVentasTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private static DatosPersistidosDeLinea Impresa(
        string? fuente, int cantidad = 1, decimal importe = 50m, EstadoDeLineaImpresa estado = EstadoDeLineaImpresa.Confirmado, Guid? edicion = null, string titulo = "Libro") =>
        new(Guid.NewGuid(), edicion ?? Guid.NewGuid(), false, titulo, null, cantidad, importe / cantidad, importe, fuente, false, null, null, estado, null, null, null, null,
            estado == EstadoDeLineaImpresa.Anulado ? Ahora : null, null);

    private static DatosPersistidosDeLinea Digital(decimal importe = 20m, EstadoDeLineaDigital estado = EstadoDeLineaDigital.Disponible, Guid? edicion = null, string titulo = "Libro digital") =>
        new(Guid.NewGuid(), edicion ?? Guid.NewGuid(), true, titulo, null, 1, importe, importe, null, false, null, null, null, estado, null, null, null,
            estado == EstadoDeLineaDigital.Anulado ? Ahora : null, null);

    private static Pedido Pedido(decimal envio, string? recojo, params DatosPersistidosDeLinea[] lineas) => Pedido(envio, recojo, TipoDeEntregaDelPedido.Recojo, lineas);

    private static Pedido Pedido(decimal envio, string? recojo, TipoDeEntregaDelPedido tipo, params DatosPersistidosDeLinea[] lineas)
    {
        var impresas = lineas.Where(l => !l.EsDigital).Select(l => l.EstadoImpreso!.Value).ToList();
        var digitales = lineas.Where(l => l.EsDigital).Select(l => l.EstadoDigital!.Value).ToList();
        return BabelHub.Ecommerce.Domain.Pedidos.Pedido.Rehidratar(new DatosPersistidosDePedido(
            Guid.NewGuid(), "AAAA222222", Guid.NewGuid(), tipo, recojo, tipo == TipoDeEntregaDelPedido.Domicilio ? "ayacucho" : null, envio, lineas.Sum(l => l.Importe) + envio,
            DerivacionDelEstadoDelPedido.Derivar(impresas, digitales), Ahora, null, null, null, null, null, new("t-1", Ahora), new("p-1", Ahora), null, lineas));
    }

    private static PedidoVendido Vendido(Pedido pedido, DateTimeOffset? aprobadoEn = null) => new(pedido, aprobadoEn ?? Ahora);

    [Fact]
    [Trait("Criterio", "AC-KPI-04")]
    public void Sumar_SinLasLineasAnuladasNiElEnvio_YSinDescontarDevoluciones()
    {
        // Una devolución posterior no cambia la línea: las ventas son brutas.
        var conEnvio = Pedido(10m, null, TipoDeEntregaDelPedido.Domicilio, Impresa("ayacucho", 2, 100m, EstadoDeLineaImpresa.Entregado));
        var conAnulada = Pedido(0m, "ayacucho", Impresa("ayacucho", 1, 40m, EstadoDeLineaImpresa.Anulado), Impresa("ayacucho", 3, 60m));

        var ventas = CifrasDeVentas.Sumar([Vendido(conEnvio), Vendido(conAnulada)], soloDeLaSucursal: null);

        Assert.Equal(160m, ventas.PorSucursal.Sum(v => v.Importe));
        Assert.Equal(5, ventas.PorSucursal.Sum(v => v.Unidades));
        Assert.Equal(10m, ventas.Envio);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-20")]
    public void Sumar_LaRedSeparaFormatosYEnvio_YUnaSucursalNoVeDigitalesNiEnvio()
    {
        var pedido = Pedido(10m, null, TipoDeEntregaDelPedido.Domicilio, Impresa("ayacucho", 3, 90m), Digital(15m), Digital(25m));

        var red = CifrasDeVentas.Sumar([Vendido(pedido)], null);
        var sucursal = CifrasDeVentas.Sumar([Vendido(pedido)], "ayacucho");

        Assert.Equal([new SumaDeVentas("ayacucho", false, 3, 90m), new SumaDeVentas(null, true, 2, 40m)], red.PorSucursal);
        Assert.Equal(10m, red.Envio);
        Assert.Equal([new SumaDeVentas("ayacucho", false, 3, 90m)], sucursal.PorSucursal);
        Assert.Null(sucursal.Envio);
        Assert.All(sucursal.PorEdicion, e => Assert.False(e.EsDigital));
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-05")]
    public void Sumar_CadaLineaCuentaUnaVezEnLaSucursalQueLaAtiende()
    {
        var dosSucursales = Pedido(0m, null, Impresa("ayacucho", importe: 10m), Impresa("cusco", importe: 20m), Digital(30m));
        var aDomicilio = Pedido(5m, null, TipoDeEntregaDelPedido.Domicilio, Impresa("cusco", importe: 40m));
        // Un recojo anterior a la venta por sucursal: cuenta en su sucursal de recojo aunque la mercadería viniera de otra (PED-43).
        var recojoAntiguo = Pedido(0m, "ayacucho", Impresa("lima", importe: 50m));
        var sinSucursal = Pedido(0m, null, TipoDeEntregaDelPedido.Domicilio, Impresa(null, importe: 60m));
        PedidoVendido[] vendidos = [Vendido(dosSucursales), Vendido(aDomicilio), Vendido(recojoAntiguo), Vendido(sinSucursal)];

        var red = CifrasDeVentas.Sumar(vendidos, null);
        var ayacucho = CifrasDeVentas.Sumar(vendidos, "ayacucho");
        var cusco = CifrasDeVentas.Sumar(vendidos, "cusco");
        var lima = CifrasDeVentas.Sumar(vendidos, "lima");

        Assert.Equal(
            [new SumaDeVentas("ayacucho", false, 2, 60m), new SumaDeVentas("cusco", false, 2, 60m), new SumaDeVentas(null, false, 1, 60m), new SumaDeVentas(null, true, 1, 30m)],
            red.PorSucursal);
        Assert.Equal(210m, red.PorSucursal.Sum(v => v.Importe));
        Assert.Equal((60m, 60m), (ayacucho.PorSucursal.Sum(v => v.Importe), cusco.PorSucursal.Sum(v => v.Importe)));
        Assert.Empty(lima.PorSucursal);
    }

    [Fact]
    public void Sumar_PorEdicion_JuntaSusVentasConElTituloYElInstanteDeLaMasReciente()
    {
        var edicion = Guid.NewGuid();
        var vieja = Vendido(Pedido(0m, "ayacucho", Impresa("ayacucho", 1, 10m, edicion: edicion, titulo: "Título antiguo")), Ahora.AddDays(-3));
        var nueva = Vendido(Pedido(0m, "cusco", Impresa("cusco", 2, 30m, edicion: edicion, titulo: "Título nuevo")), Ahora.AddDays(-1));

        var red = CifrasDeVentas.Sumar([nueva, vieja], null);
        var ayacucho = CifrasDeVentas.Sumar([nueva, vieja], "ayacucho");

        Assert.Equal([new SumaPorEdicion(edicion, false, 3, 40m, "Título nuevo", Ahora.AddDays(-1))], red.PorEdicion);
        Assert.Equal([new SumaPorEdicion(edicion, false, 1, 10m, "Título antiguo", Ahora.AddDays(-3))], ayacucho.PorEdicion);
    }

    [Fact]
    public void Sumar_UnPedidoConDosCobrosCuentaUnaVez_YUnoTodoAnuladoNoAportaNiEnvio()
    {
        var pedido = Pedido(5m, null, TipoDeEntregaDelPedido.Domicilio, Impresa("cusco", importe: 40m));
        var anulado = Pedido(7m, null, TipoDeEntregaDelPedido.Domicilio, Impresa("cusco", importe: 40m, estado: EstadoDeLineaImpresa.Anulado), Digital(estado: EstadoDeLineaDigital.Anulado));

        var red = CifrasDeVentas.Sumar([Vendido(pedido, Ahora.AddHours(-2)), Vendido(pedido), Vendido(anulado)], null);

        Assert.Equal([new SumaDeVentas("cusco", false, 1, 40m)], red.PorSucursal);
        Assert.Equal(5m, red.Envio);
        Assert.Equal(Ahora.AddHours(-2), Assert.Single(red.PorEdicion).VentaMasReciente);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-07")]
    public void PorEstado_LaRedUsaElEstadoDelPedido_YUnaSucursalElQueResultaSoloDeSusLineas()
    {
        var mixto = Pedido(0m, null, Impresa("ayacucho", estado: EstadoDeLineaImpresa.Entregado), Impresa("cusco"), Digital());
        var aDomicilio = Pedido(5m, null, TipoDeEntregaDelPedido.Domicilio, Impresa("ayacucho", estado: EstadoDeLineaImpresa.Despachado));
        var soloDigital = Pedido(0m, null, Digital());
        Pedido[] pedidos = [mixto, aDomicilio, soloDigital];

        var red = CifrasDeVentas.PorEstado(pedidos, null);
        var ayacucho = CifrasDeVentas.PorEstado(pedidos, "ayacucho");
        var cusco = CifrasDeVentas.PorEstado(pedidos, "cusco");

        Assert.Equal([new PedidosPorEstadoDerivado(EstadoDePedido.Confirmado, 1), new(EstadoDePedido.Despachado, 1), new(EstadoDePedido.Entregado, 1)], red);
        Assert.Equal([new PedidosPorEstadoDerivado(EstadoDePedido.Despachado, 1), new(EstadoDePedido.Entregado, 1)], ayacucho);
        Assert.Equal([new PedidosPorEstadoDerivado(EstadoDePedido.Confirmado, 1)], cusco);
    }

    [Fact]
    public void Clasificar_DiceLaSucursalYElFormatoDeCadaLineaPedida_YConSucursalOmiteLasAjenas()
    {
        var recojoAntiguo = Pedido(0m, "ayacucho", Impresa("lima"), Digital());
        var otro = Pedido(0m, null, Impresa("cusco", estado: EstadoDeLineaImpresa.Anulado));
        Guid[] pedidas = [.. recojoAntiguo.Lineas.Select(l => l.Id), otro.Lineas[0].Id, Guid.NewGuid()];

        var red = CifrasDeVentas.Clasificar([recojoAntiguo, otro], pedidas, null);
        var ayacucho = CifrasDeVentas.Clasificar([recojoAntiguo, otro], pedidas, "ayacucho");

        Assert.Equal(
            new[] { (recojoAntiguo.Lineas[0].Id, (string?)"ayacucho", false), (recojoAntiguo.Lineas[1].Id, null, true), (otro.Lineas[0].Id, "cusco", false) }.OrderBy(l => l.Item1),
            red.Select(l => (l.LineaId, l.CodigoDeSucursal, l.EsDigital)).OrderBy(l => l.LineaId));
        Assert.Equal([new LineaAtribuida(recojoAntiguo.Lineas[0].Id, "ayacucho", false)], ayacucho);
    }
}
