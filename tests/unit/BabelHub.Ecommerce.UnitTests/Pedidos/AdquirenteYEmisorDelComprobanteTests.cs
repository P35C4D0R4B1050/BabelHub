using System.Text.Json;
using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

public sealed class AdquirenteYEmisorDelComprobanteTests
{
    private const string RucValido = "20131312955";

    private static IReadOnlyList<CampoDelAdquirente> Boleta(string? nombre = "Lectora de Ejemplo", TipoDeDocumentoDeIdentidad? tipo = TipoDeDocumentoDeIdentidad.Dni, string? numero = "12345678") =>
        DatosDelAdquirente.DeBoleta(nombre, tipo, numero).CamposInvalidos;

    private static IReadOnlyList<CampoDelAdquirente> Factura(string? ruc = RucValido, string? razonSocial = "Empresa de Ejemplo S.A.C.", string? direccion = "Av. Ejemplo 789, Ayacucho") =>
        DatosDelAdquirente.DeFactura(ruc, razonSocial, direccion).CamposInvalidos;

    [Fact]
    [Trait("Criterio", "AC-CPB-02")]
    public void Boleta_ConDatosValidos_GuardaElAdquirenteSinEspaciosEnLosExtremos()
    {
        var resultado = DatosDelAdquirente.DeBoleta("  Lectora de Ejemplo ", TipoDeDocumentoDeIdentidad.CarneDeExtranjeria, " AB1234567 ");

        var adquirente = Assert.IsType<AdquirenteDeBoleta>(resultado.Datos);
        Assert.Empty(resultado.CamposInvalidos);
        Assert.Equal(TipoDeComprobante.Boleta, adquirente.Tipo);
        Assert.Equal("Lectora de Ejemplo", adquirente.Nombre);
        Assert.Equal(TipoDeDocumentoDeIdentidad.CarneDeExtranjeria, adquirente.TipoDeDocumento);
        Assert.Equal("AB1234567", adquirente.NumeroDeDocumento);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-02")]
    public void Factura_ConDatosValidos_GuardaRucRazonSocialYDireccionSinPedirDocumento()
    {
        var adquirente = Assert.IsType<AdquirenteDeFactura>(DatosDelAdquirente.DeFactura(RucValido, " Empresa de Ejemplo S.A.C. ", "Av. Ejemplo 789, Ayacucho").Datos);

        Assert.Equal(TipoDeComprobante.Factura, adquirente.Tipo);
        Assert.Equal(RucValido, adquirente.Ruc);
        Assert.Equal("Empresa de Ejemplo S.A.C.", adquirente.RazonSocial);
        Assert.Equal("Av. Ejemplo 789, Ayacucho", adquirente.DireccionFiscal);
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-02")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Nombre\ncon salto")]
    [InlineData("Nombre\tcon tabulación")]
    public void Boleta_ConNombreVacioOConCaracteresDeControl_SeRechaza(string? nombre) => Assert.Equal([CampoDelAdquirente.Nombre], Boleta(nombre: nombre));

