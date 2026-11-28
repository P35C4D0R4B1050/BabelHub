using BabelHub.Ecommerce.Domain.Web;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>ecommerce-indicadores</c> T05: el periodo en días de Lima, el ranking de títulos y el reparto de los reembolsos.</summary>
public sealed class ReglasDeLosIndicadoresTests
{
    /// <summary>El 28 de noviembre de 2026 a las 20:00 en Lima (ya es 29 en UTC).</summary>
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 1, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset EnLima(int diasAtras, int hora, int minuto = 0) => new DateTimeOffset(2026, 11, 28, hora, minuto, 0, TimeSpan.FromHours(-5)).AddDays(-diasAtras);

    [Theory]
    [Trait("Criterio", "AC-KPI-03")]
    [InlineData("7", 7)]
    [InlineData("30", 30)]
    [InlineData("90", 90)]
    [InlineData(null, 30)]
    [InlineData("", 30)]
    public void Periodo_AbarcaEseNumeroDeDiasDeLimaTerminandoHoy(string? pedido, int dias)
    {
        var periodo = PeriodoDeIndicadores.Crear(pedido, Ahora)!;

        Assert.Equal((dias, new DateOnly(2026, 11, 28), new DateOnly(2026, 11, 28).AddDays(1 - dias)), (periodo.Dias, periodo.Hasta, periodo.Desde));
        // Hoy cuenta entero, también cerca de la medianoche; el día anterior al primero, no.
        Assert.True(periodo.Incluye(EnLima(0, 23, 59)));
        Assert.True(periodo.Incluye(EnLima(dias - 1, 0)));
        Assert.False(periodo.Incluye(EnLima(dias, 23, 59)));
        Assert.False(periodo.Incluye(EnLima(-1, 0)));
        Assert.Equal((EnLima(dias - 1, 0), EnLima(-1, 0)), (periodo.DesdeElInstante, periodo.HastaElInstante));
    }

    [Theory]
    [InlineData("15")]
    [InlineData("07")]
    [InlineData(" 7")]
    [InlineData("-7")]
    [InlineData("siete")]
    public void Periodo_QueNoEsUnoDeLosTres_NoSeAdmite(string pedido) => Assert.Null(PeriodoDeIndicadores.Crear(pedido, Ahora));

    [Fact]
    [Trait("Criterio", "AC-KPI-08")]
    public void Ranking_JuntaLosFormatosDeUnaObraConElTituloMasReciente_Y_Toma20EnSuOrden()
    {
        var obra = Guid.NewGuid();
        var ventas = new List<VentaDeUnaObra>
        {
            new(obra, "Título antiguo", 3, 30m, Ahora.AddDays(-3)),
            new(obra, "Título nuevo", 4, 20m, Ahora.AddDays(-1)),
            // Empata en unidades con la obra: gana el mayor importe; entre iguales, el título.
            new(Guid.NewGuid(), "Zeta", 7, 80m, Ahora),
            new(Guid.NewGuid(), "alfa", 7, 50m, Ahora),
        };
        ventas.AddRange(Enumerable.Range(1, 22).Select(i => new VentaDeUnaObra(Guid.NewGuid(), $"Obra {i:00}", 1, 10m, Ahora)));

        var ranking = RankingDeTitulos.DeLasVentas(ventas);

        Assert.Equal(20, ranking.Count);
        Assert.Equal(
            [new PuestoDeTitulo(1, "Zeta", 7, 80m), new PuestoDeTitulo(2, "alfa", 7, 50m), new PuestoDeTitulo(3, "Título nuevo", 7, 50m), new PuestoDeTitulo(4, "Obra 01", 1, 10m)],
            ranking.Take(4));
        Assert.Equal("Obra 17", ranking[^1].Titulo);
        Assert.Empty(RankingDeTitulos.DeLasVentas([]));
    }

    private static readonly Guid DeAyacucho = Guid.NewGuid();
    private static readonly Guid DeCusco = Guid.NewGuid();
    private static readonly Guid Digital = Guid.NewGuid();
    private static readonly Guid Huerfana = Guid.NewGuid();

