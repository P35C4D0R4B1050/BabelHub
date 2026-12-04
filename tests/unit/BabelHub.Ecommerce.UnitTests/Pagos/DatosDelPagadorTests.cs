using System.Text.Json;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using static BabelHub.Ecommerce.UnitTests.Pagos.EntornoDePagosExtensiones;
using static BabelHub.Ecommerce.UnitTests.Pagos.InstantaneasDeCompraDePrueba;
using AppMedio = BabelHub.Ecommerce.Application.Pagos.MedioDePago;

namespace BabelHub.Ecommerce.UnitTests.Pagos;

/// <summary>El documento y el celular del pagador y su validación en el servidor (T57; PAG-02, PAG-09, PAG-30, PAG-64): lo que manda el navegador se valida antes de llamar a la pasarela.</summary>
public sealed class DatosDelPagadorTests
{
    private static OpcionesDelCobro ExigeLosDatos => new(TimeSpan.FromMilliseconds(300), EnviarElCorreoDelTitular: true, ExigirLosDatosDelPagador: true);

    private static async Task<(EntornoDePagos E, IniciarCobro Cobrar, string Clave)> Preparar()
    {
        var e = await ConIntencionLista();
        var clave = (await e.EmitirClave.Ejecutar(new EmitirClaveDeIntentoEntrada(Pedido))).Valor.Token;
        return (e, e.CrearIniciarCobro(ExigeLosDatos), clave);
    }

    private static CobrarEntrada Entrada(string clave, AppMedio medio, DocumentoDelPagador? documento = null, CelularDeYape? celular = null, string? metodo = "visa") =>
        new(Pedido, clave, medio, TokenDelMedioDePago.Crear("tkn_test_abc123XYZ"), documento, celular, metodo);

    [Theory]
    [Trait("Criterio", "AC-PAG-56")]
    [InlineData("12345678", true)]
    [InlineData("00000001", true)]
    [InlineData("1234567", false)]
    [InlineData("123456789", false)]
    [InlineData("1234567a", false)]
    [InlineData("1234 5678", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void El_dni_tiene_exactamente_ocho_digitos(string? valor, bool valido)
    {
        Assert.Equal(valido, DocumentoDelPagador.TryCrear(valor, out var documento));
        Assert.Equal(valido, documento is not null);
        if (valido)
        {
            Assert.Equal(valor, documento!.Revelar());
        }
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-56")]
    [InlineData("987654321", true)]
    [InlineData("111111111", true)]
    [InlineData("98765432", false)]
    [InlineData("9876543210", false)]
    [InlineData("98765432a", false)]
    [InlineData("+51987654321", false)]
    [InlineData(null, false)]
    public void El_celular_de_yape_tiene_exactamente_nueve_digitos(string? valor, bool valido) =>
        Assert.Equal(valido, CelularDeYape.TryCrear(valor, out _));

    [Fact]
    [Trait("Criterio", "AC-PAG-02")]
    public void El_texto_y_la_serializacion_del_documento_y_del_celular_estan_redactados()
    {
        var documento = DocumentoDelPagador.Crear("12345678");
        var celular = CelularDeYape.Crear("987654321");
        var entrada = new CobrarEntrada(Pedido, "clave", AppMedio.Yape, TokenDelMedioDePago.Crear("tkn_test_abc123XYZ"), documento, celular);

        var todo = documento + celular.ToString() + entrada + JsonSerializer.Serialize(documento) + JsonSerializer.Serialize(celular) + JsonSerializer.Serialize(entrada);

        Assert.DoesNotContain("12345678", todo, StringComparison.Ordinal);
        Assert.DoesNotContain("987654321", todo, StringComparison.Ordinal);
        Assert.DoesNotContain("tkn_test", todo, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-56")]
    public async Task Una_tarjeta_sin_documento_se_rechaza_sin_llamar_a_la_pasarela()
    {
        var (e, cobrar, clave) = await Preparar();

        var resultado = await cobrar.Ejecutar(Entrada(clave, AppMedio.Tarjeta));

        Assert.False(resultado.EsExito);
        Assert.Equal(CategoriaDeError.Validacion, resultado.Error!.Categoria);
        Assert.Contains(resultado.Error.Errores, c => c.Campo == "documento");
        Assert.Empty(e.Pasarela.Solicitudes);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-56")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("V")]
    [InlineData("VISA")]
    [InlineData("visa; drop")]
    public async Task Una_tarjeta_sin_un_identificador_de_marca_valido_se_rechaza_sin_llamar_a_la_pasarela(string? metodo)
    {
        var (e, cobrar, clave) = await Preparar();

        var resultado = await cobrar.Ejecutar(Entrada(clave, AppMedio.Tarjeta, DocumentoDelPagador.Crear("12345678"), metodo: metodo));

        Assert.False(resultado.EsExito);
        Assert.Contains(resultado.Error!.Errores, c => c.Campo == "metodoDePago");
        Assert.Empty(e.Pasarela.Solicitudes);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-56")]
    public async Task Un_pago_con_yape_sin_celular_se_rechaza_sin_llamar_a_la_pasarela()
    {
        var (e, cobrar, clave) = await Preparar();

        var resultado = await cobrar.Ejecutar(Entrada(clave, AppMedio.Yape, DocumentoDelPagador.Crear("12345678")));

        Assert.False(resultado.EsExito);
        Assert.Equal(CategoriaDeError.Validacion, resultado.Error!.Categoria);
        Assert.Contains(resultado.Error.Errores, c => c.Campo == "celular");
        Assert.Empty(e.Pasarela.Solicitudes);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-56")]
    public async Task Con_los_datos_validos_la_solicitud_a_la_pasarela_los_lleva_y_su_texto_no_los_repite()
    {
        var (e, cobrar, clave) = await Preparar();

        var resultado = await cobrar.Ejecutar(Entrada(clave, AppMedio.Yape, DocumentoDelPagador.Crear("12345678"), CelularDeYape.Crear("987654321")));

        Assert.True(resultado.EsExito);
        var solicitud = Assert.Single(e.Pasarela.Solicitudes);
        Assert.Equal("yape", solicitud.IdDelMetodoDePago);
        Assert.Equal("12345678", solicitud.Documento!.Revelar());
        Assert.Equal("987654321", solicitud.Celular!.Revelar());
        Assert.Equal("ana@correo.com", solicitud.CorreoDelTitular);
        Assert.DoesNotContain("12345678", solicitud.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("987654321", solicitud.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-49")]
    public async Task El_importe_de_la_solicitud_es_el_del_intento_y_no_el_que_pudiera_mandar_el_navegador()
    {
        var (e, cobrar, clave) = await Preparar();

        await cobrar.Ejecutar(Entrada(clave, AppMedio.Tarjeta, DocumentoDelPagador.Crear("12345678")));

        var solicitud = Assert.Single(e.Pasarela.Solicitudes);
        Assert.Equal(140m, solicitud.Importe.Valor);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-56")]
    public async Task Sin_la_exigencia_de_la_pasarela_el_cobro_sigue_como_antes()
    {
        var e = await ConIntencionLista();
        var clave = (await e.EmitirClave.Ejecutar(new EmitirClaveDeIntentoEntrada(Pedido))).Valor.Token;

        var resultado = await e.Cobrar.Ejecutar(Entrada(clave, AppMedio.Tarjeta));

        Assert.True(resultado.EsExito);
        Assert.Null(Assert.Single(e.Pasarela.Solicitudes).Documento);
    }
}
