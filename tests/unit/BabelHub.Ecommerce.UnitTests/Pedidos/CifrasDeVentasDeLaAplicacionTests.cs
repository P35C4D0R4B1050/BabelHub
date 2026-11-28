using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Soporte;
using PedidoDeDominio = BabelHub.Ecommerce.Domain.Pedidos.Pedido;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

/// <summary><c>ecommerce-indicadores</c> T08: las cifras de ventas de Pedidos con su alcance comprobado en la Aplicación (KPI-02).</summary>
public sealed class CifrasDeVentasDeLaAplicacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private readonly RepositorioDePedidosFalso _repositorio = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();

    private ICifrasDeVentas Caso(ActorDePrueba actor) =>
        new CifrasDeVentasDeLaAplicacion(new AutorizadorDePedidos(actor, _denegaciones, new ResolucionDeSucursalFalsa()), _repositorio);

    private static ActorDePrueba DeAyacucho() => ActorDePrueba.DeEncargadoDe(ResolucionDeSucursalFalsa.Ayacucho);

    private PedidoDeDominio Sembrar(string numero, params string[] fuentes)
    {
        var lineas = fuentes.Select(f => new DatosDeLineaNueva(Guid.NewGuid(), Guid.NewGuid(), false, "Libro", null, 1, 50m, 50m, f, false, null, null)).ToArray();
        var datos = new DatosDePedidoNuevo(
            Guid.NewGuid(), numero, Guid.NewGuid(), TipoDeEntregaDelPedido.Recojo, null, null, 0m, lineas.Sum(l => l.Importe), null, new("t-1", Ahora), new("p-1", Ahora), null, lineas, Ahora);
        var pedido = PedidoDeDominio.Crear(datos).Pedido!;
        Assert.True(_repositorio.Agregar(pedido).Result);
        return pedido;
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-04")]
    public async Task LasVentasSonDeLosPedidosDeEsosCobros_YUnCobroSinPedidoNoAporta()
    {
        var uno = Sembrar("AAAA222222", "AYA", "CUS");
        Sembrar("BBBB333333", "AYA");
        CobroDeUnPedido[] cobros = [new(uno.Id, Ahora), new(Guid.NewGuid(), Ahora)];

        var red = (await Caso(ActorDePrueba.DeAdministradorCentral()).Ventas(cobros, null)).Valor;
        var sucursal = (await Caso(DeAyacucho()).Ventas(cobros, "AYA")).Valor;

        Assert.Equal(new[] { new VentaPorSucursal("AYA", false, 1, 50m), new VentaPorSucursal("CUS", false, 1, 50m) }, red.PorSucursal);
        Assert.Equal(0m, red.Envio);
        Assert.Equal(2, red.PorEdicion.Count);
        Assert.Equal(new[] { new VentaPorSucursal("AYA", false, 1, 50m) }, sucursal.PorSucursal);
        Assert.Null(sucursal.Envio);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-05")]
    public async Task ClasificarDiceLaSucursalDeCadaLinea_YElEncargadoSoloRecibeLasSuyasSinEvento()
    {
        var pedido = Sembrar("AAAA222222", "AYA", "CUS");
        Guid[] lineas = [.. pedido.Lineas.Select(l => l.Id), Guid.NewGuid()];

        var red = (await Caso(ActorDePrueba.DeAdministradorCentral()).ClasificarLineas(lineas, null)).Valor;
        var sucursal = (await Caso(DeAyacucho()).ClasificarLineas(lineas, "AYA")).Valor;
        var ninguna = (await Caso(DeAyacucho()).ClasificarLineas([], "AYA")).Valor;

        Assert.Equal(["AYA", "CUS"], red.Select(l => l.CodigoDeSucursal!).Order());
        Assert.Equal(pedido.Lineas[0].Id, Assert.Single(sucursal).LineaId);
        Assert.Empty(ninguna);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-02")]
    [InlineData("otra-sucursal", "AYA", CategoriaDeError.Prohibido)]
    [InlineData("encargado", "CUS", CategoriaDeError.Prohibido)]
    [InlineData("encargado", null, CategoriaDeError.Prohibido)]
    [InlineData("sin-sucursal", "AYA", CategoriaDeError.Prohibido)]
    [InlineData("logistica", "AYA", CategoriaDeError.Prohibido)]
    [InlineData("cliente", null, CategoriaDeError.Prohibido)]
    [InlineData("visitante", null, CategoriaDeError.NoAutenticado)]
    public async Task NadieMasRecibeCifras_ConUnSoloEventoPorIntento_YSinLeer(string quien, string? sucursal, CategoriaDeError categoria)
    {
        Sembrar("AAAA222222", "AYA");
        var leidas = _repositorio.Llamadas.Count;
        var actor = quien switch
        {
            "otra-sucursal" => ActorDePrueba.DeEncargadoDe(ResolucionDeSucursalFalsa.Cusco),
            "encargado" => DeAyacucho(),
            "sin-sucursal" => ActorDePrueba.DeEncargadoDe(Guid.Empty),
            "logistica" => ActorDePrueba.DePersonalDeLogistica(),
            "cliente" => ActorDePrueba.DeCliente(),
            _ => ActorDePrueba.Anonimo(),
        };

        var ventas = await Caso(actor).Ventas([new CobroDeUnPedido(Guid.NewGuid(), Ahora)], sucursal);
        Assert.Single(_denegaciones.Eventos);
        var lineas = await Caso(actor).ClasificarLineas([Guid.NewGuid()], sucursal);

        Assert.Equal((categoria, categoria), (ventas.Error!.Categoria, lineas.Error!.Categoria));
        Assert.Equal(2, _denegaciones.Eventos.Count);
        Assert.Equal(leidas, _repositorio.Llamadas.Count);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-07")]
    public async Task LosPedidosPorEstadoSonLosCreadosEnElPeriodo_ParaUnaSucursalSegunSusLineas()
    {
        Sembrar("AAAA222222", "AYA", "CUS");
        Sembrar("BBBB333333", "CUS");

        var red = (await Caso(ActorDePrueba.DeAdministradorCentral()).PedidosPorEstado(Ahora.AddDays(-7), Ahora.AddTicks(1), null)).Valor;
        var sucursal = (await Caso(DeAyacucho()).PedidosPorEstado(Ahora.AddDays(-7), Ahora.AddTicks(1), "AYA")).Valor;
        // El final del periodo no se incluye.
        var antes = (await Caso(ActorDePrueba.DeAdministradorCentral()).PedidosPorEstado(Ahora.AddDays(-7), Ahora, null)).Valor;
        var largo = await Caso(ActorDePrueba.DeAdministradorCentral()).PedidosPorEstado(Ahora.AddDays(-92), Ahora, null);
        var ajeno = await Caso(DeAyacucho()).PedidosPorEstado(Ahora.AddDays(-7), Ahora, "CUS");

        Assert.Equal([new PedidosEnUnEstado(EstadoVisibleDelPedido.Confirmado, 2)], red);
        Assert.Equal([new PedidosEnUnEstado(EstadoVisibleDelPedido.Confirmado, 1)], sucursal);
        Assert.Empty(antes);
        Assert.Equal(CategoriaDeError.Validacion, largo.Error!.Categoria);
        Assert.Equal(CategoriaDeError.Prohibido, ajeno.Error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
    }

    [Fact]
    public async Task SeClasificanHasta500LineasPorLote()
    {
        var resultado = await Caso(ActorDePrueba.DeAdministradorCentral()).ClasificarLineas([.. Enumerable.Range(0, 501).Select(_ => Guid.NewGuid())], null);

        Assert.Equal(CategoriaDeError.Validacion, resultado.Error!.Categoria);
    }
}