    private static readonly LineaDeUnReembolso[] Lineas =
    [
        new(DeAyacucho, "ayacucho", false), new(DeCusco, "cusco", false), new(Digital, null, true), new(Huerfana, null, false),
    ];

    private static readonly ReembolsoARepartir[] Reembolsos =
    [
        new(false, 78m, 8m, [new(DeAyacucho, 30m), new(DeCusco, 25m), new(Digital, 10m), new(Huerfana, 5m)]),
        // Una compensación devuelve un pago sin líneas: va entera a «sin pedido», aunque la compra tenga pedido.
        new(true, 40m, 0m, []),
    ];

    [Fact]
    [Trait("Criterio", "AC-KPI-24")]
    public void Reparto_DeLaRed_CadaImporteVaASuFila_LasFilasSumanElTotalYElTotalCuentaUnaVez()
    {
        var reparto = RepartoDeReembolsos.DeLaRed(Reembolsos, Lineas);

        Assert.Equal(
            [
                new FilaRepartida(TipoDeFilaRepartida.Sucursal, "ayacucho", 1, 30m),
                new FilaRepartida(TipoDeFilaRepartida.Sucursal, "cusco", 1, 25m),
                new FilaRepartida(TipoDeFilaRepartida.Digitales, null, 1, 10m),
                new FilaRepartida(TipoDeFilaRepartida.SinSucursal, null, 1, 5m),
                new FilaRepartida(TipoDeFilaRepartida.Envio, null, 1, 8m),
                new FilaRepartida(TipoDeFilaRepartida.SinPedido, null, 1, 40m),
            ],
            reparto.Filas);
        Assert.Equal((2, 118m, true), (reparto.Reembolsos, reparto.Importe, reparto.FilasPuedenRepetir));
        Assert.Equal(reparto.Importe, reparto.Filas.Sum(f => f.Importe));
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-11")]
    public void Reparto_DeUnaSucursal_SoloSusLineasSinEnvioYCadaReembolsoUnaVez()
    {
        var segundaLinea = Guid.NewGuid();
        ReembolsoARepartir[] reembolsos = [new(false, 53m, 8m, [new(DeAyacucho, 30m), new(segundaLinea, 5m), new(DeCusco, 10m)]), .. Reembolsos.Skip(1)];

        var reparto = RepartoDeReembolsos.DeUnaSucursal("ayacucho", reembolsos, [.. Lineas, new(segundaLinea, "ayacucho", false)]);

        Assert.Equal([new FilaRepartida(TipoDeFilaRepartida.Sucursal, "ayacucho", 1, 35m)], reparto.Filas);
        Assert.Equal((1, 35m, false), (reparto.Reembolsos, reparto.Importe, reparto.FilasPuedenRepetir));
        // Las líneas que Pedidos no le reconoce se descartan.
        Assert.Empty(RepartoDeReembolsos.DeUnaSucursal("lima", reembolsos, []).Filas);
    }

    [Fact]
    public void Reparto_UnImporteQueNoCuadraConSusLineasOEsNegativo_EsUnDatoInvalido()
    {
        Assert.Throws<InvalidOperationException>(() => RepartoDeReembolsos.DeLaRed([new(false, 50m, 0m, [new(DeCusco, 25m)])], Lineas));
        Assert.Throws<InvalidOperationException>(() => RepartoDeReembolsos.DeLaRed([new(false, 5m, -5m, [new(DeCusco, 10m)])], Lineas));
        Assert.Throws<InvalidOperationException>(() => RepartoDeReembolsos.DeLaRed([new(true, -1m, 0m, [])], Lineas));
    }

    [Fact]
    public void Reparto_UnaLineaQueNadieReconoce_QuedaSinSucursalEnLaRed()
    {
        var reparto = RepartoDeReembolsos.DeLaRed([new(false, 9m, 0m, [new(Guid.NewGuid(), 9m)])], Lineas);

        Assert.Equal([new FilaRepartida(TipoDeFilaRepartida.SinSucursal, null, 1, 9m)], reparto.Filas);
    }
}
