using BabelHub.Inventario.Domain.Traslados;

namespace BabelHub.Inventario.UnitTests.Traslados;

/// <summary><c>ecommerce-indicadores</c> T01: cuántos traslados hay en cada estado y, por sucursal, cuántos la tienen como origen y como destino (KPI-10).</summary>
public sealed class ResumenDeTrasladosTests
{
    private static readonly Guid Lima = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Cusco = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Ayacucho = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly ConteoDeTraslados[] Conteos =
    [
        new(EstadoDeTraslado.Solicitado, Lima, Ayacucho, 2),
        new(EstadoDeTraslado.Solicitado, Lima, Cusco, 1),
        new(EstadoDeTraslado.Recibido, Ayacucho, Lima, 4),
        new(EstadoDeTraslado.Cancelado, Cusco, Ayacucho, 3),
    ];

    [Fact]
    [Trait("Criterio", "AC-KPI-10")]
    public void Agrupar_CadaTrasladoCuentaEnSuOrigenYEnSuDestino()
    {
        var filas = ResumenDeTraslados.Agrupar(Conteos);

        Assert.Equal(
            [
                new FilaDelResumenDeTraslados(Lima, EstadoDeTraslado.Solicitado, 3, 0),
                new FilaDelResumenDeTraslados(Lima, EstadoDeTraslado.Recibido, 0, 4),
                new FilaDelResumenDeTraslados(Cusco, EstadoDeTraslado.Solicitado, 0, 1),
                new FilaDelResumenDeTraslados(Cusco, EstadoDeTraslado.Cancelado, 3, 0),
                new FilaDelResumenDeTraslados(Ayacucho, EstadoDeTraslado.Solicitado, 0, 2),
                new FilaDelResumenDeTraslados(Ayacucho, EstadoDeTraslado.Recibido, 4, 0),
                new FilaDelResumenDeTraslados(Ayacucho, EstadoDeTraslado.Cancelado, 0, 3),
            ],
            filas);
        // Cada traslado tiene un solo origen: la suma de «como origen» es el total por estado.
        Assert.Equal(3, filas.Where(f => f.Estado == EstadoDeTraslado.Solicitado).Sum(f => f.ComoOrigen));
        Assert.Equal(10, filas.Sum(f => f.ComoOrigen));
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-10")]
    public void Agrupar_DeUnaSucursal_SoloSusFilas()
    {
        var filas = ResumenDeTraslados.Agrupar(Conteos, soloDeLaFuente: Cusco);

        Assert.Equal(
            [
                new FilaDelResumenDeTraslados(Cusco, EstadoDeTraslado.Solicitado, 0, 1),
                new FilaDelResumenDeTraslados(Cusco, EstadoDeTraslado.Cancelado, 3, 0),
            ],
            filas);
    }

    [Fact]
    public void Agrupar_JuntaLosConteosDelMismoEstadoYSucursal_EnLosDosSentidos()
    {
        var filas = ResumenDeTraslados.Agrupar(
            [new(EstadoDeTraslado.Aprobado, Lima, Cusco, 1), new(EstadoDeTraslado.Aprobado, Cusco, Lima, 2), new(EstadoDeTraslado.Aprobado, Lima, Cusco, 5)],
            soloDeLaFuente: Lima);

        Assert.Equal([new FilaDelResumenDeTraslados(Lima, EstadoDeTraslado.Aprobado, 6, 2)], filas);
    }

    [Fact]
    public void Agrupar_SinTraslados_NoHayFilas_YUnConteoNegativoEsUnError()
    {
        Assert.Empty(ResumenDeTraslados.Agrupar([]));
        Assert.Empty(ResumenDeTraslados.Agrupar([new(EstadoDeTraslado.Aprobado, Lima, Cusco, 0)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => ResumenDeTraslados.Agrupar([new(EstadoDeTraslado.Aprobado, Lima, Cusco, -1)]));
    }
}
