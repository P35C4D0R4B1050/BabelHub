using System.Globalization;
using System.Text;
using BabelHub.Ecommerce.Domain.Web;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>ecommerce-indicadores</c> T06: el archivo CSV de un grupo de cifras (KPI-14, KPI-15).</summary>
public sealed class ArchivoDeCifrasTests
{
    private static readonly EncabezadoDeArchivo Encabezado = new(new DateOnly(2026, 10, 30), new DateOnly(2026, 11, 28), "Toda la red", new DateTimeOffset(2026, 11, 29, 1, 5, 0, TimeSpan.Zero));

    private static string Texto(byte[] archivo) => new UTF8Encoding(false).GetString(archivo, 3, archivo.Length - 3);

    private static string Celda(string valor)
    {
        var archivo = Texto(ArchivoDeCifras.Escribir(Encabezado, ["Título"], [[CeldaDeArchivo.Texto(valor)]]));
        var cuerpo = archivo[(archivo.IndexOf("\"Título\"\r\n", StringComparison.Ordinal) + "\"Título\"\r\n".Length)..];
        return cuerpo[..^2];
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-14")]
    public void Escribir_LlevaMarcaUtf8_PeriodoAlcanceYHoraDeLima_ColumnasYCifrasSinComillas()
    {
        var antes = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-PE");
        try
        {
            var archivo = ArchivoDeCifras.Escribir(
                Encabezado, ["Sucursal", "Unidades", "Importe"],
                [[CeldaDeArchivo.Texto("Ñahuinpuquio"), CeldaDeArchivo.Entero(1234), CeldaDeArchivo.Importe(1234.5m)], [CeldaDeArchivo.Texto("Total"), CeldaDeArchivo.Entero(-2), CeldaDeArchivo.Importe(0m)]]);

            Assert.Equal([0xEF, 0xBB, 0xBF], archivo.Take(3).Select(b => (int)b));
            Assert.Equal(
                "\"Periodo\",\"30/10/2026 al 28/11/2026\"\r\n\"Alcance\",\"Toda la red\"\r\n\"Calculado\",\"28/11/2026 20:05 (hora de Lima)\"\r\n\r\n"
                + "\"Sucursal\",\"Unidades\",\"Importe\"\r\n\"Ñahuinpuquio\",1234,1234.50\r\n\"Total\",-2,0.00\r\n",
                Texto(archivo));
        }
        finally
        {
            CultureInfo.CurrentCulture = antes;
        }
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-15")]
    [InlineData("=1+1", "\"'=1+1\"")]
    [InlineData("+51 944", "\"'+51 944\"")]
    [InlineData("-2", "\"'-2\"")]
    [InlineData("@cmd", "\"'@cmd\"")]
    [InlineData("\tdato", "\"'\tdato\"")]
    [InlineData("\rdato", "\"'\rdato\"")]
    [InlineData("\ndato", "\"'\ndato\"")]
    [InlineData("   =1", "\"'   =1\"")]
    [InlineData("  \t=1", "\"'  \t=1\"")]
    [InlineData(" ​=1", "\"' ​=1\"")]
    [InlineData("﻿ㅤ\u000B=1", "\"'﻿ㅤ\u000B=1\"")]
    [InlineData("＝1", "\"'＝1\"")]
    [InlineData("＋1", "\"'＋1\"")]
    [InlineData("－1", "\"'－1\"")]
    [InlineData("＠x", "\"'＠x\"")]
    [InlineData("a;=1+1", "\"a;'=1+1\"")]
    [InlineData("a; ​+2;b;@c", "\"a;' ​+2;b;'@c\"")]
    [InlineData("=a;=b", "\"'=a;'=b\"")]
    public void Escribir_NeutralizaTodoTramoQueUnaHojaLeeriaComoFormula(string valor, string esperado) => Assert.Equal(esperado, Celda(valor));

    [Theory]
    [Trait("Criterio", "AC-KPI-15")]
    [InlineData("Uno, dos", "\"Uno, dos\"")]
    [InlineData("Dice \"hola\"", "\"Dice \"\"hola\"\"\"")]
    [InlineData("\"=1\"", "\"\"\"=1\"\"\"")]
    [InlineData("línea\r\notra", "\"línea\r\notra\"")]
    [InlineData("a=1; b", "\"a=1; b\"")]
    [InlineData("", "\"\"")]
    [InlineData("   ", "\"   \"")]
    public void Escribir_ElTextoVaEntreComillas_SinTocarLoQueNoEsPeligroso(string valor, string esperado) => Assert.Equal(esperado, Celda(valor));

    [Fact]
    [Trait("Criterio", "AC-KPI-15")]
    public void Escribir_TambienNeutralizaElEncabezadoYLasColumnas()
    {
        var archivo = Texto(ArchivoDeCifras.Escribir(Encabezado with { Alcance = "=SUMA(A1)" }, ["@col"], []));

        Assert.Contains("\"Alcance\",\"'=SUMA(A1)\"\r\n", archivo, StringComparison.Ordinal);
        Assert.EndsWith("\"'@col\"\r\n", archivo, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-15")]
    public void NombreSeguro_SoloLlevaElGrupoElCodigoYLasFechas()
    {
        var desde = new DateOnly(2026, 10, 30);
        var hasta = new DateOnly(2026, 11, 28);

        Assert.Equal("indicadores-ventas-red-20261030-20261128.csv", ArchivoDeCifras.NombreSeguro("ventas", null, desde, hasta));
        Assert.Equal("indicadores-stock-ayacucho-20261030-20261128.csv", ArchivoDeCifras.NombreSeguro("stock", "ayacucho", desde, hasta));
        foreach (var (grupo, codigo) in new[] { ("../x", (string?)null), ("ventas", "a\"b"), ("ventas", "../c"), ("Ventas", null), ("ventas", "a b"), ("ventas", "") })
        {
            Assert.Throws<ArgumentException>(() => ArchivoDeCifras.NombreSeguro(grupo, codigo, desde, hasta));
        }
    }
}
