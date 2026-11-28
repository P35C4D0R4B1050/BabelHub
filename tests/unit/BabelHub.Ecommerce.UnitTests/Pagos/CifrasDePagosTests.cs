using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Pedidos;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Pagos;

/// <summary><c>ecommerce-indicadores</c> T07: las cifras de Pagos solo para la administración central o un encargado con sucursal, comprobado en su Aplicación (KPI-02).</summary>
public sealed class CifrasDePagosTests
{
    private static readonly DateTimeOffset Hasta = new(2026, 11, 29, 5, 0, 0, TimeSpan.Zero);

    private sealed class Lecturas : ILecturasDeCifrasDePagos
    {
        public List<(string Que, DateTimeOffset Desde, DateTimeOffset Hasta)> Llamadas { get; } = [];

        public Task<IReadOnlyList<CobroAprobado>> CobrosAprobados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default)
        {
            Llamadas.Add(("cobros", desde, hasta));
            return Task.FromResult<IReadOnlyList<CobroAprobado>>([new CobroAprobado(Guid.Empty, desde)]);
        }

        public Task<IReadOnlyList<ReembolsoCompletado>> ReembolsosCompletados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default)
        {
            Llamadas.Add(("reembolsos", desde, hasta));
            return Task.FromResult<IReadOnlyList<ReembolsoCompletado>>([new ReembolsoCompletado(Guid.Empty, true, 10m, 0m, [])]);
        }
    }

    private readonly Lecturas _lecturas = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();

    private CifrasDePagosDeLaAplicacion Caso(ActorDePrueba actor) => new(new AutorizadorDePagos(actor, _denegaciones), _lecturas, new UnidadDeTrabajoEspia());

    [Theory]
    [InlineData("administracion")]
    [InlineData("encargado")]
    public async Task LaAdministracionYElEncargadoLeenLosCobrosYLosReembolsosDelPeriodo(string quien)
    {
        var caso = Caso(quien == "administracion" ? ActorDePrueba.DeAdministradorCentral() : ActorDePrueba.DeEncargadoDe(Guid.NewGuid()));
        var desde = Hasta.AddDays(-30);

        var cobros = await caso.Aprobados(desde, Hasta);
        var reembolsos = await caso.Completados(desde, Hasta);

        Assert.Single(cobros.Valor);
        Assert.Single(reembolsos.Valor);
        Assert.Equal([("cobros", desde, Hasta), ("reembolsos", desde, Hasta)], _lecturas.Llamadas);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-02")]
    [InlineData("encargado-sin-sucursal", CategoriaDeError.Prohibido)]
    [InlineData("logistica", CategoriaDeError.Prohibido)]
    [InlineData("cliente", CategoriaDeError.Prohibido)]
    [InlineData("sistema", CategoriaDeError.Prohibido)]
    [InlineData("visitante", CategoriaDeError.NoAutenticado)]
    [InlineData("sin-contexto", CategoriaDeError.NoAutenticado)]
    public async Task NadieMasLeeNada_ConUnEventoPorIntento(string quien, CategoriaDeError categoria)
    {
        var actor = quien switch
        {
            "encargado-sin-sucursal" => ActorDePrueba.DeEncargadoDe(Guid.Empty),
            "logistica" => ActorDePrueba.DePersonalDeLogistica(),
            "cliente" => ActorDePrueba.DeCliente(),
            "sistema" => ActorDePrueba.DelSistema(),
            "visitante" => ActorDePrueba.Anonimo(),
            _ => ActorDePrueba.SinContexto(),
        };

        var cobros = await Caso(actor).Aprobados(Hasta.AddDays(-7), Hasta);
        Assert.Single(_denegaciones.Eventos);
        var reembolsos = await Caso(actor).Completados(Hasta.AddDays(-7), Hasta);

        Assert.Equal((categoria, categoria), (cobros.Error!.Categoria, reembolsos.Error!.Categoria));
        Assert.Equal(2, _denegaciones.Eventos.Count);
        Assert.Empty(_lecturas.Llamadas);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(92)]
    public async Task UnPeriodoVacioOMayorQue91DiasNoSeLee(int dias)
    {
        var resultado = await Caso(ActorDePrueba.DeAdministradorCentral()).Aprobados(Hasta.AddDays(-dias), Hasta);

        Assert.Equal(CategoriaDeError.Validacion, resultado.Error!.Categoria);
        Assert.Empty(_lecturas.Llamadas);
    }
}