    [Fact]
    [Trait("Criterio", "AC-CPB-02")]
    public void Boleta_ElNombreAdmiteDe1A200Caracteres()
    {
        Assert.Empty(Boleta(nombre: "A"));
        Assert.Empty(Boleta(nombre: new string('A', 200)));
        Assert.Equal([CampoDelAdquirente.Nombre], Boleta(nombre: new string('A', 201)));
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-02")]
    [InlineData("1234567")]
    [InlineData("123456789")]
    [InlineData("1234567A")]
    [InlineData("１２３４５６７８")]
    [InlineData("1234 678")]
    [InlineData("")]
    [InlineData(null)]
    public void Boleta_ElDniSonOchoDigitos(string? numero) => Assert.Equal([CampoDelAdquirente.NumeroDeDocumento], Boleta(numero: numero));

    [Theory]
    [Trait("Criterio", "AC-CPB-02")]
    [InlineData("12345678", false)]
    [InlineData("123456789", true)]
    [InlineData("AbC123456789", true)]
    [InlineData("AbC1234567890", false)]
    [InlineData("AB-1234567", false)]
    [InlineData("ÑB1234567", false)]
    [InlineData("", false)]
    public void Boleta_ElCarneDeExtranjeriaSonDe9A12LetrasODigitos(string numero, bool valido) =>
        Assert.Equal(valido ? [] : [CampoDelAdquirente.NumeroDeDocumento], Boleta(tipo: TipoDeDocumentoDeIdentidad.CarneDeExtranjeria, numero: numero));

    [Fact]
    [Trait("Criterio", "AC-CPB-02")]
    public void Boleta_SinTipoDeDocumentoOConUnoDesconocido_SeRechazaYSeInformanTodosLosCampos()
    {
        Assert.Equal([CampoDelAdquirente.TipoDeDocumento], Boleta(tipo: null));
        Assert.Equal([CampoDelAdquirente.TipoDeDocumento], Boleta(tipo: (TipoDeDocumentoDeIdentidad)7));
        Assert.Equal([CampoDelAdquirente.Nombre, CampoDelAdquirente.TipoDeDocumento, CampoDelAdquirente.NumeroDeDocumento], Boleta(nombre: null, tipo: null, numero: null));
        Assert.Null(DatosDelAdquirente.DeBoleta(null, null, null).Datos);
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-02")]
    [InlineData("20131312955", true)]
    [InlineData("10456789011", false)]
    [InlineData("20131312954", false)]
    [InlineData("2013131295", false)]
    [InlineData("201313129550", false)]
    [InlineData("2013131295A", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Factura_ElRucSonOnceDigitosConPrefijoYVerificadorValidos(string? ruc, bool valido) => Assert.Equal(valido ? [] : [CampoDelAdquirente.Ruc], Factura(ruc: ruc));

    [Theory]
    [Trait("Criterio", "AC-CPB-02")]
    [InlineData("10", true)]
    [InlineData("15", true)]
    [InlineData("16", true)]
    [InlineData("17", true)]
    [InlineData("20", true)]
    [InlineData("11", false)]
    [InlineData("30", false)]
    [InlineData("00", false)]
    public void Factura_SoloLosPrefijosAdmitidosConSuDigitoVerificador(string prefijo, bool valido)
    {
        // Se completa cada prefijo con su dígito verificador correcto: lo único que decide es el prefijo.
        var diez = prefijo + "13131295";
        int[] pesos = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];
        var resto = 11 - (diez.Select((c, i) => (c - '0') * pesos[i]).Sum() % 11);
        var verificador = resto switch { 10 => 0, 11 => 1, _ => resto };

        Assert.Equal(valido ? [] : [CampoDelAdquirente.Ruc], Factura(ruc: diez + verificador));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-02")]
    public void Factura_LaRazonSocialAdmiteDe1A200YLaDireccionDe10A200()
    {
        Assert.Empty(Factura(razonSocial: "A", direccion: new string('d', 10)));
        Assert.Empty(Factura(razonSocial: new string('r', 200), direccion: new string('d', 200)));
        Assert.Equal([CampoDelAdquirente.RazonSocial], Factura(razonSocial: "   "));
        Assert.Equal([CampoDelAdquirente.RazonSocial], Factura(razonSocial: new string('r', 201)));
        Assert.Equal([CampoDelAdquirente.RazonSocial], Factura(razonSocial: "Empresa\r\nSAC"));
        Assert.Equal([CampoDelAdquirente.DireccionFiscal], Factura(direccion: "Av. corta"));
        Assert.Equal([CampoDelAdquirente.DireccionFiscal], Factura(direccion: "   Av. 1   "));
        Assert.Equal([CampoDelAdquirente.DireccionFiscal], Factura(direccion: new string('d', 201)));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-02")]
    public void ElAdquirenteYSuRechazo_NuncaRepitenLosValoresAlImprimirseNiAlSerializarse()
    {
        var boleta = DatosDelAdquirente.DeBoleta("Centinela Nombre", TipoDeDocumentoDeIdentidad.Dni, "87654321");
        var factura = DatosDelAdquirente.DeFactura(RucValido, "Centinela SAC", "Av. Centinela 123, Ayacucho");
        var rechazo = DatosDelAdquirente.DeBoleta("Centinela Nombre", TipoDeDocumentoDeIdentidad.Dni, "8765");

        var textos = string.Join(
            '\n',
            boleta.ToString(), boleta.Datos!.ToString(), JsonSerializer.Serialize(boleta.Datos), JsonSerializer.Serialize<object>(boleta.Datos), JsonSerializer.Serialize(boleta),
            factura.ToString(), factura.Datos!.ToString(), JsonSerializer.Serialize(factura.Datos), JsonSerializer.Serialize<object>(factura.Datos), JsonSerializer.Serialize(factura),
            rechazo.ToString(), JsonSerializer.Serialize(rechazo));

        Assert.DoesNotContain("Centinela", textos, StringComparison.Ordinal);
        Assert.DoesNotContain("8765", textos, StringComparison.Ordinal);
        Assert.DoesNotContain(RucValido, textos, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-25")]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("   ", " \t ")]
    public void Emisor_SinDatosOSoloEspacios_MuestraQueNoEstanConfiguradosSinInventar(string? razonSocial, string? ruc)
    {
        var emisor = EmisorDelComprobante.Crear(razonSocial, ruc);

        Assert.Empty(emisor.CamposInvalidos);
        Assert.Null(emisor.Emisor!.RazonSocial);
        Assert.Null(emisor.Emisor.Ruc);
        Assert.Equal("Razón social no configurada — demostración", emisor.Emisor.RazonSocialParaMostrar);
        Assert.Equal("RUC no configurado — demostración", emisor.Emisor.RucParaMostrar);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-25")]
    public void Emisor_ConDatosValidos_LosMuestraYCadaUnoFaltaPorSuCuenta()
    {
        var completo = EmisorDelComprobante.Crear(" Librería de Ejemplo S.A.C. ", $" {RucValido} ").Emisor!;
        var sinRuc = EmisorDelComprobante.Crear("Librería de Ejemplo S.A.C.", null).Emisor!;

        Assert.Equal("Librería de Ejemplo S.A.C.", completo.RazonSocialParaMostrar);
        Assert.Equal(RucValido, completo.RucParaMostrar);
        Assert.Equal("Librería de Ejemplo S.A.C.", sinRuc.RazonSocialParaMostrar);
        Assert.Equal("RUC no configurado — demostración", sinRuc.RucParaMostrar);
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-25")]
    [InlineData(null, "2013131295", new[] { CampoDelEmisor.Ruc })]
    [InlineData(null, "20131312954", new[] { CampoDelEmisor.Ruc })]
    [InlineData("Empresa\nSAC", null, new[] { CampoDelEmisor.RazonSocial })]
    [InlineData("Empresa\nSAC", "99999999999", new[] { CampoDelEmisor.RazonSocial, CampoDelEmisor.Ruc })]
    public void Emisor_ConUnValorInvalido_SeRechazaNombrandoElCampo(string? razonSocial, string? ruc, CampoDelEmisor[] esperados)
    {
        var resultado = EmisorDelComprobante.Crear(razonSocial, ruc);

        Assert.Null(resultado.Emisor);
        Assert.Equal(esperados, resultado.CamposInvalidos);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-25")]
    public void Emisor_ConRazonSocialDe201Caracteres_SeRechazaSinRepetirElValor()
    {
        var larga = new string('z', 201);

        var resultado = EmisorDelComprobante.Crear(larga, null);

        Assert.Equal([CampoDelEmisor.RazonSocial], resultado.CamposInvalidos);
        Assert.DoesNotContain("zzz", resultado.ToString() + JsonSerializer.Serialize(resultado), StringComparison.Ordinal);
        Assert.NotNull(EmisorDelComprobante.Crear(new string('z', 200), null).Emisor);
    }
}
