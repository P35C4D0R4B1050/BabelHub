using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

public sealed class ImportesDelDocumentoTests
{
    [Fact]
    [Trait("Criterio", "AC-CPB-08")]
    public void Importes_ElIgvEsCeroYElSubtotalEsElTotal_ConSuImporteEnLetras()
    {
        // Un impreso de 50,00, un digital de 20,00 y el envío de 11,80.
        var importes = ImportesDelDocumento.DeFilas([50.00m, 20.00m, 11.80m]);

        Assert.Equal(0m, importes.Igv);
        Assert.Equal(81.80m, importes.Subtotal);
        Assert.Equal(81.80m, importes.Total);
        Assert.Equal("OCHENTA Y UNO CON 80/100 SOLES", importes.TotalEnLetras);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-08")]
    public void Importes_SinFilasOConUnImporteNegativoODeMasDeDosDecimales_NoSeCalculan()
    {
        Assert.Throws<ArgumentException>(() => ImportesDelDocumento.DeFilas([]));
        Assert.Throws<ArgumentException>(() => ImportesDelDocumento.DeFilas([10m, -0.01m]));
        Assert.Throws<ArgumentException>(() => ImportesDelDocumento.DeFilas([10.001m]));
        Assert.Equal(0m, ImportesDelDocumento.DeFilas([0m]).Total);
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-08")]
    [InlineData("0", "CERO CON 00/100 SOLES")]
    [InlineData("0.05", "CERO CON 05/100 SOLES")]
    [InlineData("1", "UNO CON 00/100 SOLES")]
    [InlineData("15.5", "QUINCE CON 50/100 SOLES")]
    [InlineData("16", "DIECISÉIS CON 00/100 SOLES")]
    [InlineData("21", "VEINTIUNO CON 00/100 SOLES")]
    [InlineData("22.99", "VEINTIDÓS CON 99/100 SOLES")]
    [InlineData("23", "VEINTITRÉS CON 00/100 SOLES")]
    [InlineData("26", "VEINTISÉIS CON 00/100 SOLES")]
    [InlineData("30", "TREINTA CON 00/100 SOLES")]
    [InlineData("100", "CIEN CON 00/100 SOLES")]
    [InlineData("101", "CIENTO UNO CON 00/100 SOLES")]
    [InlineData("515", "QUINIENTOS QUINCE CON 00/100 SOLES")]
    [InlineData("700.10", "SETECIENTOS CON 10/100 SOLES")]
    [InlineData("918.50", "NOVECIENTOS DIECIOCHO CON 50/100 SOLES")]
    [InlineData("1000", "MIL CON 00/100 SOLES")]
    [InlineData("1001", "MIL UNO CON 00/100 SOLES")]
    [InlineData("2100", "DOS MIL CIEN CON 00/100 SOLES")]
    [InlineData("21000", "VEINTIÚN MIL CON 00/100 SOLES")]
    [InlineData("31000", "TREINTA Y UN MIL CON 00/100 SOLES")]
    [InlineData("101000", "CIENTO UN MIL CON 00/100 SOLES")]
    [InlineData("999999.99", "NOVECIENTOS NOVENTA Y NUEVE MIL NOVECIENTOS NOVENTA Y NUEVE CON 99/100 SOLES")]
    [InlineData("1000000", "UN MILLÓN CON 00/100 SOLES")]
    [InlineData("2000001", "DOS MILLONES UNO CON 00/100 SOLES")]
    [InlineData("21000000", "VEINTIÚN MILLONES CON 00/100 SOLES")]
    [InlineData("1000000000", "MIL MILLONES CON 00/100 SOLES")]
    [InlineData("999999999999.99", "NOVECIENTOS NOVENTA Y NUEVE MIL NOVECIENTOS NOVENTA Y NUEVE MILLONES NOVECIENTOS NOVENTA Y NUEVE MIL NOVECIENTOS NOVENTA Y NUEVE CON 99/100 SOLES")]
    public void ImporteEnLetras_EscribeLosSolesEnLetrasYLosCentimosSobreCien(string importe, string esperado) =>
        Assert.Equal(esperado, ImporteEnLetras.EnSoles(decimal.Parse(importe, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    [Trait("Criterio", "AC-CPB-08")]
    public void ImporteEnLetras_FueraDeRango_SeRechaza()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ImporteEnLetras.EnSoles(-0.01m));
        Assert.Throws<ArgumentOutOfRangeException>(() => ImporteEnLetras.EnSoles(1_000_000_000_000m));
        Assert.Throws<ArgumentException>(() => ImporteEnLetras.EnSoles(1.005m));
    }
}
