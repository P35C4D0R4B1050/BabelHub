using BabelHub.Inventario.Domain.Fuentes;

namespace BabelHub.Inventario.UnitTests.Fuentes;

/// <summary>
/// <c>web-paneles-de-gestion</c> T02: la función pura que da las unidades vendidas por sucursal y edición (FUE-21, FUE-22, SEL-46), de la que salen tanto la cifra de la sucursal como la de cada edición (PNL-09, D03). Las ventas
/// llegan sin los pedidos anulados.
/// </summary>
public sealed class CalculadoraDeUnidadesVendidasTests
{
    private static readonly Guid Ayacucho = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Cusco = Guid.Parse("00000000-0000-0000-0000-000000000002");

    [Fact]
    [Trait("Criterio", "AC-PNL-09")]
    public void CadaEdicionSumaSusPedidosYRestaLoDevuelto_YLaSumaEsLaCifraDeLaSucursal()
    {
        var rayuela = Guid.NewGuid();
        var catedral = Guid.NewGuid();
        var devuelto = Guid.NewGuid();

        var vendidas = UnidadesVendidas.Calcular(
            [new(Guid.NewGuid(), rayuela, Ayacucho, 3), new(devuelto, catedral, Ayacucho, 4), new(Guid.NewGuid(), catedral, Cusco, 7)],
            [new(devuelto, catedral, 1)]);

        Assert.Equal(3, vendidas.De(Ayacucho, rayuela));
        Assert.Equal(3, vendidas.De(Ayacucho, catedral));
        Assert.Equal(6, vendidas.DeLaSucursal(Ayacucho));
        Assert.Equal(vendidas.DeLaSucursal(Ayacucho), vendidas.De(Ayacucho, rayuela) + vendidas.De(Ayacucho, catedral));
        Assert.Equal(7, vendidas.DeLaSucursal(Cusco));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-09")]
    public void LoDevueltoDeUnPedidoRepartidoSeRestaUnaVez_PorSucursalAscendente_SinPasarDeLoVendidoEnCadaUna()
    {
        var libro = Guid.NewGuid();
        var pedido = Guid.NewGuid();

        // El orden de las ventas no cambia el reparto: primero la sucursal de identificador menor (SEL-46).
        var vendidas = UnidadesVendidas.Calcular(
            [new(pedido, libro, Cusco, 2), new(pedido, libro, Ayacucho, 3)],
            [new(pedido, libro, 2), new(pedido, libro, 2)]);

        Assert.Equal(0, vendidas.De(Ayacucho, libro));
        Assert.Equal(1, vendidas.De(Cusco, libro));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-09")]
    public void UnaVentaRepetidaCuentaUnaVez_LoDevueltoDeMasNoDejaNegativos_YLoSinVentaEsCero()
    {
        var libro = Guid.NewGuid();
        var pedido = Guid.NewGuid();

        var vendidas = UnidadesVendidas.Calcular(
            [new(pedido, libro, Ayacucho, 2), new(pedido, libro, Ayacucho, 5), new(Guid.NewGuid(), libro, Ayacucho, 0), new(Guid.NewGuid(), libro, Ayacucho, -3)],
            [new(pedido, libro, 99), new(Guid.NewGuid(), libro, 4), new(pedido, libro, -7)]);

        Assert.Equal(0, vendidas.De(Ayacucho, libro));
        Assert.Equal(0, vendidas.De(Cusco, libro));
        Assert.Equal(0, vendidas.DeLaSucursal(Cusco));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-09")]
    public void LasCifrasEnormesSeTopanSinDesbordarse()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        var vendidas = UnidadesVendidas.Calcular([new(Guid.NewGuid(), a, Ayacucho, int.MaxValue), new(Guid.NewGuid(), a, Ayacucho, int.MaxValue), new(Guid.NewGuid(), b, Ayacucho, 1)], []);

        Assert.Equal(int.MaxValue, vendidas.De(Ayacucho, a));
        Assert.Equal(int.MaxValue, vendidas.DeLaSucursal(Ayacucho));
    }
}
