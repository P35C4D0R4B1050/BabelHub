using System.Security.Cryptography;
using System.Text;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Pagos;
using BabelHub.Ecommerce.Infrastructure.Plataforma;

namespace BabelHub.IntegrationTests.Pagos;

/// <summary>T61: la firma de los avisos de Mercado Pago (PAG-19, PAG-60; S8 a validar con el simulador del panel): manifiesto, secreto anterior, marca y rechazo de lo mal formado.</summary>
public sealed class VerificadorDeFirmaDeMercadoPagoTests
{
    private static readonly byte[] Secreto = Encoding.UTF8.GetBytes("secreto-de-prueba-de-mercado-pago-0123456789");
    private static readonly byte[] Anterior = Encoding.UTF8.GetBytes("secreto-anterior-de-prueba-0123456789-abcdef");
    private const string Ts = "1764672000123";

    private static VerificadorDeFirmaDeMercadoPago Verificador(params byte[][] secretos) =>
        new(new OpcionesDeFirmaDeIntegraciones([new KeyValuePair<string, IReadOnlyList<byte[]>>("mercadopago", secretos)]), new SiguienteFalso());

    private static string Firmar(byte[] secreto, string manifiesto) => Convert.ToHexStringLower(HMACSHA256.HashData(secreto, Encoding.UTF8.GetBytes(manifiesto)));

    private static string Marca => VerificadorDeFirmaDeMercadoPago.MarcaEnSegundos(Ts)!;

    private static byte[] Cuerpo(string dataId) => Encoding.UTF8.GetBytes("{\"data\":{\"id\":\"" + dataId + "\"}}");

    private static bool Verificar(VerificadorDeFirmaDeMercadoPago v, string firma, string? marca = null, string proveedor = "mercadopago", string? cuerpoConId = null) =>
        v.Verificar(proveedor, marca ?? Marca, Cuerpo(cuerpoConId ?? (firma.Split('|').Length == 4 ? firma.Split('|')[2] : "x")), firma);

