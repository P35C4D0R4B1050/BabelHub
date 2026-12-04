using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pagos;
using BabelHub.Ecommerce.Infrastructure.Pagos;
using Xunit.Abstractions;
using MedioDelDominio = BabelHub.Ecommerce.Domain.Pagos.MedioDePago;

namespace BabelHub.IntegrationTests.Pagos;

/// <summary>
/// Se omite salvo que la persona responsable haya puesto en su equipo las credenciales de <b>prueba</b> de Mercado Pago (usuario de prueba de Perú): <c>BABELHUB_MP_PUBLIC_KEY_TEST</c> y <c>BABELHUB_MP_ACCESS_TOKEN_TEST</c>. Nunca se corre sola ni con credenciales de producción.
/// Los prefijos no distinguen ambientes (las de prueba de Perú también empiezan con <c>APP_USR-</c>, D30): por eso las pruebas que cobran comprueban antes con <c>GET /users/me</c> que la cuenta es de prueba.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class HechoConCredencialesDePruebaDeMercadoPagoAttribute : FactAttribute
{
    public const string VariableLlavePublica = "BABELHUB_MP_PUBLIC_KEY_TEST";
    public const string VariableTokenDeAcceso = "BABELHUB_MP_ACCESS_TOKEN_TEST";

    public HechoConCredencialesDePruebaDeMercadoPagoAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(VariableLlavePublica)) || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(VariableTokenDeAcceso)))
        {
            Skip = $"Sandbox de Mercado Pago: define {VariableLlavePublica} y {VariableTokenDeAcceso} con las credenciales de prueba de Perú (nunca las de producción).";
        }
    }
}

/// <summary>
/// <b>Pruebas de humo contra la sandbox real de Mercado Pago</b> (no corren solas: se omiten sin las credenciales de prueba). Ejercitan <see cref="MercadoPagoPasarelaDePago"/> contra la API verdadera y <b>escriben en la salida lo que observaron</b> (estados, si el
/// reembolso total y el parcial se aplican, la clave de idempotencia) para pegarlo en <c>progress/log/</c> sin credenciales ni tokens; con ellas se cierran los supuestos S5 y S6 de la spec. Ninguna credencial, token, número de tarjeta ni documento llega a la salida ni al repositorio.
/// Los tokens se piden directo a la API (sin el SDK del navegador): la tarjeta con <c>POST /v1/card_tokens</c> y Yape con <c>POST /platforms/pci/yape/v1/payment</c>, que son las llamadas que hace el SDK; si la sandbox no las aceptara así, esas dos pruebas fallan con un mensaje claro
/// y el cobro con tarjeta y el de Yape se hacen a mano con el Brick (revisión manual). El titular <c>APRO</c> y el celular <c>111111111</c> (OTP <c>123456</c>) son los datos de prueba que publica Mercado Pago.
/// </summary>
public sealed class MercadoPagoRealTests(ITestOutputHelper salida)
{
    private static readonly Uri Api = new(OpcionesDeMercadoPago.UrlDeLaApi);

    private static readonly HttpClient Cliente = new() { BaseAddress = Api, Timeout = TimeSpan.FromSeconds(20) };

    private static string LlavePublica => Environment.GetEnvironmentVariable(HechoConCredencialesDePruebaDeMercadoPagoAttribute.VariableLlavePublica)!;

    private static string TokenDeAcceso => Environment.GetEnvironmentVariable(HechoConCredencialesDePruebaDeMercadoPagoAttribute.VariableTokenDeAcceso)!;

    private static MercadoPagoPasarelaDePago Pasarela() =>
        new(new HttpClient { BaseAddress = Api, Timeout = TimeSpan.FromSeconds(20) }, new OpcionesDeMercadoPago(new ValorSecreto(TokenDeAcceso)));

