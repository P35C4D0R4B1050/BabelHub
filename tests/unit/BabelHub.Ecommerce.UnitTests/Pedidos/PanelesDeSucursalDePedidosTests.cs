using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Soporte;
using PedidoDeDominio = BabelHub.Ecommerce.Domain.Pedidos.Pedido;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

/// <summary>
/// <c>web-paneles-de-gestion</c> T12: lo que las pantallas de gestión leen de Pedidos (PNL-04, PNL-28): cuántos pedidos de recojo hay por preparar en una sucursal y los números de pedido que quien mira puede ver, sin registrar denegaciones por
/// los que no.
/// </summary>
public sealed class PanelesDeSucursalDePedidosTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private readonly RepositorioDePedidosFalso _repositorio = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();
    private readonly LimitesPermisivosDePedidos _limites = new();

    private PanelesDeSucursalDePedidos Caso(ActorDePrueba actor) =>
        new(new AutorizadorDePedidos(actor, _denegaciones, new ResolucionDeSucursalFalsa()), new ControlesDeGestionDePedidos(_limites, new EstadoDeCuentaFalso(), _repositorio), _repositorio);

    private static ActorDePrueba DeAyacucho() => ActorDePrueba.DeEncargadoDe(ResolucionDeSucursalFalsa.Ayacucho);

    private static DatosDeLineaNueva Impresa(string fuente, bool traslado = false) =>
        new(Guid.NewGuid(), Guid.NewGuid(), false, "Libro", null, 1, 50m, 50m, fuente, traslado, traslado ? Guid.NewGuid() : null, null);

    private PedidoDeDominio Sembrar(TipoDeEntregaDelPedido tipo, string numero, params DatosDeLineaNueva[] lineas)
    {
        var domicilio = tipo == TipoDeEntregaDelPedido.Domicilio;
        var datos = new DatosDePedidoNuevo(
            Guid.NewGuid(), numero, Guid.NewGuid(), tipo, null, domicilio ? "ayacucho" : null, 0m, lineas.Sum(l => l.Importe),
            domicilio ? BabelHub.Ecommerce.Domain.Pedidos.ContactoDeEntrega.Crear("Ana", "987654321", "Jr. Lima 123") : null, new("t-1", Ahora), new("p-1", Ahora), null, lineas, Ahora);
        var pedido = PedidoDeDominio.Crear(datos).Pedido!;
        Assert.True(_repositorio.Agregar(pedido).Result);
        return pedido;
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-04")]
    [InlineData(EstadoDeLineaImpresa.Confirmado, false, true)]
    [InlineData(EstadoDeLineaImpresa.Confirmado, true, false)]
    [InlineData(EstadoDeLineaImpresa.EnTransito, true, false)]
    [InlineData(EstadoDeLineaImpresa.Recibido, true, true)]
    [InlineData(EstadoDeLineaImpresa.EnPreparacion, false, true)]
    [InlineData(EstadoDeLineaImpresa.EnPreparacion, true, true)]
    [InlineData(EstadoDeLineaImpresa.ListoParaRecojo, false, false)]
    [InlineData(EstadoDeLineaImpresa.Despachado, false, false)]
    [InlineData(EstadoDeLineaImpresa.Entregado, false, false)]
    [InlineData(EstadoDeLineaImpresa.NoRecogido, false, false)]
    [InlineData(EstadoDeLineaImpresa.Anulado, false, false)]
    public void UnaLineaEstaPorPrepararSiEstaConfirmadaSinTrasladoPendienteRecibidaOEnPreparacion(EstadoDeLineaImpresa estado, bool requiereTraslado, bool porPreparar) =>
        Assert.Equal(porPreparar, estado.EstaPorPreparar(requiereTraslado));

    [Fact]
    [Trait("Criterio", "AC-PNL-04")]
    public async Task ElEncargadoYLaAdministracionCuentanLosRecojosPorPrepararDeLaSucursal()
    {
        Sembrar(TipoDeEntregaDelPedido.Recojo, "AAAA222222", Impresa("AYA"));
        Sembrar(TipoDeEntregaDelPedido.Recojo, "BBBB333333", Impresa("AYA", traslado: true));
        Sembrar(TipoDeEntregaDelPedido.Recojo, "CCCC444444", Impresa("CUS"), Impresa("AYA"));
        Sembrar(TipoDeEntregaDelPedido.Recojo, "DDDD555555", Impresa("CUS"));
        Sembrar(TipoDeEntregaDelPedido.Domicilio, "EEEE666666", Impresa("AYA"));

        var delEncargado = await Caso(DeAyacucho()).ContarPorPreparar("AYA");
        var deLaAdministracion = await Caso(ActorDePrueba.DeAdministradorCentral()).ContarPorPreparar("CUS");

        Assert.Equal(2, delEncargado.Valor);
        Assert.Equal(2, deLaAdministracion.Valor);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-28")]
    public async Task LosNumerosVisiblesDelEncargadoSonSoloLosRecojosConUnaLineaSuya_YLosDemasSeOmitenSinEvento()
    {
        var propio = Sembrar(TipoDeEntregaDelPedido.Recojo, "AAAA222222", Impresa("AYA"), Impresa("CUS"));
        var deOtra = Sembrar(TipoDeEntregaDelPedido.Recojo, "BBBB333333", Impresa("CUS"));
        var aDomicilio = Sembrar(TipoDeEntregaDelPedido.Domicilio, "CCCC444444", Impresa("AYA"));
        Guid[] pedidos = [propio.Id, deOtra.Id, aDomicilio.Id, Guid.NewGuid()];

        var delEncargado = await Caso(DeAyacucho()).NumerosVisibles("AYA", pedidos);
        var deLaAdministracion = await Caso(ActorDePrueba.DeAdministradorCentral()).NumerosVisibles("AYA", pedidos);
        var ninguno = await Caso(DeAyacucho()).NumerosVisibles("AYA", []);

        Assert.Equal([new KeyValuePair<Guid, string>(propio.Id, "AAAA222222")], delEncargado.Valor);
        Assert.Equal(new[] { "AAAA222222", "BBBB333333", "CCCC444444" }, deLaAdministracion.Valor.Values.Order());
        Assert.Empty(ninguno.Valor);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-04")]
    [InlineData("otra-sucursal", CategoriaDeError.Prohibido)]
    [InlineData("sin-sucursal", CategoriaDeError.Prohibido)]
    [InlineData("logistica", CategoriaDeError.Prohibido)]
    [InlineData("cliente", CategoriaDeError.Prohibido)]
    [InlineData("visitante", CategoriaDeError.NoAutenticado)]
    public async Task QuienNoEsElEncargadoDeEsaSucursalNiLaAdministracionNoLeeNada_ConUnEventoPorIntento(string quien, CategoriaDeError categoria)
    {
        Sembrar(TipoDeEntregaDelPedido.Recojo, "AAAA222222", Impresa("AYA"));
        var actor = quien switch
        {
            "otra-sucursal" => ActorDePrueba.DeEncargadoDe(ResolucionDeSucursalFalsa.Cusco),
            "sin-sucursal" => ActorDePrueba.DeEncargadoDe(Guid.Empty),
            "logistica" => ActorDePrueba.DePersonalDeLogistica(),
            "cliente" => ActorDePrueba.DeCliente(),
            _ => ActorDePrueba.Anonimo(),
        };

        var contar = await Caso(actor).ContarPorPreparar("AYA");
        var numeros = await Caso(actor).NumerosVisibles("AYA", [Guid.NewGuid()]);

        Assert.Equal((categoria, categoria), (contar.Error!.Categoria, numeros.Error!.Categoria));
        Assert.Equal(2, _denegaciones.Eventos.Count);
    }

    [Fact]
    public async Task SeAdmitenHasta20IdentificadoresYLaSucursalEsObligatoria()
    {
        var caso = Caso(ActorDePrueba.DeAdministradorCentral());

        var muchos = await caso.NumerosVisibles("AYA", [.. Enumerable.Range(0, 21).Select(_ => Guid.NewGuid())]);
        var sinSucursal = await caso.ContarPorPreparar(" ");

        Assert.All([muchos.Error!, sinSucursal.Error!], e => Assert.Equal(CategoriaDeError.Validacion, e.Categoria));
    }

    [Fact]
    public async Task ElLimiteDeConsultasSeAplica()
    {
        _limites.Consultas = new ResultadoDeLimiteDePedidos(DecisionDeLimiteDePedidos.Excedido, Ahora.AddMinutes(1));

        var resultado = await Caso(DeAyacucho()).ContarPorPreparar("AYA");

        Assert.Equal(CategoriaDeError.Limite, resultado.Error!.Categoria);
    }
}
