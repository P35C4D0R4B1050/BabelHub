using System.Net;
using System.Text;
using System.Text.Json;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pagos;
using BabelHub.Ecommerce.Infrastructure.Pagos;
using Microsoft.Extensions.DependencyInjection;
using MedioDelDominio = BabelHub.Ecommerce.Domain.Pagos.MedioDePago;

namespace BabelHub.IntegrationTests.Pagos;

/// <summary>
/// T59: el adaptador de Mercado Pago (Orders) contra un servidor HTTP simulado con las respuestas que observó la spike del 2026-12-02 (anexo §9 de la investigación): ninguna llamada real, ninguna credencial real. Cubre el cobro con
/// tarjeta y Yape, el rechazo como HTTP 402, el pendiente, la consulta por la referencia propia, el reembolso, el aviso y que el cobro y el reembolso no se reintentan.
/// </summary>
public sealed class MercadoPagoPasarelaDePagoTests
{
    private static readonly string TokenDeAcceso = "APP_USR-" + "0000000000000000-000000-" + "0123456789abcdef0123456789abcdef-1234567890";
    private static readonly string TokenDeTarjeta = "tkn_" + "0123456789abcdef0123456789abcdef";
    private const string IdDeOrden = "ORDTST01M8V5TS74HC3HVBBPMRHHYEWW";
    private static readonly DateTimeOffset Inicio = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    private static MercadoPagoPasarelaDePago Adaptador(Falso falso) =>
        new(new HttpClient(falso) { BaseAddress = new Uri(OpcionesDeMercadoPago.UrlDeLaApi) }, new OpcionesDeMercadoPago(new ValorSecreto(TokenDeAcceso), EsperaEntreBusquedas: TimeSpan.Zero));

    private static SolicitudDeCobroEnPasarela Solicitud(Guid? referencia = null, MedioDelDominio medio = MedioDelDominio.Tarjeta, decimal importe = 140m, string? correo = "cliente@example.test", string? metodo = "visa") =>
        new(
            referencia ?? Guid.NewGuid(),
            Importe.De(importe),
            medio,
            TokenDelMedioDePago.Crear(TokenDeTarjeta),
            correo,
            DocumentoDelPagador.Crear("12345678"),
            medio == MedioDelDominio.Yape ? CelularDeYape.Crear("111111111") : null,
            medio == MedioDelDominio.Yape ? "yape" : metodo);

    private static string Orden(Guid referencia, string estado = "processed", string detalle = "accredited", string total = "140.00", string pagado = "140.00") =>
        $$$"""
        {"id":"{{{IdDeOrden}}}","type":"online","processing_mode":"automatic","external_reference":"{{{referencia:D}}}","total_amount":"{{{total}}}","total_paid_amount":"{{{pagado}}}","country_code":"PER","status":"{{{estado}}}","status_detail":"{{{detalle}}}","currency":"PEN",
         "transactions":{"payments":[{"id":"PAY01M8V5TS7WZ26ZZNPDE7HAJ221","amount":"{{{total}}}","paid_amount":"{{{pagado}}}","status":"{{{estado}}}","status_detail":"{{{detalle}}}"}]}}
        """;

    private static string Rechazo(Guid referencia, string motivo) =>
        $$$"""
        {"errors":[{"code":"failed","message":"The following transactions failed","details":["PAY01M8V6CE98B4KTPBQ0QKNV9Z59: {{{motivo}}}"]}],"data":{"id":"{{{IdDeOrden}}}","type":"online","external_reference":"{{{referencia:D}}}","total_amount":"140.00","total_paid_amount":"0.00","status":"failed","status_detail":"failed","currency":"PEN"}}
        """;

    // ---------- Cobrar ----------

    [Fact]
    [Trait("Criterio", "AC-PAG-49")]
    public async Task Una_orden_procesada_se_aprueba_con_el_importe_la_referencia_propia_y_solo_lo_que_pide_la_pasarela()
    {
        var solicitud = Solicitud();
        var falso = new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, Orden(solicitud.ReferenciaOpaca));

