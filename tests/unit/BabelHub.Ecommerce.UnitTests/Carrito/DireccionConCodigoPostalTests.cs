using BabelHub.Ecommerce.Domain.Carrito;

namespace BabelHub.Ecommerce.UnitTests.Carrito;

/// <summary>
/// T71 (v0.1.6): la dirección de entrega con provincia, distrito y código postal (CAR-52, CAR-53, CAR-54, CAR-56). Los tres se dan juntos o ninguno (dirección heredada); el código postal son cinco dígitos ASCII y nada más;
/// ni la provincia, ni el distrito ni el código salen en <c>ToString</c> o en una serialización.
/// </summary>
public sealed class DireccionConCodigoPostalTests
{
    [Fact]
    [Trait("Criterio", "AC-CAR-44")]
    public void Crear_ConLosTresCampos_GuardaLosValores()
    {
        var direccion = DireccionDeEntrega.Crear("Jr. Lima 123", "ayacucho", "Huamanga", "Ayacucho", "05001");

        Assert.Equal("Jr. Lima 123", direccion.Texto);
        Assert.Equal("ayacucho", direccion.Region);
        Assert.Equal("Huamanga", direccion.Provincia);
        Assert.Equal("Ayacucho", direccion.Distrito);
        Assert.Equal("05001", direccion.CodigoPostal);
        Assert.False(direccion.EsHeredada);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-47")]
    public void Crear_SinLosTresCampos_EsDireccionHeredada()
    {
        var direccion = DireccionDeEntrega.Crear("Jr. Lima 123", "ayacucho");

        Assert.True(direccion.EsHeredada);
        Assert.Null(direccion.Provincia);
        Assert.Null(direccion.Distrito);
        Assert.Null(direccion.CodigoPostal);
    }

    [Theory]
    [Trait("Criterio", "AC-CAR-44")]
    [InlineData("Huamanga", "Ayacucho", null)]
    [InlineData("Huamanga", null, "05001")]
    [InlineData(null, "Ayacucho", "05001")]
    [InlineData("Huamanga", null, null)]
    [InlineData(null, null, "05001")]
    [InlineData("", "Ayacucho", "05001")]
    public void TryCrear_ConSoloAlgunoDeLosTresCampos_Rechaza(string? provincia, string? distrito, string? codigo)
    {
        Assert.False(DireccionDeEntrega.TryCrear("Jr. Lima 123", "ayacucho", provincia, distrito, codigo, out _));
    }

    [Theory]
    [Trait("Criterio", "AC-CAR-45")]
    [InlineData("0500")]
    [InlineData("050011")]
    [InlineData("0500A")]
    [InlineData("05 01")]
    [InlineData(" 05001")]
    [InlineData("05001 ")]
    [InlineData("05001\n")]
    [InlineData("\n05001")]
    [InlineData("٠٥٠٠١")]
    [InlineData("０５００１")]
    [InlineData("")]
    public void TryCrear_ConCodigoPostalQueNoSonCincoDigitosAscii_Rechaza(string codigo)
    {
        Assert.False(DireccionDeEntrega.TryCrear("Jr. Lima 123", "ayacucho", "Huamanga", "Ayacucho", codigo, out _));
    }

    [Theory]
    [Trait("Criterio", "AC-CAR-45")]
    [InlineData("00000")]
    [InlineData("05003")]
    [InlineData("15001")]
    public void TryCrear_ConCodigoPostalDeCincoDigitos_Acepta(string codigo)
    {
        Assert.True(DireccionDeEntrega.TryCrear("Jr. Lima 123", "ayacucho", "Huamanga", "Ayacucho", codigo, out var direccion));
        Assert.Equal(codigo, direccion!.CodigoPostal);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-52")]
    public void TryCrear_ConCaracteresDeControlEnProvinciaODistrito_Rechaza()
    {
        Assert.False(DireccionDeEntrega.TryCrear("Jr. Lima 123", "ayacucho", "Huaman\nga", "Ayacucho", "05001", out _));
        Assert.False(DireccionDeEntrega.TryCrear("Jr. Lima 123", "ayacucho", "Huamanga", "Ayacu\tcho", "05001", out _));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-52")]
    public void ToStringYSerializacion_NoRevelanProvinciaDistritoNiCodigoPostal()
    {
        var direccion = DireccionDeEntrega.Crear("Jr. Lima 123", "ayacucho", "Huamanga", "Ayacucho", "05001");

        var json = System.Text.Json.JsonSerializer.Serialize(direccion);

        Assert.Equal("[redactado]", direccion.ToString());
        Assert.DoesNotContain("Huamanga", json, StringComparison.Ordinal);
        Assert.DoesNotContain("05001", json, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-44")]
    public void Equals_DistingueLaDireccionPorSusTresCamposNuevos()
    {
        var a = DireccionDeEntrega.Crear("Jr. Lima 123", "ayacucho", "Huamanga", "Ayacucho", "05001");
        var igual = DireccionDeEntrega.Crear("Jr. Lima 123", "ayacucho", "Huamanga", "Ayacucho", "05001");
        var otroCodigo = DireccionDeEntrega.Crear("Jr. Lima 123", "ayacucho", "Huamanga", "Ayacucho", "05002");
        var heredada = DireccionDeEntrega.Crear("Jr. Lima 123", "ayacucho");

        Assert.Equal(a, igual);
        Assert.NotEqual(a, otroCodigo);
        Assert.NotEqual(a, heredada);
    }
}