    private static SolicitudDeCobroEnPasarela Solicitud(string token, MedioDelDominio medio, decimal importe = 10m) =>
        new(
            Guid.NewGuid(),
            Importe.De(importe),
            medio,
            TokenDelMedioDePago.Crear(token),
            "revision@testuser.com",
            medio == MedioDelDominio.Tarjeta ? DocumentoDelPagador.Crear("12345678") : null,
            medio == MedioDelDominio.Yape ? CelularDeYape.Crear("111111111") : null,
            medio == MedioDelDominio.Yape ? "yape" : "visa");

    private static HttpRequestMessage Pedido(HttpMethod metodo, string ruta, string? cuerpo = null, Guid? clave = null)
    {
        var pedido = new HttpRequestMessage(metodo, ruta);
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TokenDeAcceso);
        if (clave is { } c)
        {
            pedido.Headers.TryAddWithoutValidation("X-Idempotency-Key", c.ToString("D"));
        }

        if (cuerpo is not null)
        {
            pedido.Content = new StringContent(cuerpo, Encoding.UTF8, "application/json");
        }

        return pedido;
    }

    /// <summary>Antes de cobrar nada se comprueba que la cuenta es de prueba (los prefijos no lo distinguen): un usuario de prueba de Mercado Pago tiene un <c>nickname</c> que empieza con <c>TEST</c>. Si no se puede confirmar, la prueba falla sin cobrar.</summary>
    private static async Task ExigirCuentaDePrueba()
    {
        using var respuesta = await Cliente.SendAsync(Pedido(HttpMethod.Get, "users/me"));
        Assert.True(respuesta.IsSuccessStatusCode, $"No se pudo comprobar la cuenta ({(int)respuesta.StatusCode}): no se cobra nada.");
        using var cuerpo = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var apodo = cuerpo.RootElement.TryGetProperty("nickname", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
        Assert.True(apodo?.StartsWith("TEST", StringComparison.OrdinalIgnoreCase) == true, "La cuenta no parece un usuario de prueba de Mercado Pago: no se cobra nada.");
    }

    private static async Task<string> TokenDeTarjeta()
    {
        // El número, el vencimiento y el titular son los de prueba que publica Mercado Pago (Visa de Perú, APRO = aprobado).
        var cuerpo = JsonSerializer.Serialize(new
        {
            card_number = "4009" + "1753" + "3280" + "6176",
            security_code = "123",
            expiration_month = 11,
            expiration_year = 2030,
            cardholder = new { name = "APRO", identification = new { type = "DNI", number = "12345678" } },
        });
        using var respuesta = await Cliente.PostAsync($"v1/card_tokens?public_key={Uri.EscapeDataString(LlavePublica)}", new StringContent(cuerpo, Encoding.UTF8, "application/json"));
        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.IsSuccessStatusCode, $"El token de tarjeta no se creó por la API ({(int)respuesta.StatusCode}): el cobro con tarjeta se hace a mano con el Brick.");
        return JsonDocument.Parse(texto).RootElement.GetProperty("id").GetString()!;
    }

    private static async Task<string> TokenDeYape()
    {
        var cuerpo = JsonSerializer.Serialize(new { phoneNumber = "111111111", otp = "123456", requestId = Guid.NewGuid().ToString("D") });
        using var respuesta = await Cliente.PostAsync($"platforms/pci/yape/v1/payment?public_key={Uri.EscapeDataString(LlavePublica)}", new StringContent(cuerpo, Encoding.UTF8, "application/json"));
        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.IsSuccessStatusCode, $"El token de Yape no se creó por la API ({(int)respuesta.StatusCode}): el cobro con Yape se hace a mano con el Brick.");
        return JsonDocument.Parse(texto).RootElement.GetProperty("id").GetString()!;
    }

    /// <summary>
    /// Como hace el sistema ante un «sin respuesta» del reembolso: se repite con la MISMA clave tras una espera. En la sandbox el 422 «Post processing rejected» / el 409 `post_processing_operation_pending` son transitorios justo tras el cobro y el 429 aparece al encadenar muchas llamadas seguidas.
    /// </summary>
    private async Task<ResultadoDeReembolsoEnPasarela> ReembolsarConReintentos(MercadoPagoPasarelaDePago pasarela, Guid marca, string referencia, Importe monto, string que)
    {
        var resultado = await pasarela.Reembolsar(marca, referencia, monto);
        for (var intento = 1; intento <= 4 && resultado.Tipo == TipoDeResultadoDeReembolsoEnPasarela.SinRespuesta; intento++)
        {
            salida.WriteLine($"Reembolsar {que}, intento {intento}: {resultado.Tipo} [{resultado.Diagnostico}]; se repite con la misma clave");
            await Task.Delay(TimeSpan.FromSeconds(3 * intento));
            resultado = await pasarela.Reembolsar(marca, referencia, monto);
        }

        return resultado;
    }

    // ---------- Lo que no cobra nada ----------

    [HechoConCredencialesDePruebaDeMercadoPago]
    public async Task Consultar_una_referencia_que_no_existe_no_concluye_nada()
    {
        var consulta = await Pasarela().ConsultarEstado(Guid.NewGuid());

        salida.WriteLine($"ConsultarEstado de una referencia inexistente: {consulta.Tipo}");
        Assert.Equal(TipoDeResultadoDeCobro.SinRespuesta, consulta.Tipo);
    }

    [HechoConCredencialesDePruebaDeMercadoPago]
    public async Task Reembolsar_una_orden_que_no_existe_no_se_aplica()
    {
        const string ordenInexistente = "ORDTST00000000000000000000000000";
        using var cruda = await Cliente.SendAsync(Pedido(HttpMethod.Post, $"v1/orders/{ordenInexistente}/refund", "{}", Guid.NewGuid()));
        salida.WriteLine($"POST /v1/orders/{{id}}/refund de una orden inexistente: HTTP {(int)cruda.StatusCode}");
        Assert.InRange((int)cruda.StatusCode, 400, 499);

        var resultado = await Pasarela().Reembolsar(Guid.NewGuid(), ordenInexistente, Importe.De(10m));

        salida.WriteLine($"Reembolsar (adaptador) de una orden inexistente: {resultado.Tipo}");
        Assert.NotEqual(TipoDeResultadoDeReembolsoEnPasarela.Aplicado, resultado.Tipo);
    }

    [HechoConCredencialesDePruebaDeMercadoPago]
    public async Task Repetir_la_clave_de_idempotencia_en_POST_orders_con_un_cuerpo_invalido_da_la_misma_respuesta()
    {
        var clave = Guid.NewGuid();
        using var primera = await Cliente.SendAsync(Pedido(HttpMethod.Post, "v1/orders", "{}", clave));
        var textoPrimera = await primera.Content.ReadAsStringAsync();
        using var segunda = await Cliente.SendAsync(Pedido(HttpMethod.Post, "v1/orders", "{}", clave));
        var textoSegunda = await segunda.Content.ReadAsStringAsync();

        salida.WriteLine($"Idempotencia con cuerpo inválido: primera HTTP {(int)primera.StatusCode}, segunda HTTP {(int)segunda.StatusCode}, mismo cuerpo: {textoPrimera == textoSegunda}");
        Assert.Equal(primera.StatusCode, segunda.StatusCode);
        Assert.InRange((int)primera.StatusCode, 400, 499);
    }

    // ---------- Lo que cobra S/ 10 de prueba (solo con un usuario de prueba) ----------

    [HechoConCredencialesDePruebaDeMercadoPago]
    public async Task Tarjeta_aprobada_se_consulta_por_la_referencia_propia_y_se_reembolsa_en_total()
    {
        await ExigirCuentaDePrueba();
        var pasarela = Pasarela();
        var solicitud = Solicitud(await TokenDeTarjeta(), MedioDelDominio.Tarjeta);
        var inicio = DateTimeOffset.UtcNow;

        var cobro = await pasarela.Cobrar(solicitud);
        salida.WriteLine($"Cobrar S/ 10 (tarjeta APRO): {cobro.Tipo}");
        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, cobro.Tipo);
        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, cobro.Validar(IntentoDeCobro.Iniciar(solicitud.ReferenciaOpaca, Guid.NewGuid(), MedioDelDominio.Tarjeta, solicitud.Importe, inicio)).Tipo);

        var consulta = await pasarela.ConsultarEstado(solicitud.ReferenciaOpaca);
        salida.WriteLine($"ConsultarEstado por external_reference: {consulta.Tipo} (misma orden: {consulta.ReferenciaDePasarela == cobro.ReferenciaDePasarela})");
        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, consulta.Tipo);
        Assert.Equal(cobro.ReferenciaDePasarela, consulta.ReferenciaDePasarela);

        var reembolso = await ReembolsarConReintentos(pasarela, Guid.NewGuid(), cobro.ReferenciaDePasarela!, Importe.De(10m), "total S/ 10");
        salida.WriteLine($"Reembolsar total S/ 10 (S6): {reembolso.Tipo} [{reembolso.Diagnostico}]");
        Assert.Equal(TipoDeResultadoDeReembolsoEnPasarela.Aplicado, reembolso.Tipo);
    }

    [HechoConCredencialesDePruebaDeMercadoPago]
    public async Task Un_reembolso_parcial_se_aplica_y_repetirlo_con_la_misma_marca_no_reembolsa_dos_veces()
    {
        await ExigirCuentaDePrueba();
        var pasarela = Pasarela();
        var solicitud = Solicitud(await TokenDeTarjeta(), MedioDelDominio.Tarjeta);
        var cobro = await pasarela.Cobrar(solicitud);
        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, cobro.Tipo);

        var marca = Guid.NewGuid();
        var parcial = await ReembolsarConReintentos(pasarela, marca, cobro.ReferenciaDePasarela!, Importe.De(4m), "parcial S/ 4");
        salida.WriteLine($"Reembolsar parcial S/ 4 (S6): {parcial.Tipo} [{parcial.Diagnostico}]");
        Assert.Equal(TipoDeResultadoDeReembolsoEnPasarela.Aplicado, parcial.Tipo);

        var repetido = await ReembolsarConReintentos(pasarela, marca, cobro.ReferenciaDePasarela!, Importe.De(4m), "repetido S/ 4");
        salida.WriteLine($"Repetir el mismo reembolso con la misma marca (S5): {repetido.Tipo} [{repetido.Diagnostico}]");
        Assert.Equal(TipoDeResultadoDeReembolsoEnPasarela.Aplicado, repetido.Tipo);

        var resto = await ReembolsarConReintentos(pasarela, Guid.NewGuid(), cobro.ReferenciaDePasarela!, Importe.De(6m), "resto S/ 6");
        salida.WriteLine($"Reembolsar el resto S/ 6: {resto.Tipo} [{resto.Diagnostico}]");
        Assert.Equal(TipoDeResultadoDeReembolsoEnPasarela.Aplicado, resto.Tipo);

        var demas = await ReembolsarConReintentos(pasarela, Guid.NewGuid(), cobro.ReferenciaDePasarela!, Importe.De(1m), "de más S/ 1");
        salida.WriteLine($"Reembolsar de más (la orden ya está devuelta): {demas.Tipo} [{demas.Diagnostico}]");
        Assert.NotEqual(TipoDeResultadoDeReembolsoEnPasarela.Aplicado, demas.Tipo);
    }

    [HechoConCredencialesDePruebaDeMercadoPago]
    public async Task Yape_de_prueba_se_cobra_y_se_consulta_por_la_referencia_propia()
    {
        await ExigirCuentaDePrueba();
        var pasarela = Pasarela();
        var solicitud = Solicitud(await TokenDeYape(), MedioDelDominio.Yape);

        var cobro = await pasarela.Cobrar(solicitud);
        salida.WriteLine($"Cobrar S/ 10 (Yape de prueba 111111111): {cobro.Tipo} / {cobro.Motivo}");
        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, cobro.Tipo);
        var consulta = await pasarela.ConsultarEstado(solicitud.ReferenciaOpaca);
        salida.WriteLine($"ConsultarEstado (Yape): {consulta.Tipo}");
        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, consulta.Tipo);

        // Lo que no se sabe: no se afirma nada, solo se registra el resultado para decidir con datos.
        var reembolso = await pasarela.Reembolsar(Guid.NewGuid(), cobro.ReferenciaDePasarela!, Importe.De(10m));
        salida.WriteLine($"OBSERVACIÓN — reembolso de un pago con Yape por la API: {reembolso.Tipo} [{reembolso.Diagnostico}]");
    }

    [HechoConCredencialesDePruebaDeMercadoPago]
    public async Task Cobrar_dos_veces_con_la_misma_clave_devuelve_la_misma_orden_y_no_cobra_dos_veces()
    {
        await ExigirCuentaDePrueba();
        var pasarela = Pasarela();
        var solicitud = Solicitud(await TokenDeTarjeta(), MedioDelDominio.Tarjeta);

        var primero = await pasarela.Cobrar(solicitud);
        var segundo = await pasarela.Cobrar(solicitud);

        salida.WriteLine($"Cobrar con la misma clave dos veces (S5): {primero.Tipo} y {segundo.Tipo}; misma orden: {primero.ReferenciaDePasarela == segundo.ReferenciaDePasarela}");
        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, primero.Tipo);
        Assert.Equal(TipoDeResultadoDeCobro.Aprobado, segundo.Tipo);
        Assert.Equal(primero.ReferenciaDePasarela, segundo.ReferenciaDePasarela);

        // Lo que Cobrar devolvió es lo que devuelve la consulta (la orden, no la referencia del pago) y ese cobro se puede reembolsar.
        var consulta = await pasarela.ConsultarEstado(solicitud.ReferenciaOpaca, iniciadoEn: DateTimeOffset.UtcNow.AddMinutes(-5));
        salida.WriteLine($"ConsultarEstado devuelve la orden del cobro: {consulta.ReferenciaDePasarela == primero.ReferenciaDePasarela}");
        Assert.Equal(primero.ReferenciaDePasarela, consulta.ReferenciaDePasarela);
    }

    [HechoConCredencialesDePruebaDeMercadoPago]
    public async Task Un_par_de_credenciales_cruzado_no_cobra_nada()
    {
        // La llave pública puesta como Access Token: la lectura de la cuenta falla y, con el ambiente «pruebas», el cobro se cierra sin llamar a Orders (PAG-62, AC-PAG-62).
        var cruzada = new MercadoPagoPasarelaDePago(new HttpClient { BaseAddress = Api, Timeout = TimeSpan.FromSeconds(20) }, new OpcionesDeMercadoPago(new ValorSecreto(LlavePublica), "pruebas"));
        using var cruda = await Cliente.SendAsync(new HttpRequestMessage(HttpMethod.Get, "users/me") { Headers = { Authorization = new AuthenticationHeaderValue("Bearer", LlavePublica) } });
        salida.WriteLine($"GET /users/me con la llave pública como Access Token: HTTP {(int)cruda.StatusCode}");

        var resultado = await cruzada.Cobrar(Solicitud("tkn_" + "cruzado", MedioDelDominio.Tarjeta));

        salida.WriteLine($"Cobrar con el par cruzado: {resultado.Tipo}");
        Assert.NotEqual(TipoDeResultadoDeCobro.Aprobado, resultado.Tipo);
        Assert.InRange((int)cruda.StatusCode, 400, 499);
    }
}