    [Fact]
    [Trait("Criterio", "AC-PAG-53")]
    public void Una_firma_del_manifiesto_con_el_id_en_minusculas_el_request_id_y_el_ts_es_valida()
    {
        var v1 = Firmar(Secreto, $"id:ord01abc;request-id:req-1;ts:{Ts};");

        Assert.True(Verificar(Verificador(Secreto), VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, "req-1", "ORD01ABC", v1)));
    }

    // El aviso REAL de la sandbox (2026-12-04) trae `ts` en SEGUNDOS (10 dígitos), no en milisegundos: el manifiesto es el documentado y la marca se toma tal cual.
    [Theory]
    [Trait("Criterio", "AC-PAG-53")]
    [InlineData("1796405159", "1796405159")]
    [InlineData("1796405159123", "1796405159")]
    public void El_ts_de_un_aviso_vale_en_segundos_o_en_milisegundos_y_la_marca_es_siempre_en_segundos(string ts, string marcaEsperada)
    {
        var v1 = Firmar(Secreto, $"id:ord1;request-id:r;ts:{ts};");
        var firma = VerificadorDeFirmaDeMercadoPago.Empaquetar(ts, "r", "ORD1", v1);

        Assert.Equal(marcaEsperada, VerificadorDeFirmaDeMercadoPago.MarcaEnSegundos(ts));
        Assert.True(VerificadorDeFirmaDeMercadoPago.TryTraducirCabeceras($"ts={ts},v1={v1}", "r", "ORD1", out var marca, out var empaquetada));
        Assert.Equal(marcaEsperada, marca);
        Assert.Equal(firma, empaquetada);
        Assert.True(Verificador(Secreto).Verificar("mercadopago", marca, Cuerpo("ORD1"), empaquetada));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-53")]
    public void La_parte_ausente_del_manifiesto_se_omite()
    {
        var sinRequest = Firmar(Secreto, $"id:ord1;ts:{Ts};");
        var sinId = Firmar(Secreto, $"request-id:req-2;ts:{Ts};");

        Assert.True(Verificar(Verificador(Secreto), VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, null, "ORD1", sinRequest)));
        // Sin data.id firmado el aviso no vale, aunque la firma sea correcta: el cuerpo no está firmado.
        Assert.False(Verificar(Verificador(Secreto), VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, "req-2", null, sinId), cuerpoConId: "ORD1"));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-53")]
    public void Durante_una_rotacion_vale_el_secreto_anterior()
    {
        var v1 = Firmar(Anterior, $"id:ord1;request-id:r;ts:{Ts};");

        Assert.True(Verificar(Verificador(Secreto, Anterior), VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, "r", "ORD1", v1)));
        Assert.False(Verificar(Verificador(Secreto), VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, "r", "ORD1", v1)));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-53")]
    [InlineData("alterada")]
    [InlineData("otro-id")]
    [InlineData("otro-request")]
    [InlineData("otro-ts")]
    public void Una_firma_alterada_o_de_otro_aviso_se_rechaza(string caso)
    {
        var v1 = Firmar(Secreto, $"id:ord1;request-id:r;ts:{Ts};");
        var empaquetada = caso switch
        {
            "alterada" => VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, "r", "ORD1", (v1[0] == '0' ? "1" : "0") + v1[1..]),
            "otro-id" => VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, "r", "ORD2", v1),
            "otro-request" => VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, "x", "ORD1", v1),
            _ => VerificadorDeFirmaDeMercadoPago.Empaquetar("1764672000124", "r", "ORD1", v1),
        };

        Assert.False(Verificar(Verificador(Secreto), empaquetada));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-53")]
    [InlineData("ORD2")]
    [InlineData("")]
    public void Un_cuerpo_alterado_con_una_firma_valida_se_rechaza(string dataIdDelCuerpo)
    {
        var v1 = Firmar(Secreto, $"id:ord1;request-id:r;ts:{Ts};");
        var firma = VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, "r", "ORD1", v1);

        Assert.True(Verificar(Verificador(Secreto), firma));
        Assert.False(Verificar(Verificador(Secreto), firma, cuerpoConId: dataIdDelCuerpo));
        Assert.False(Verificador(Secreto).Verificar("mercadopago", Marca, Encoding.UTF8.GetBytes("no es json"), firma));
        Assert.False(Verificador(Secreto).Verificar("mercadopago", Marca, Encoding.UTF8.GetBytes("{\"data\":{\"id\":5}}"), firma));
        var numerica = VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, "r", "5", Firmar(Secreto, $"id:5;request-id:r;ts:{Ts};"));
        Assert.True(Verificador(Secreto).Verificar("mercadopago", Marca, Encoding.UTF8.GetBytes("{\"data\":{\"id\":5}}"), numerica));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-53")]
    public void Si_el_ts_firmado_no_es_la_marca_que_comprobo_la_entrada_la_firma_no_vale()
    {
        var v1 = Firmar(Secreto, $"id:ord1;request-id:r;ts:{Ts};");

        Assert.False(Verificar(Verificador(Secreto), VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, "r", "ORD1", v1), marca: "1"));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-53")]
    [InlineData("")]
    [InlineData("sin-separadores")]
    [InlineData("1764672000123|r|ORD1|no-es-hexadecimal")]
    [InlineData("1764672000123|r|ORD1")]
    [InlineData("|r|ORD1|00")]
    public void Una_firma_mal_formada_se_rechaza_sin_lanzar(string firma) =>
        Assert.False(Verificar(Verificador(Secreto), firma));

    [Fact]
    [Trait("Criterio", "AC-PAG-53")]
    public void Sin_secreto_configurado_nada_se_acepta_y_otro_proveedor_pasa_al_verificador_generico()
    {
        var sinSecreto = new VerificadorDeFirmaDeMercadoPago(new OpcionesDeFirmaDeIntegraciones([]), new SiguienteFalso());
        var v1 = Firmar(Secreto, $"id:ord1;request-id:r;ts:{Ts};");

        Assert.False(Verificar(sinSecreto, VerificadorDeFirmaDeMercadoPago.Empaquetar(Ts, "r", "ORD1", v1)));
        Assert.True(Verificar(sinSecreto, "lo-que-sea", proveedor: "n8n"));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-53")]
    public void Las_cabeceras_de_Mercado_Pago_se_traducen_a_la_marca_y_a_una_firma_que_el_verificador_acepta()
    {
        var v1 = Firmar(Secreto, $"id:ord01abc;request-id:req-9;ts:{Ts};");

        var traducida = VerificadorDeFirmaDeMercadoPago.TryTraducirCabeceras($"ts={Ts}, v1={v1}", "req-9", "ORD01ABC", out var marca, out var firma);

        Assert.True(traducida);
        Assert.Equal(Marca, marca);
        Assert.True(Verificar(Verificador(Secreto), firma, marca));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-53")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v1=abcd")]
    [InlineData("ts=1764672000123")]
    [InlineData("ts=no-es-numero,v1=abcd")]
    [InlineData("basura")]
    public void Una_cabecera_de_firma_incompleta_no_se_traduce(string? xSignature) =>
        Assert.False(VerificadorDeFirmaDeMercadoPago.TryTraducirCabeceras(xSignature, "r", "ORD1", out _, out _));

    [Fact]
    [Trait("Criterio", "AC-PAG-53")]
    public void Un_request_id_o_un_data_id_demasiado_largos_no_se_traducen()
    {
        var largo = new string('x', 129);

        Assert.False(VerificadorDeFirmaDeMercadoPago.TryTraducirCabeceras($"ts={Ts},v1=ab", largo, "ORD1", out _, out _));
        Assert.False(VerificadorDeFirmaDeMercadoPago.TryTraducirCabeceras($"ts={Ts},v1=ab", "r", largo, out _, out _));
    }

    private sealed class SiguienteFalso : IVerificadorDeFirma
    {
        public bool Verificar(string proveedor, string marcaDeTiempo, ReadOnlyMemory<byte> cuerpo, string firma) => proveedor == "n8n";
    }
}
