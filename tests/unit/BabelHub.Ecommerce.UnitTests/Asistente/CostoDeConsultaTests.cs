using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.UnitTests.Asistente;

public sealed class CostoDeConsultaTests
{
    private static readonly PreciosDelModelo Precios = new(Entrada: 0.10m, EscrituraDeCache: 0.125m, LecturaDeCache: 0.01m, Salida: 0.50m);

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public void CotaSuperior_UsaLosBytesAlPrecioMasAltoYLaSalidaMaxima()
    {
        // 60 000 bytes × 0,125 + 1024 × 0,50 = 7 500 + 512 microdólares.
        Assert.Equal(8_012, CostoDeConsulta.CotaSuperior(new string('a', 60_000), 1024, Precios).Microdolares);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public void CotaSuperior_CuentaLosBytesUtf8()
    {
        // «ñ» son 2 bytes: 1000 × 2 × 0,125 = 250, más 0 de salida.
        Assert.Equal(250, CostoDeConsulta.CotaSuperior(new string('ñ', 1000), 0, Precios).Microdolares);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public void Real_SumaCadaTipoDeTokenASuPrecioYRedondeaHaciaArriba()
    {
        var consumo = new ConsumoDelModelo(Entrada: 1_000, EscrituraDeCache: 12_000, LecturaDeCache: 0, Salida: 300);

        // 100 + 1 500 + 0 + 150 = 1 750 microdólares.
        Assert.Equal(1_750, CostoDeConsulta.Real(consumo, Precios).Microdolares);
        Assert.Equal(1, CostoDeConsulta.Real(new ConsumoDelModelo(1, 0, 0, 0), Precios).Microdolares);
    }

    [Fact]
    public void Real_ConCacheCaliente_CuestaMenos()
    {
        var fria = CostoDeConsulta.Real(new ConsumoDelModelo(500, 15_000, 0, 300), Precios);
        var caliente = CostoDeConsulta.Real(new ConsumoDelModelo(500, 0, 15_000, 300), Precios);

        Assert.True(caliente.Microdolares < fria.Microdolares);
    }

    [Fact]
    public void Precios_Negativos_Rechaza()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PreciosDelModelo(-0.1m, 0.1m, 0.1m, 0.1m));
    }

    [Fact]
    public void Consumo_Negativo_Rechaza()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConsumoDelModelo(-1, 0, 0, 0));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public void Tope_DeDosDolares_SonDosMillonesDeMicrodolares()
    {
        Assert.Equal(2_000_000, CostoDeConsulta.DeDolares(2m).Microdolares);
    }
}