        var resultado = await Adaptador(falso).Cobrar(solicitud);

        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, resultado.Tipo);
        Assert.Equal(IdDeOrden, resultado.ReferenciaDePasarela);
        Assert.Equal(Importe.De(140m), resultado.Importe);
        Assert.Equal("PEN", resultado.Moneda);
        Assert.Equal(solicitud.ReferenciaOpaca, resultado.ReferenciaOpaca);
        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, resultado.Validar(IntentoDeCobro.Iniciar(solicitud.ReferenciaOpaca, Guid.NewGuid(), MedioDelDominio.Tarjeta, Importe.De(140m), Inicio)).Tipo);

        var enviada = Assert.Single(falso.Recibidas);
        Assert.Equal(HttpMethod.Post, enviada.Metodo);
        Assert.Equal("/v1/orders", enviada.Ruta);
        Assert.Equal("Bearer " + TokenDeAcceso, enviada.Autorizacion);
        Assert.Equal(solicitud.ReferenciaOpaca.ToString("D"), enviada.Cabeceras["X-Idempotency-Key"]);
        using var cuerpo = enviada.Json!;
        var raiz = cuerpo.RootElement;
        Assert.Equal("online", raiz.GetProperty("type").GetString());
        Assert.Equal("automatic", raiz.GetProperty("processing_mode").GetString());
        Assert.Equal("140.00", raiz.GetProperty("total_amount").GetString());
        Assert.Equal(solicitud.ReferenciaOpaca.ToString("D"), raiz.GetProperty("external_reference").GetString());
        var payer = raiz.GetProperty("payer");
        Assert.Equal("cliente@example.test", payer.GetProperty("email").GetString());
        Assert.Equal("DNI", payer.GetProperty("identification").GetProperty("type").GetString());
        Assert.Equal("12345678", payer.GetProperty("identification").GetProperty("number").GetString());
        var pago = raiz.GetProperty("transactions").GetProperty("payments")[0];
        Assert.Equal("140.00", pago.GetProperty("amount").GetString());
        var metodo = pago.GetProperty("payment_method");
        Assert.Equal("visa", metodo.GetProperty("id").GetString());
        Assert.Equal("credit_card", metodo.GetProperty("type").GetString());
        Assert.Equal(TokenDeTarjeta, metodo.GetProperty("token").GetString());
        Assert.Equal(1, metodo.GetProperty("installments").GetInt32());

        // PAG-30: ni el nombre, ni la dirección, ni el celular de contacto.
        Assert.Equal(["email", "identification"], payer.EnumerateObject().Select(p => p.Name).Order().ToArray());
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-01")]
    public async Task Yape_se_cobra_con_el_metodo_yape_de_tipo_debito_y_el_celular_con_codigo_de_area()
    {
        var solicitud = Solicitud(medio: MedioDelDominio.Yape);
        var falso = new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, Orden(solicitud.ReferenciaOpaca));

        var resultado = await Adaptador(falso).Cobrar(solicitud);

        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, resultado.Tipo);
        using var cuerpo = Assert.Single(falso.Recibidas).Json!;
        var raiz = cuerpo.RootElement;
        var metodo = raiz.GetProperty("transactions").GetProperty("payments")[0].GetProperty("payment_method");
        Assert.Equal("yape", metodo.GetProperty("id").GetString());
        Assert.Equal("debit_card", metodo.GetProperty("type").GetString());
        var telefono = raiz.GetProperty("payer").GetProperty("phone");
        Assert.Equal("51", telefono.GetProperty("area_code").GetString());
        Assert.Equal("111111111", telefono.GetProperty("number").GetString());
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-51")]
    [InlineData("insufficient_amount", MotivoDeRechazo.FondosInsuficientes)]
    [InlineData("rejected_by_issuer", MotivoDeRechazo.TarjetaRechazada)]
    [InlineData("algo_que_no_conozco", MotivoDeRechazo.Otro)]
    public async Task Un_rechazo_llega_como_402_con_la_orden_y_se_traduce_a_la_lista_cerrada(string motivo, MotivoDeRechazo esperado)
    {
        var solicitud = Solicitud();
        var falso = new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.PaymentRequired, Rechazo(solicitud.ReferenciaOpaca, motivo));

        var resultado = await Adaptador(falso).Cobrar(solicitud);

        Assert.Equal(TipoDeResultadoDeCobro.Rechazado, resultado.Tipo);
        Assert.Equal(esperado, resultado.Motivo);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-51")]
    public async Task Un_rechazo_de_yape_es_yape_rechazado()
    {
        var solicitud = Solicitud(medio: MedioDelDominio.Yape);
        var falso = new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.PaymentRequired, Rechazo(solicitud.ReferenciaOpaca, "rejected_by_issuer"));

        Assert.Equal(MotivoDeRechazo.YapeRechazado, (await Adaptador(falso).Cobrar(solicitud)).Motivo);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-51")]
    [InlineData("processing", "in_process")]
    [InlineData("action_required", "waiting_payment")]
    [InlineData("estado_nuevo", "detalle_nuevo")]
    public async Task Lo_pendiente_o_no_previsto_queda_sin_respuesta_para_que_decida_la_consulta(string estado, string detalle)
    {
        var solicitud = Solicitud();
        var falso = new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, Orden(solicitud.ReferenciaOpaca, estado, detalle, pagado: "0.00"));

        Assert.Equal(TipoDeResultadoDeCobro.SinRespuesta, (await Adaptador(falso).Cobrar(solicitud)).Tipo);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-50")]
    public async Task Una_orden_cobrada_por_otro_importe_se_devuelve_tal_cual_para_que_el_dominio_la_trate_como_dudosa()
    {
        var solicitud = Solicitud();
        var falso = new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, Orden(solicitud.ReferenciaOpaca, total: "150.00", pagado: "150.00"));

        var resultado = await Adaptador(falso).Cobrar(solicitud);
        var validado = resultado.Validar(IntentoDeCobro.Iniciar(solicitud.ReferenciaOpaca, Guid.NewGuid(), MedioDelDominio.Tarjeta, Importe.De(140m), Inicio));

        Assert.Equal(Importe.De(150m), resultado.Importe);
        Assert.True(validado.RequiereConciliacionManual);
        Assert.Equal(IdDeOrden, validado.OrdenCobrada);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-50")]
    public async Task Una_orden_con_otra_referencia_propia_se_devuelve_tal_cual_y_una_sin_referencia_queda_sin_respuesta()
    {
        var solicitud = Solicitud();
        var otra = new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, Orden(Guid.NewGuid()));
        var sin = new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, """{"id":"ORD1","status":"processed","status_detail":"accredited","total_amount":"140.00","total_paid_amount":"140.00","currency":"PEN"}""");

        var resultadoOtra = await Adaptador(otra).Cobrar(solicitud);

        Assert.NotEqual(solicitud.ReferenciaOpaca, resultadoOtra.ReferenciaOpaca);
        Assert.Equal(TipoDeResultadoDeCobro.SinRespuesta, (await Adaptador(sin).Cobrar(solicitud)).Tipo);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-06")]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.Created)]
    public async Task Un_error_del_servicio_un_conflicto_o_un_cuerpo_ilegible_es_sin_respuesta(HttpStatusCode estado)
    {
        var solicitud = Solicitud();
        var falso = new Falso().Cuando(HttpMethod.Post, "/v1/orders", estado, estado == HttpStatusCode.Created ? "no es json" : """{"message":"error"}""");

        Assert.Equal(TipoDeResultadoDeCobro.SinRespuesta, (await Adaptador(falso).Cobrar(solicitud)).Tipo);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-06")]
    public async Task Una_falla_de_red_o_un_tiempo_agotado_es_sin_respuesta_y_no_se_reintenta()
    {
        var solicitud = Solicitud();
        var falso = new Falso().Falla(HttpMethod.Post, "/v1/orders", new HttpRequestException("sin red"));

        Assert.Equal(TipoDeResultadoDeCobro.SinRespuesta, (await Adaptador(falso).Cobrar(solicitud)).Tipo);
        Assert.Single(falso.Recibidas);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-56")]
    public async Task Un_error_de_validacion_400_es_un_rechazo_y_sin_correo_no_se_llama_a_la_pasarela()
    {
        var solicitud = Solicitud();
        var falso = new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.BadRequest, """{"errors":[{"code":"missing_required_params","message":"x"}]}""");

        var rechazo = await Adaptador(falso).Cobrar(solicitud);
        var sinCorreo = await Adaptador(falso).Cobrar(Solicitud(correo: null));

        Assert.Equal(TipoDeResultadoDeCobro.Rechazado, rechazo.Tipo);
        Assert.Equal(MotivoDeRechazo.Otro, rechazo.Motivo);
        Assert.Equal(TipoDeResultadoDeCobro.Rechazado, sinCorreo.Tipo);
        Assert.Single(falso.Recibidas);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-54")]
    public async Task El_token_de_acceso_viaja_solo_en_la_cabecera_y_ningun_texto_repite_el_token_el_correo_ni_el_documento()
    {
        var solicitud = Solicitud();
        var falso = new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, Orden(solicitud.ReferenciaOpaca));
        var adaptador = Adaptador(falso);

        var resultado = await adaptador.Cobrar(solicitud);

        var textos = resultado + " " + new OpcionesDeMercadoPago(new ValorSecreto(TokenDeAcceso)) + " " + solicitud + " " + resultado.Validar(IntentoDeCobro.Iniciar(solicitud.ReferenciaOpaca, Guid.NewGuid(), MedioDelDominio.Tarjeta, Importe.De(140m), Inicio));
        foreach (var secreto in new[] { TokenDeAcceso, TokenDeTarjeta, "cliente@example.test", "12345678", IdDeOrden })
        {
            Assert.DoesNotContain(secreto, textos, StringComparison.Ordinal);
        }
    }

    // ---------- El ambiente y las credenciales (AC-PAG-62) ----------

    private static MercadoPagoPasarelaDePago ConAmbiente(Falso falso, string ambiente) =>
        new(new HttpClient(falso) { BaseAddress = new Uri(OpcionesDeMercadoPago.UrlDeLaApi) }, new OpcionesDeMercadoPago(new ValorSecreto(TokenDeAcceso), ambiente));

    [Theory]
    [Trait("Criterio", "AC-PAG-62")]
    [InlineData("pruebas", "BABELHUB_REAL")]
    [InlineData("produccion", "TESTUSER123456")]
    public async Task Una_cuenta_que_no_es_del_ambiente_declarado_cierra_el_cobro_sin_llamar_a_orders(string ambiente, string nickname)
    {
        var solicitud = Solicitud();
        var falso = new Falso()
            .Cuando(HttpMethod.Get, "/users/me", HttpStatusCode.OK, $$"""{"id":1,"nickname":"{{nickname}}"}""")
            .Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, Orden(solicitud.ReferenciaOpaca));

        var resultado = await ConAmbiente(falso, ambiente).Cobrar(solicitud);

        Assert.Equal(TipoDeResultadoDeCobro.Rechazado, resultado.Tipo);
        Assert.DoesNotContain(falso.Recibidas, r => r.Metodo == HttpMethod.Post);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-62")]
    [InlineData("pruebas", "TESTUSER123456")]
    [InlineData("produccion", "BABELHUB_REAL")]
    public async Task Una_cuenta_del_ambiente_declarado_cobra_y_la_comprobacion_se_hace_una_sola_vez(string ambiente, string nickname)
    {
        var falso = new Falso().Cuando(HttpMethod.Get, "/users/me", HttpStatusCode.OK, $$"""{"id":1,"nickname":"{{nickname}}"}""");
        var adaptador = ConAmbiente(falso, ambiente);
        var primera = Solicitud();
        var segunda = Solicitud();
        falso.Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, Orden(primera.ReferenciaOpaca));

        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, (await adaptador.Cobrar(primera)).Tipo);
        await adaptador.Cobrar(segunda);

        Assert.Equal(1, falso.Recibidas.Count(r => r.Metodo == HttpMethod.Get && r.Ruta.Contains("/users/me", StringComparison.Ordinal)));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-62")]
    [InlineData(HttpStatusCode.InternalServerError, "{}")]
    [InlineData(HttpStatusCode.OK, """{"id":1}""")]
    public async Task Si_la_cuenta_no_se_puede_leer_o_no_trae_el_dato_y_el_ambiente_es_de_pruebas_no_se_cobra(HttpStatusCode estado, string cuerpo)
    {
        var solicitud = Solicitud();
        var falso = new Falso()
            .Cuando(HttpMethod.Get, "/users/me", estado, cuerpo)
            .Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, Orden(solicitud.ReferenciaOpaca));

        var resultado = await ConAmbiente(falso, "pruebas").Cobrar(solicitud);

        Assert.Equal(TipoDeResultadoDeCobro.Rechazado, resultado.Tipo);
        Assert.DoesNotContain(falso.Recibidas, r => r.Metodo == HttpMethod.Post);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-62")]
    [InlineData(HttpStatusCode.InternalServerError, "{}")]
    [InlineData(HttpStatusCode.OK, """{"id":1}""")]
    public async Task Si_la_cuenta_no_se_puede_leer_o_no_trae_el_dato_y_el_ambiente_es_produccion_se_cobra(HttpStatusCode estado, string cuerpo)
    {
        var solicitud = Solicitud();
        var falso = new Falso()
            .Cuando(HttpMethod.Get, "/users/me", estado, cuerpo)
            .Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, Orden(solicitud.ReferenciaOpaca));

        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, (await ConAmbiente(falso, "produccion").Cobrar(solicitud)).Tipo);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-62")]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Una_credencial_mala_no_se_muestra_como_un_rechazo_de_la_tarjeta(HttpStatusCode estado)
    {
        var falso = new Falso().Cuando(HttpMethod.Post, "/v1/orders", estado, """{"message":"invalid access token"}""");

        Assert.Equal(TipoDeResultadoDeCobro.SinRespuesta, (await Adaptador(falso).Cobrar(Solicitud())).Tipo);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-30")]
    public async Task A_la_pasarela_solo_viaja_lo_que_cada_medio_pide_el_documento_con_la_tarjeta_y_el_celular_con_yape()
    {
        var tarjeta = Solicitud();
        var yape = Solicitud(medio: MedioDelDominio.Yape);
        var falso = new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Created, Orden(tarjeta.ReferenciaOpaca));

        await Adaptador(falso).Cobrar(tarjeta);
        await Adaptador(falso).Cobrar(yape);

        using var conTarjeta = falso.Recibidas[0].Json!;
        using var conYape = falso.Recibidas[1].Json!;
        Assert.Equal(["email", "identification"], conTarjeta.RootElement.GetProperty("payer").EnumerateObject().Select(p => p.Name).Order().ToArray());
        Assert.Equal(["email", "phone"], conYape.RootElement.GetProperty("payer").EnumerateObject().Select(p => p.Name).Order().ToArray());
    }

    // ---------- Consultar ----------

    private static string Busqueda(Guid referencia, string estado, string detalle, string importe = "140", string moneda = "PEN") =>
        $$$"""{"results":[{"id":191739175383,"status":"{{{estado}}}","status_detail":"{{{detalle}}}","transaction_amount":{{{importe}}},"currency_id":"{{{moneda}}}","external_reference":"{{{referencia:D}}}","order":{"id":"{{{IdDeOrden}}}"}}]}""";

    // Lo que observó la sandbox real (2026-12-03): el pago de /v1/payments/search trae la orden VACÍA.
    private static string BusquedaSinOrden(Guid referencia) =>
        $$$"""{"results":[{"id":191739175383,"status":"approved","status_detail":"accredited","transaction_amount":140,"currency_id":"PEN","external_reference":"{{{referencia:D}}}","order":{}}]}""";

    private static string BusquedaDeOrdenes(Guid referencia, string idDeLaOrden = IdDeOrden, string? referenciaDeLaOrden = null) =>
        $$$"""{"data":[{"id":"{{{idDeLaOrden}}}","external_reference":"{{{referenciaDeLaOrden ?? referencia.ToString("D")}}}","status":"processed","status_detail":"accredited"}]}""";

    [Fact]
    [Trait("Criterio", "AC-PAG-52")]
    public async Task Un_pago_hallado_sin_orden_se_resuelve_a_la_orden_por_la_referencia_propia_igual_que_lo_que_devolvio_Cobrar()
    {
        var referencia = Guid.NewGuid();
        var falso = new Falso()
            .Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.OK, BusquedaSinOrden(referencia))
            .Cuando(HttpMethod.Get, "/v1/orders?external_reference=", HttpStatusCode.OK, BusquedaDeOrdenes(referencia));

        var resultado = await Adaptador(falso).ConsultarEstado(referencia, iniciadoEn: DateTimeOffset.UtcNow.AddMinutes(-40));

        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, resultado.Tipo);
        Assert.Equal(IdDeOrden, resultado.ReferenciaDePasarela);
        var busqueda = Assert.Single(falso.Recibidas, r => r.Ruta.StartsWith("/v1/orders?", StringComparison.Ordinal));
        Assert.Contains("external_reference=" + referencia.ToString("D"), busqueda.Ruta, StringComparison.Ordinal);
        Assert.Contains("begin_date=", busqueda.Ruta, StringComparison.Ordinal);
        Assert.Contains("end_date=", busqueda.Ruta, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-52")]
    public async Task Si_la_busqueda_de_ordenes_aun_no_indexo_el_cobro_se_vuelve_a_buscar_y_se_devuelve_la_orden()
    {
        var referencia = Guid.NewGuid();
        var falso = new Falso()
            .Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.OK, BusquedaSinOrden(referencia))
            .CuandoEnSecuencia(
                HttpMethod.Get,
                "/v1/orders?external_reference=",
                (HttpStatusCode.OK, """{"data":[],"paging":{"total":0}}"""),
                (HttpStatusCode.OK, """{"data":[],"paging":{"total":0}}"""),
                (HttpStatusCode.OK, BusquedaDeOrdenes(referencia)));

        var resultado = await Adaptador(falso).ConsultarEstado(referencia);

        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, resultado.Tipo);
        Assert.Equal(IdDeOrden, resultado.ReferenciaDePasarela);
        Assert.Equal(3, falso.Recibidas.Count(r => r.Ruta.StartsWith("/v1/orders?", StringComparison.Ordinal)));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-52")]
    public async Task Si_la_orden_nunca_aparece_se_reintenta_un_numero_acotado_de_veces_y_se_conserva_la_referencia_del_pago()
    {
        var referencia = Guid.NewGuid();
        var falso = new Falso()
            .Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.OK, BusquedaSinOrden(referencia))
            .Cuando(HttpMethod.Get, "/v1/orders?external_reference=", HttpStatusCode.OK, """{"data":[]}""");

        var resultado = await Adaptador(falso).ConsultarEstado(referencia);

        Assert.Equal("pago-191739175383", resultado.ReferenciaDePasarela);
        Assert.Equal(1 + OpcionesDeMercadoPago.ReintentosDeLaBusqueda, falso.Recibidas.Count(r => r.Ruta.StartsWith("/v1/orders?", StringComparison.Ordinal)));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-52")]
    [InlineData("falla")]
    [InlineData("otra-referencia")]
    [InlineData("vacia")]
    public async Task Si_la_orden_no_se_puede_resolver_el_pago_conserva_su_propia_referencia(string caso)
    {
        var referencia = Guid.NewGuid();
        var falso = new Falso().Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.OK, BusquedaSinOrden(referencia));
        _ = caso switch
        {
            "falla" => falso.Cuando(HttpMethod.Get, "/v1/orders?external_reference=", HttpStatusCode.InternalServerError, "{}"),
            "otra-referencia" => falso.Cuando(HttpMethod.Get, "/v1/orders?external_reference=", HttpStatusCode.OK, BusquedaDeOrdenes(referencia, referenciaDeLaOrden: Guid.NewGuid().ToString("D"))),
            _ => falso.Cuando(HttpMethod.Get, "/v1/orders?external_reference=", HttpStatusCode.OK, """{"data":[]}"""),
        };

        var resultado = await Adaptador(falso).ConsultarEstado(referencia);

        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, resultado.Tipo);
        Assert.Equal("pago-191739175383", resultado.ReferenciaDePasarela);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-52")]
    public async Task La_consulta_busca_por_la_referencia_propia_y_un_pago_aprobado_se_acepta_con_su_orden()
    {
        var referencia = Guid.NewGuid();
        var falso = new Falso().Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.OK, Busqueda(referencia, "approved", "accredited"));

        var resultado = await Adaptador(falso).ConsultarEstado(referencia);

        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, resultado.Tipo);
        Assert.Equal(IdDeOrden, resultado.ReferenciaDePasarela);
        Assert.Equal(Importe.De(140m), resultado.Importe);
        Assert.Equal(referencia, resultado.ReferenciaOpaca);
        var enviada = Assert.Single(falso.Recibidas);
        Assert.Contains("external_reference=" + referencia.ToString("D"), enviada.Ruta, StringComparison.Ordinal);
        Assert.Equal("Bearer " + TokenDeAcceso, enviada.Autorizacion);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-52")]
    [InlineData("in_process", "pending_contingency")]
    [InlineData("pending", "pending_waiting_payment")]
    [InlineData("authorized", "pending_capture")]
    public async Task Un_pago_en_proceso_o_pendiente_se_sigue_esperando(string estado, string detalle)
    {
        var referencia = Guid.NewGuid();
        var falso = new Falso().Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.OK, Busqueda(referencia, estado, detalle));

        Assert.Equal(TipoDeResultadoDeCobro.SinRespuesta, (await Adaptador(falso).ConsultarEstado(referencia)).Tipo);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-52")]
    public async Task Un_pago_rechazado_se_traduce_y_sin_resultados_o_con_error_no_se_concluye_nada()
    {
        var referencia = Guid.NewGuid();
        var rechazado = new Falso().Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.OK, Busqueda(referencia, "rejected", "cc_rejected_insufficient_amount"));
        var vacio = new Falso().Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.OK, """{"results":[]}""");
        var caido = new Falso().Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.InternalServerError, "{}");

        var resultado = await Adaptador(rechazado).ConsultarEstado(referencia);

        Assert.Equal(TipoDeResultadoDeCobro.Rechazado, resultado.Tipo);
        Assert.Equal(MotivoDeRechazo.FondosInsuficientes, resultado.Motivo);
        Assert.Equal(TipoDeResultadoDeCobro.SinRespuesta, (await Adaptador(vacio).ConsultarEstado(referencia)).Tipo);
        Assert.Equal(TipoDeResultadoDeCobro.SinRespuesta, (await Adaptador(caido).ConsultarEstado(referencia)).Tipo);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-50")]
    public async Task Un_pago_aprobado_por_otro_importe_o_moneda_se_devuelve_tal_cual()
    {
        var referencia = Guid.NewGuid();
        var otroImporte = new Falso().Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.OK, Busqueda(referencia, "approved", "accredited", importe: "139.5"));
        var otraMoneda = new Falso().Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.OK, Busqueda(referencia, "approved", "accredited", moneda: "USD"));

        Assert.Equal(Importe.De(139.5m), (await Adaptador(otroImporte).ConsultarEstado(referencia)).Importe);
        Assert.Equal("USD", (await Adaptador(otraMoneda).ConsultarEstado(referencia)).Moneda);
    }

    // ---------- Reembolsar ----------

    [Fact]
    [Trait("Criterio", "AC-PAG-57")]
    public async Task Un_reembolso_total_pide_la_orden_con_el_cuerpo_vacio_y_su_id_como_clave_de_idempotencia()
    {
        var reembolsoId = Guid.NewGuid();
        var falso = new Falso()
            .Cuando(HttpMethod.Get, "/v1/orders/" + IdDeOrden, HttpStatusCode.OK, Orden(Guid.NewGuid()))
            .Cuando(HttpMethod.Post, "/v1/orders/" + IdDeOrden + "/refund", HttpStatusCode.Created, """{"id":"ORDTST01M8V5TS74HC3HVBBPMRHHYEWW","status":"refunded"}""");

        var resultado = await Adaptador(falso).Reembolsar(reembolsoId, IdDeOrden, Importe.De(140m));

        Assert.Equal(TipoDeResultadoDeReembolsoEnPasarela.Aplicado, resultado.Tipo);
        var pedido = Assert.Single(falso.Recibidas, r => r.Metodo == HttpMethod.Post);
        Assert.Equal(reembolsoId.ToString("D"), pedido.Cabeceras["X-Idempotency-Key"]);
        Assert.True(string.IsNullOrWhiteSpace(pedido.Cuerpo) || pedido.Cuerpo == "{}");
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-57")]
    public async Task Un_reembolso_parcial_indica_el_monto_y_la_transaccion()
    {
        var falso = new Falso()
            .Cuando(HttpMethod.Get, "/v1/orders/" + IdDeOrden, HttpStatusCode.OK, Orden(Guid.NewGuid()))
            .Cuando(HttpMethod.Post, "/v1/orders/" + IdDeOrden + "/refund", HttpStatusCode.Created, """{"id":"x"}""");

        var resultado = await Adaptador(falso).Reembolsar(Guid.NewGuid(), IdDeOrden, Importe.De(40m));

        Assert.Equal(TipoDeResultadoDeReembolsoEnPasarela.Aplicado, resultado.Tipo);
        using var cuerpo = Assert.Single(falso.Recibidas, r => r.Metodo == HttpMethod.Post).Json!;
        var transaccion = cuerpo.RootElement.GetProperty("transactions")[0];
        Assert.Equal("PAY01M8V5TS7WZ26ZZNPDE7HAJ221", transaccion.GetProperty("id").GetString());
        Assert.Equal("40.00", transaccion.GetProperty("amount").GetString());
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-57")]
    [InlineData(400, "refund_amount_exceeds", false, "Rechazado")]
    [InlineData(400, "otro_error_400", false, "Rechazado")]
    [InlineData(400, "order_refund_already_in_process", false, "SinRespuesta")]
    [InlineData(404, "transaction_not_found", false, "Rechazado")]
    [InlineData(409, "order_already_refunded", true, "Aplicado")]
    [InlineData(409, "order_already_refunded", false, "Rechazado")]
    [InlineData(409, "cannot_refund_order", true, "Rechazado")]
    [InlineData(409, "idempotency_key_already_used", true, "Rechazado")]
    [InlineData(409, "order_refund_already_in_process", true, "SinRespuesta")]
    [InlineData(409, "codigo_desconocido", true, "SinRespuesta")]
    [InlineData(422, "unprocessable_entity", true, "SinRespuesta")]
    [InlineData(429, "too_many_requests", true, "SinRespuesta")]
    [InlineData(500, "internal_error", true, "SinRespuesta")]
    [InlineData(401, "invalid_credentials", true, "SinRespuesta")]
    public async Task Un_reembolso_se_clasifica_segun_el_error_de_la_pasarela_y_el_422_es_transitorio(int estado, string codigo, bool total, string esperado)
    {
        var falso = new Falso()
            .Cuando(HttpMethod.Get, "/v1/orders/" + IdDeOrden, HttpStatusCode.OK, Orden(Guid.NewGuid()))
            .Cuando(HttpMethod.Post, "/refund", (HttpStatusCode)estado, "{\"errors\":[{\"code\":\"" + codigo + "\",\"message\":\"texto de la pasarela\"}]}");

        var resultado = await Adaptador(falso).Reembolsar(Guid.NewGuid(), IdDeOrden, Importe.De(total ? 140m : 40m));

        Assert.Equal(Enum.Parse<TipoDeResultadoDeReembolsoEnPasarela>(esperado), resultado.Tipo);
        Assert.Single(falso.Recibidas, r => r.Metodo == HttpMethod.Post);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-57")]
    public async Task El_estado_http_y_el_codigo_de_error_salen_en_el_resultado_y_en_el_registro_sin_el_texto_de_la_pasarela()
    {
        var falso = new Falso()
            .Cuando(HttpMethod.Get, "/v1/orders/" + IdDeOrden, HttpStatusCode.OK, Orden(Guid.NewGuid()))
            .Cuando(HttpMethod.Post, "/refund", HttpStatusCode.UnprocessableEntity, """{"errors":[{"code":"unprocessable_entity","message":"Post processing rejected the operation. cliente@example.test"}]}""");
        var registro = new RegistroCapturado<MercadoPagoPasarelaDePago>();
        var adaptador = new MercadoPagoPasarelaDePago(new HttpClient(falso) { BaseAddress = new Uri(OpcionesDeMercadoPago.UrlDeLaApi) }, new OpcionesDeMercadoPago(new ValorSecreto(TokenDeAcceso)), registro);

        var resultado = await adaptador.Reembolsar(Guid.NewGuid(), IdDeOrden, Importe.De(40m));

        Assert.Equal("http=422;codigo=unprocessable_entity", resultado.Diagnostico);
        var lineas = string.Join(" | ", registro.Lineas);
        Assert.Contains("422", lineas, StringComparison.Ordinal);
        Assert.Contains("unprocessable_entity", lineas, StringComparison.Ordinal);
        Assert.DoesNotContain("Post processing", lineas, StringComparison.Ordinal);
        Assert.DoesNotContain("cliente@example.test", lineas, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-57")]
    public async Task Si_no_se_puede_leer_la_orden_el_reembolso_no_se_pide_y_la_consulta_de_reembolsos_no_reconoce_ninguno_aplicado()
    {
        var falso = new Falso().Falla(HttpMethod.Get, "/v1/orders/", new HttpRequestException("sin red"));
        var adaptador = Adaptador(falso);

        Assert.Equal(TipoDeResultadoDeReembolsoEnPasarela.SinRespuesta, (await adaptador.Reembolsar(Guid.NewGuid(), IdDeOrden, Importe.De(40m))).Tipo);
        Assert.DoesNotContain(falso.Recibidas, r => r.Metodo == HttpMethod.Post);
        Assert.Empty((await adaptador.ConsultarReembolsos(IdDeOrden))!);
    }

    // ---------- Nada sensible en los registros (AC-PAG-54, PAG-61) ----------

    private sealed class RegistroCapturado<T> : Microsoft.Extensions.Logging.ILogger<T>
    {
        public List<string> Lineas { get; } = [];

        public IDisposable? BeginScope<TState>(TState estado)
            where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel nivel) => true;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel nivel, Microsoft.Extensions.Logging.EventId evento, TState estado, Exception? excepcion, Func<TState, Exception?, string> formateador) =>
            Lineas.Add(formateador(estado, excepcion) + " " + excepcion);
    }

    private const string DocumentoSembrado = "12345678";
    private const string CelularSembrado = "111111111";
    private const string FirmaSembrada = "ts=1764672000123,v1=0f1e2d3c4b5a69788796a5b4c3d2e1f00f1e2d3c4b5a69788796a5b4c3d2e1f0";

    [Theory]
    [Trait("Criterio", "AC-PAG-54")]
    [InlineData("tarjeta", "error-de-red")]
    [InlineData("yape", "error-de-red")]
    [InlineData("tarjeta", "respuesta-500")]
    [InlineData("yape", "respuesta-500")]
    [InlineData("tarjeta", "credencial-mala")]
    public async Task Un_cobro_que_falla_no_deja_el_token_el_documento_el_celular_la_firma_ni_el_Access_Token_en_los_registros_ni_en_el_resultado(string medio, string falla)
    {
        var solicitud = Solicitud(medio: medio == "yape" ? MedioDelDominio.Yape : MedioDelDominio.Tarjeta);
        var eco = $"{TokenDeAcceso} {TokenDeTarjeta} {DocumentoSembrado} {CelularSembrado} {FirmaSembrada}";
        var falso = falla switch
        {
            "error-de-red" => new Falso().Falla(HttpMethod.Post, "/v1/orders", new HttpRequestException(eco)),
            "respuesta-500" => new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.InternalServerError, "{\"message\":\"" + eco + "\"}"),
            _ => new Falso().Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.Unauthorized, "{\"message\":\"" + eco + "\"}"),
        };
        var registro = new RegistroCapturado<MercadoPagoPasarelaDePago>();
        var adaptador = new MercadoPagoPasarelaDePago(new HttpClient(falso) { BaseAddress = new Uri(OpcionesDeMercadoPago.UrlDeLaApi) }, new OpcionesDeMercadoPago(new ValorSecreto(TokenDeAcceso)), registro);

        var resultado = await adaptador.Cobrar(solicitud);

        var visible = string.Join(" | ", registro.Lineas) + " " + resultado + " " + solicitud + " " + solicitud.Documento + " " + solicitud.Celular + " " + solicitud.Token;
        Assert.NotEmpty(registro.Lineas);
        foreach (var sembrado in new[] { TokenDeAcceso, TokenDeTarjeta, DocumentoSembrado, CelularSembrado, FirmaSembrada, "cliente@example.test" })
        {
            Assert.DoesNotContain(sembrado, visible, StringComparison.Ordinal);
        }
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-54")]
    [InlineData("Authorization: Bearer APP_USR-0000000000000000-000000-0123456789abcdef0123456789abcdef-1234567890")]
    [InlineData("x-signature: ts=1764672000123,v1=0f1e2d3c4b5a69788796a5b4c3d2e1f0")]
    [InlineData("error con APP_USR-0000000000000000-000000-0123456789abcdef0123456789abcdef-1234567890 en el texto")]
    [InlineData("documento=12345678")]
    [InlineData("celular: 111111111")]
    [InlineData("\"token\":\"tkn_0123456789abcdef0123456789abcdef\"")]
    public void El_redactor_de_registros_oculta_las_credenciales_y_los_datos_de_la_pasarela(string texto)
    {
        var redactado = RedactorDeDatosProhibidos.Redactar(texto);

        Assert.Contains(ValorSecreto.Redactado, redactado, StringComparison.Ordinal);
        foreach (var sembrado in new[] { "APP_USR-0000", "0123456789abcdef", "12345678", "111111111", "0f1e2d3c4b5a6978" })
        {
            Assert.DoesNotContain(sembrado, redactado, StringComparison.Ordinal);
        }
    }

    // ---------- Aviso ----------

    [Fact]
    [Trait("Criterio", "AC-PAG-53")]
    public void El_aviso_se_lee_sin_red_y_solo_entrega_el_id_del_evento_y_la_referencia_propia()
    {
        var referencia = Guid.NewGuid();
        var adaptador = Adaptador(new Falso());

        var aviso = adaptador.InterpretarAviso(Encoding.UTF8.GetBytes($$$"""{"action":"order.processed","type":"order","data":{"id":"{{{IdDeOrden}}}","external_reference":"{{{referencia:D}}}","status":"processed"}}"""));

        Assert.NotNull(aviso);
        Assert.Equal(IdDeOrden, aviso!.IdDeEntrada);
        Assert.Equal(referencia, aviso.ReferenciaOpaca);
        Assert.Null(adaptador.InterpretarAviso(Encoding.UTF8.GetBytes("no es json")));
        Assert.Null(adaptador.InterpretarAviso(Encoding.UTF8.GetBytes("""{"type":"order","data":{"id":"x","external_reference":"no-es-guid"}}""")));
        Assert.Null(adaptador.InterpretarAviso(Encoding.UTF8.GetBytes("""{"type":"order","data":{}}""")));
    }

    // ---------- El cliente HTTP ----------

    [Fact]
    [Trait("Criterio", "AC-PAG-49")]
    public async Task El_cliente_http_reintenta_una_lectura_pero_nunca_el_cobro_ni_el_reembolso()
    {
        var falso = new Falso()
            .Cuando(HttpMethod.Get, "/v1/payments/search", HttpStatusCode.ServiceUnavailable, "{}")
            .Cuando(HttpMethod.Post, "/v1/orders", HttpStatusCode.ServiceUnavailable, "{}");
        var servicios = new ServiceCollection();
        servicios.AgregarClienteDeMercadoPago().ConfigurePrimaryHttpMessageHandler(() => falso);
        await using var proveedor = servicios.BuildServiceProvider();
        var cliente = proveedor.GetRequiredService<IHttpClientFactory>().CreateClient(OpcionesDeMercadoPago.NombreDelCliente);

        using var lectura = await cliente.GetAsync("v1/payments/search?external_reference=x");
        using var cobro = await cliente.PostAsync("v1/orders", new StringContent("{}", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, lectura.StatusCode);
        Assert.Equal(2, falso.Recibidas.Count(r => r.Metodo == HttpMethod.Get));
        Assert.Equal(1, falso.Recibidas.Count(r => r.Metodo == HttpMethod.Post));
    }

    // ---------- Apoyos ----------

    private sealed class Falso : HttpMessageHandler
    {
        private readonly List<(HttpMethod Metodo, string Fragmento, Func<HttpResponseMessage> Respuesta)> _reglas = [];

        public List<Recibida> Recibidas { get; } = [];

        public Falso Cuando(HttpMethod metodo, string fragmento, HttpStatusCode estado, string cuerpo)
        {
            _reglas.Add((metodo, fragmento, () => new HttpResponseMessage(estado) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") }));
            return this;
        }

        /// <summary>Respuestas sucesivas a la misma ruta (la última se repite): la búsqueda de órdenes que tarda en indexar.</summary>
        public Falso CuandoEnSecuencia(HttpMethod metodo, string fragmento, params (HttpStatusCode Estado, string Cuerpo)[] respuestas)
        {
            var llamadas = 0;
            _reglas.Add((metodo, fragmento, () =>
            {
                var (estado, cuerpo) = respuestas[Math.Min(llamadas++, respuestas.Length - 1)];
                return new HttpResponseMessage(estado) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") };
            }));
            return this;
        }

        public Falso Falla(HttpMethod metodo, string fragmento, Exception excepcion)
        {
            _reglas.Add((metodo, fragmento, () => throw excepcion));
            return this;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var cuerpo = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var ruta = request.RequestUri!.PathAndQuery;
            lock (Recibidas)
            {
                Recibidas.Add(new Recibida(request.Method, ruta, request.Headers.Authorization?.ToString(), request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase), cuerpo));
            }

            var regla = _reglas.FirstOrDefault(r => r.Metodo == request.Method && ruta.Contains(r.Fragmento, StringComparison.Ordinal));
            return regla.Respuesta is null ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{}") } : regla.Respuesta();
        }
    }

    private sealed record Recibida(HttpMethod Metodo, string Ruta, string? Autorizacion, IReadOnlyDictionary<string, string> Cabeceras, string? Cuerpo)
    {
        public JsonDocument? Json => string.IsNullOrWhiteSpace(Cuerpo) ? null : JsonDocument.Parse(Cuerpo);
    }
}
