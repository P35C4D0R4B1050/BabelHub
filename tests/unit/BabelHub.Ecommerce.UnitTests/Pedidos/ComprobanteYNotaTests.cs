using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

/// <summary><c>ecommerce-comprobantes</c> T03: el comprobante, sus notas y filas, las series, el estado, el tope, la anonimización y quién del recojo puede ver.</summary>
public sealed class ComprobanteYNotaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 10, 0, 0, TimeSpan.FromHours(-5));
    private static readonly EmisorEnElDocumento Emisor = new("Librería de prueba", "20123456786", "contacto@ejemplo.test");

    private static DatosDelAdquirente Boleta() => DatosDelAdquirente.DeBoleta("Ana Pérez", TipoDeDocumentoDeIdentidad.Dni, "12345678").Datos!;

    private static DatosDelAdquirente Factura() => DatosDelAdquirente.DeFactura("20123456786", "Empresa SAC", "Av. Los Libros 123, Lima").Datos!;

    private static DatosDeLineaNueva Impresa(string fuente, decimal precio = 25m, int cantidad = 2, string titulo = "Estructuras de datos") =>
        new(Guid.NewGuid(), Guid.NewGuid(), false, titulo, "9780000000001", cantidad, precio, precio * cantidad, fuente, false, null, null);

    private static DatosDeLineaNueva Digital() =>
        new(Guid.NewGuid(), Guid.NewGuid(), true, "Cien años de soledad", "9780000000002", 1, 20m, 20m, null, false, null, null);

    private static Pedido Pedido(TipoDeEntregaDelPedido tipo, IReadOnlyList<DatosDeLineaNueva> lineas, string? sucursal = null, params EnvioDeSucursal[] envios)
    {
        var texto = new AceptacionDeTexto("2026-11-01", Ahora);
        var envio = envios.Sum(e => e.Importe);
        var creado = Domain.Pedidos.Pedido.Crear(new DatosDePedidoNuevo(
            Guid.NewGuid(), "ABCD234567", Guid.NewGuid(), tipo, sucursal, tipo == TipoDeEntregaDelPedido.Domicilio ? "ayacucho" : null, envio, lineas.Sum(l => l.Importe) + envio,
            tipo == TipoDeEntregaDelPedido.Domicilio ? ContactoDeEntrega.Crear("Quien recibe", "987654321", "Jr. Lima 123") : null,
            texto, texto, lineas.Any(l => l.EsDigital) ? texto : null, lineas, Ahora, envios.Length > 0 ? envios : null));
        Assert.True(creado.Creado, creado.Rechazo?.ToString());
        return creado.Pedido!;
    }

    private static CodigoDeVerificacion Codigo(byte relleno = 1) => CodigoDeVerificacion.DeBytes(Enumerable.Repeat(relleno, 16).ToArray());

    private static Comprobante Emitido(Pedido pedido, DatosDelAdquirente? adquirente = null, int correlativo = 1)
    {
        var datos = adquirente ?? Boleta();
        return Comprobante.Emitir(Guid.NewGuid(), pedido, datos, Emisor, new NumeroDelDocumento(SerieDeDocumento.DeComprobante(datos.Tipo), correlativo), Codigo(), Ahora);
    }

    /// <summary>Un comprobante de 100,00: dos líneas (50 y 38,20) y el envío de 11,80.</summary>
    private static (Comprobante Comprobante, Pedido Pedido) DeCien(DatosDelAdquirente? adquirente = null)
    {
        var pedido = Pedido(TipoDeEntregaDelPedido.Domicilio, [Impresa("ayacucho"), Impresa("ayacucho", 38.20m, 1, "Álgebra")], envios: new EnvioDeSucursal("ayacucho", 11.80m));
        return (Emitido(pedido, adquirente), pedido);
    }

    private static ResultadoDeEmitirNota Nota(Comprobante comprobante, decimal yaAnulado, decimal envio, int correlativo, params (Guid Linea, decimal Importe)[] lineas) =>
        comprobante.EmitirNota(
            Guid.NewGuid(),
            yaAnulado,
            new ReembolsoAAnular(Guid.NewGuid(), comprobante.PedidoId, [.. lineas.Select(l => new LineaAAnular(l.Linea, l.Importe))], envio, lineas.Sum(l => l.Importe) + envio),
            Emisor,
            new NumeroDelDocumento(SerieDeDocumento.DeNota(comprobante.Tipo), correlativo),
            Codigo(2),
            Ahora.AddDays(1));

    [Fact]
    [Trait("Criterio", "AC-CPB-07")]
    public void ElComprobanteCopiaLasLineasElEnvioElAdquirenteYElCodigoDeCliente()
    {
        var (comprobante, pedido) = DeCien();

        Assert.Equal(("B001-1", TipoDeComprobante.Boleta, pedido.Id, Ahora), (comprobante.Numero.ToString(), comprobante.Tipo, comprobante.PedidoId, comprobante.EmitidoEn));
        Assert.Equal((100.00m, 100.00m, 0m), (comprobante.Importes.Total, comprobante.Importes.Subtotal, comprobante.Importes.Igv));
        Assert.Equal(
            [(1, "9780000000001", "Estructuras de datos", 2, 25m, 50m), (2, "9780000000001", "Álgebra", 1, 38.20m, 38.20m), (3, null, "Envío — sucursal ayacucho", 1, 11.80m, 11.80m)],
            comprobante.Filas.Select(f => (f.Numero, f.Isbn, f.Descripcion, f.Cantidad, f.PrecioUnitario, f.Importe)));
        Assert.All(comprobante.Filas, f => Assert.Equal(0m, f.Descuento));
        Assert.Equal(pedido.CuentaId.ToString("N")[..12], comprobante.CodigoDeCliente);
        Assert.Equal("Jr. Lima 123", comprobante.DireccionDeEntrega);
        Assert.Same(Emisor, comprobante.Emisor);
        Assert.Equal("12345678", Assert.IsType<AdquirenteDeBoleta>(comprobante.Adquirente).NumeroDeDocumento);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-07")]
    public void LaDireccionDeEntregaSoloVaEnUnaBoletaADomicilio_YElDocumentoNuncaSeImprime()
    {
        var domicilio = Pedido(TipoDeEntregaDelPedido.Domicilio, [Impresa("ayacucho")], envios: new EnvioDeSucursal("ayacucho", 10m));
        var recojo = Pedido(TipoDeEntregaDelPedido.Recojo, [Impresa("ayacucho"), Digital()], "ayacucho");

        var factura = Emitido(domicilio, Factura());
        var boletaDeRecojo = Emitido(recojo);

        Assert.Equal((null, "F001-1"), (factura.DireccionDeEntrega, factura.Numero.ToString()));
        Assert.Null(boletaDeRecojo.DireccionDeEntrega);
        Assert.Equal(70m, boletaDeRecojo.Importes.Total);
        Assert.DoesNotContain("20123456786", factura.ToString(), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => Comprobante.Emitir(Guid.NewGuid(), recojo, Boleta(), Emisor, new NumeroDelDocumento(SerieDeDocumento.Facturas, 1), Codigo(), Ahora));
        Assert.Throws<ArgumentException>(() => Comprobante.Emitir(Guid.NewGuid(), recojo, Boleta(), Emisor, new NumeroDelDocumento(SerieDeDocumento.NotasDeBoleta, 1), Codigo(), Ahora));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-07")]
    public void LasSeriesSonCuatroYElNumeroSeLeeComoSeMuestra()
    {
        Assert.Equal(["B001", "F001", "BC01", "FC01"], SerieDeDocumento.Todas.Select(s => s.Codigo));
        Assert.Equal(SerieDeDocumento.NotasDeFactura, SerieDeDocumento.DeNota(TipoDeComprobante.Factura));
        Assert.Equal(new NumeroDelDocumento(SerieDeDocumento.Boletas, 15), NumeroDelDocumento.Leer(" b001-15 "));
        foreach (var mal in new[] { null, "", "B001", "B001-0", "B001--1", "B001-1x", "X001-1", "B001- 1", "B001-12345678901" })
        {
            Assert.Null(NumeroDelDocumento.Leer(mal));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => new NumeroDelDocumento(SerieDeDocumento.Boletas, 0));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-07")]
    public void ElCodigoDeVerificacionTiene128BitsEnHexadecimalYNoSeImprime()
    {
        var codigo = CodigoDeVerificacion.DeBytes([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 255]);

        Assert.Equal("000102030405060708090a0b0c0d0eff", codigo.Valor);
        Assert.Equal(codigo, CodigoDeVerificacion.Crear(codigo.Valor));
        Assert.DoesNotContain("0102", codigo.ToString(), StringComparison.Ordinal);
        foreach (var mal in new[] { null, "", codigo.Valor[..31], codigo.Valor + "0", codigo.Valor.ToUpperInvariant(), new string('g', 32) })
        {
            Assert.Null(CodigoDeVerificacion.Crear(mal));
        }

        Assert.Throws<ArgumentException>(() => CodigoDeVerificacion.DeBytes(new byte[15]));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-19")]
    public void DosReembolsosDanDosNotasConSusFilas_YElComprobanteQuedaAnuladoSoloAlSumarSuTotal()
    {
        var (comprobante, pedido) = DeCien();
        var primera = Nota(comprobante, 0m, 11.80m, 1, (pedido.Lineas[0].Id, 25m), (pedido.Lineas[1].Id, 3.20m));
        var segunda = Nota(comprobante, 40m, 0m, 2, (pedido.Lineas[0].Id, 25m), (pedido.Lineas[1].Id, 35m));

        var nota = primera.Nota!;
        Assert.Equal(("BC01-1", "B001-1", comprobante.Id, 40m), (nota.Numero.ToString(), nota.ComprobanteCitado.ToString(), nota.ComprobanteId, nota.Importes.Total));
        // Una cantidad exacta conserva el precio; lo que no lo es va como una unidad con el importe; el envío, en una fila.
        Assert.Equal(
            [(1, "Estructuras de datos", 1, 25m, 25m), (2, "Álgebra", 1, 3.20m, 3.20m), (3, "Envío", 1, 11.80m, 11.80m)],
            nota.Filas.Select(f => (f.Numero, f.Descripcion, f.Cantidad, f.PrecioUnitario, f.Importe)));
        Assert.Equal((comprobante.CodigoDeCliente, comprobante.DireccionDeEntrega), (nota.CodigoDeCliente, nota.DireccionDeEntrega));
        Assert.Same(comprobante.Adquirente, nota.Adquirente);
        Assert.Equal(EstadoDelComprobante.Vigente, comprobante.EstadoCon(40m));
        Assert.Equal(60m, segunda.Nota!.Importes.Total);
        Assert.Equal(EstadoDelComprobante.Anulado, comprobante.EstadoCon(100m));
        Assert.Equal(EstadoDelComprobante.Vigente, comprobante.EstadoCon(0m));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-19")]
    public void UnaNotaNoSumaMasQueSuComprobanteNiCitaLineasAjenas()
    {
        var (comprobante, pedido) = DeCien();
        var linea = pedido.Lineas[0].Id;

        Assert.Equal(RechazoDeNota.SuperaElComprobante, Nota(comprobante, 60m, 0m, 1, (linea, 40.01m)).Rechazo);
        Assert.Equal(RechazoDeNota.LineaAjena, Nota(comprobante, 0m, 0m, 1, (Guid.NewGuid(), 1m)).Rechazo);
        Assert.Equal(RechazoDeNota.SinFilas, Nota(comprobante, 0m, 0m, 1).Rechazo);
        Assert.Equal(RechazoDeNota.ImporteIncoherente, Nota(comprobante, 0m, 0m, 1, (linea, -1m)).Rechazo);
        Assert.Equal(
            RechazoDeNota.ImporteIncoherente,
            comprobante.EmitirNota(Guid.NewGuid(), 0m, new ReembolsoAAnular(Guid.NewGuid(), comprobante.PedidoId, [new(linea, 10m)], 0m, 11m), Emisor, new NumeroDelDocumento(SerieDeDocumento.NotasDeBoleta, 1), Codigo(), Ahora).Rechazo);
        Assert.Equal(
            RechazoDeNota.DeOtroPedido,
            comprobante.EmitirNota(Guid.NewGuid(), 0m, new ReembolsoAAnular(Guid.NewGuid(), Guid.NewGuid(), [new(linea, 10m)], 0m, 10m), Emisor, new NumeroDelDocumento(SerieDeDocumento.NotasDeBoleta, 1), Codigo(), Ahora).Rechazo);
        Assert.Throws<ArgumentException>(() =>
            comprobante.EmitirNota(Guid.NewGuid(), 0m, new ReembolsoAAnular(Guid.NewGuid(), comprobante.PedidoId, [new(linea, 10m)], 0m, 10m), Emisor, new NumeroDelDocumento(SerieDeDocumento.NotasDeFactura, 1), Codigo(), Ahora));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-18")]
    public void AlAnonimizarSeVanElAdquirenteYElCodigoDeCliente_ConservandoNumeroImportesYCodigo()
    {
        var (comprobante, pedido) = DeCien();
        var nota = Nota(comprobante, 0m, 0m, 1, (pedido.Lineas[0].Id, 25m)).Nota!;

        Assert.True(comprobante.Anonimizar(Ahora.AddDays(2)));
        Assert.False(comprobante.Anonimizar(Ahora.AddDays(3)));
        Assert.True(nota.Anonimizar(Ahora.AddDays(2)));
        var nacida = Nota(comprobante, 25m, 0m, 2, (pedido.Lineas[0].Id, 25m)).Nota!;

        foreach (var documento in new DocumentoEmitido[] { comprobante, nota, nacida })
        {
            Assert.Equal((null, null, null), (documento.Adquirente, documento.CodigoDeCliente, documento.DireccionDeEntrega));
            Assert.NotNull(documento.AnonimizadoEn);
            Assert.Null(documento.AnonimizadoAPedidoEn);
        }

        Assert.Equal(("B001-1", 100m, Codigo()), (comprobante.Numero.ToString(), comprobante.Importes.Total, comprobante.Codigo));
        Assert.Equal(Ahora.AddDays(2), comprobante.AnonimizadoEn);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-31")]
    public void LaAnonimizacionAPedidoSeMarcaAunqueYaEstuvieraAnonimizado_YElCierreSoloSobreEsa()
    {
        var (comprobante, _) = DeCien();

        Assert.Throws<InvalidOperationException>(() => comprobante.CerrarEnElRegistro(Ahora));
        comprobante.Anonimizar(Ahora);
        Assert.True(comprobante.AnonimizarAPedido(Ahora.AddDays(1)));
        Assert.False(comprobante.AnonimizarAPedido(Ahora.AddDays(2)));
        comprobante.CerrarEnElRegistro(Ahora.AddDays(3));
        comprobante.CerrarEnElRegistro(Ahora.AddDays(4));

        Assert.Equal((Ahora, Ahora.AddDays(1), Ahora.AddDays(3)), (comprobante.AnonimizadoEn!.Value, comprobante.AnonimizadoAPedidoEn!.Value, comprobante.CerradoEnElRegistroEn!.Value));
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-18")]
    [InlineData("2028-11-27", false)]
    [InlineData("2028-11-28", true)]
    public void ElPlazoSonDosAniosCalendarioDesdeLaEmisionEnLima(string hoy, bool vencido)
    {
        var (comprobante, _) = DeCien();

        Assert.Equal(vencido, comprobante.EstaVencido(DateOnly.Parse(hoy, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-02")]
    public void LaDireccionFiscalMideAlMenosDiezCaracteres_NoDiezUnidades()
    {
        var cincoEmojis = string.Concat(Enumerable.Repeat(char.ConvertFromUtf32(0x1F4DA), 5));

        Assert.Equal([CampoDelAdquirente.DireccionFiscal], DatosDelAdquirente.DeFactura("20123456786", "Empresa SAC", cincoEmojis).CamposInvalidos);
        Assert.NotNull(DatosDelAdquirente.DeFactura("20123456786", "Empresa SAC", cincoEmojis + cincoEmojis).Datos);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-12")]
    public void SoloUnPedidoQueSeRecogeEnteroEnUnaSucursalEsVisibleParaSuEncargado()
    {
        Assert.Equal("ayacucho", Pedido(TipoDeEntregaDelPedido.Recojo, [Impresa("ayacucho"), Impresa("cusco")], "ayacucho").SucursalQueRecogeTodo());
        Assert.Null(Pedido(TipoDeEntregaDelPedido.Recojo, [Impresa("ayacucho"), Digital()], "ayacucho").SucursalQueRecogeTodo());
        Assert.Null(Pedido(TipoDeEntregaDelPedido.Domicilio, [Impresa("ayacucho")], envios: new EnvioDeSucursal("ayacucho", 10m)).SucursalQueRecogeTodo());
        Assert.Null(Pedido(TipoDeEntregaDelPedido.Digital, [Digital()]).SucursalQueRecogeTodo());
    }
}
