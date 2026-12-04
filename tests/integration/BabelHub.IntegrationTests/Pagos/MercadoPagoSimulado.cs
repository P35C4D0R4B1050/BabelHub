using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace BabelHub.IntegrationTests.Pagos;

/// <summary>
/// Un Mercado Pago simulado <b>con estado</b> sobre HTTP (T59): recuerda las órdenes y los reembolsos que crea, con la forma de las respuestas que observó la spike del 2026-12-02 (importes en texto con dos decimales, el rechazo como HTTP 402 con la orden en <c>data</c>,
/// la búsqueda de pagos por <c>external_reference</c>, el reembolso total sin cuerpo y el parcial con la transacción) y la idempotencia de <c>X-Idempotency-Key</c>: repetir la clave devuelve la misma respuesta sin crear otra orden ni otro reembolso. El token del medio
/// de pago elige el escenario, como las tarjetas de prueba (titular APRO, FUND...). Solo sirve para ejercitar el adaptador y el flujo de Pagos sin Mercado Pago real: no demuestra nada sobre la API verdadera (eso lo mira <see cref="MercadoPagoRealTests"/>).
/// </summary>
internal sealed class MercadoPagoSimulado : HttpMessageHandler
{
    public const string Aprobado = "tkn_" + "test_" + "aprobado";
    public const string FondosInsuficientes = "tkn_" + "test_" + "fondos";

    /// <summary>La orden queda <c>action_required</c> (por ejemplo, una autenticación del banco sin resolver): no se acredita ni se rechaza, decide la consulta.</summary>
    public const string AccionRequerida = "tkn_" + "test_" + "accionrequerida";

    /// <summary>La orden se crea y se acredita pero la respuesta no llega (tiempo agotado): el sistema no sabe que se cobró hasta consultar.</summary>
    public const string RespuestaPerdida = "tkn_" + "test_" + "perdida";

    /// <summary>La red cae antes de llegar a Mercado Pago: no se crea nada.</summary>
    public const string RedCaida = "tkn_" + "test_" + "redcaida";

    /// <summary>Mercado Pago responde 500 sin crear nada.</summary>
    public const string ErrorDelServidor = "tkn_" + "test_" + "error500";

    /// <summary>Acredita un sol más que el pedido.</summary>
    public const string OtroImporte = "tkn_" + "test_" + "otroimporte";

    private readonly Lock _candado = new();
    private readonly List<Orden> _ordenes = [];
    private readonly Dictionary<string, (HttpStatusCode Estado, string Cuerpo)> _respuestasPorClave = [];
    private readonly List<(HttpMethod Metodo, string Ruta)> _registro = [];
    private readonly List<CobroRecibido> _cobros = [];
    private int _secuencia;
    private int _reembolsos;

    /// <summary>Los reembolsos que se crean y no responden (el proceso no se entera).</summary>
    public bool PerderLaRespuestaDeLosReembolsos { get; set; }

    /// <summary>Mercado Pago rechaza todo reembolso (422), como podría hacerlo con un pago de Yape.</summary>
    public bool RechazarReembolsos { get; set; }

    /// <summary>Las órdenes acreditadas (las rechazadas y las pendientes no cuentan: ahí no hay cobro).</summary>
    public int OrdenesAcreditadas
    {
        get
        {
            lock (_candado)
            {
                return _ordenes.Count(o => o.Estado == "processed");
            }
        }
    }

    /// <summary>Los reembolsos que Mercado Pago llegó a crear.</summary>
    public int ReembolsosCreados
    {
        get
        {
            lock (_candado)
            {
                return _reembolsos;
            }
        }
    }

    /// <summary>Los <c>POST /v1/orders</c> que llegaron (con o sin efecto).</summary>
    public int CobrosPedidos => Contar(HttpMethod.Post, r => r == "v1/orders");

    /// <summary>Las búsquedas por <c>external_reference</c> que llegaron.</summary>
    public int ConsultasPorReferencia => Contar(HttpMethod.Get, r => r == "v1/payments/search");

    /// <summary>Los <c>POST /v1/orders/{id}/refund</c> que llegaron (con o sin efecto).</summary>
    public int ReembolsosPedidos => Contar(HttpMethod.Post, r => r.EndsWith("/refund", StringComparison.Ordinal));

    /// <summary>Lo que el adaptador envió en cada cobro (sin el token del medio ni el documento: solo si estaban y qué método de pago se indicó).</summary>
    public IReadOnlyList<CobroRecibido> Cobros
    {
        get
        {
            lock (_candado)
            {
                return [.. _cobros];
            }
        }
    }

    private int Contar(HttpMethod metodo, Func<string, bool> ruta)
    {
        lock (_candado)
        {
            return _registro.Count(r => r.Metodo == metodo && ruta(r.Ruta));
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var cuerpo = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var ruta = request.RequestUri!.AbsolutePath.TrimStart('/');
        var consulta = System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query);
        var clave = request.Headers.TryGetValues("X-Idempotency-Key", out var valores) ? valores.FirstOrDefault() : null;
        lock (_candado)
        {
            _registro.Add((request.Method, ruta));
            if (request.Headers.Authorization is not { Scheme: "Bearer", Parameter: { Length: > 10 } })
            {
                return Json(HttpStatusCode.Unauthorized, """{"message":"Invalid access token","status":401}""");
            }

            if (request.Method == HttpMethod.Post && ruta == "v1/orders")
            {
                return ConIdempotencia(clave, () => CrearOrden(JsonDocument.Parse(cuerpo!).RootElement, clave!));
            }

            if (request.Method == HttpMethod.Get && ruta == "v1/payments/search")
            {
                return Buscar(consulta["external_reference"]);
            }

            if (request.Method == HttpMethod.Get && ruta.StartsWith("v1/orders/", StringComparison.Ordinal) && !ruta.EndsWith("/refund", StringComparison.Ordinal))
            {
                var orden = _ordenes.FirstOrDefault(o => o.Id == ruta["v1/orders/".Length..]);
                return orden is null ? Json(HttpStatusCode.NotFound, """{"errors":[{"code":"order_not_found","message":"Order not found"}]}""") : Json(HttpStatusCode.OK, orden.Json());
            }

            if (request.Method == HttpMethod.Post && ruta.StartsWith("v1/orders/", StringComparison.Ordinal) && ruta.EndsWith("/refund", StringComparison.Ordinal))
            {
                var id = ruta["v1/orders/".Length..^"/refund".Length];
                return ConIdempotencia(clave, () => Reembolsar(id, string.IsNullOrWhiteSpace(cuerpo) ? null : JsonDocument.Parse(cuerpo).RootElement));
            }
        }

        return Json(HttpStatusCode.NotFound, """{"message":"Resource not found","status":404}""");
    }

    /// <summary>Sin la cabecera la API rechaza la solicitud; con una clave ya vista devuelve la misma respuesta y no repite el efecto.</summary>
    private HttpResponseMessage ConIdempotencia(string? clave, Func<(HttpStatusCode Estado, string Cuerpo, bool Perder)> crear)
    {
        if (string.IsNullOrWhiteSpace(clave))
        {
            return Json(HttpStatusCode.BadRequest, """{"errors":[{"code":"idempotency_key_required","message":"X-Idempotency-Key header is required"}]}""");
        }

        if (_respuestasPorClave.TryGetValue(clave, out var guardada))
        {
            return Json(guardada.Estado, guardada.Cuerpo);
        }

        var (estado, cuerpo, perder) = crear();
        if (estado is HttpStatusCode.OK or HttpStatusCode.Created or HttpStatusCode.PaymentRequired)
        {
            _respuestasPorClave[clave] = (estado, cuerpo);
        }

        if (perder)
        {
            throw new TaskCanceledException("Tiempo agotado.");
        }

        return Json(estado, cuerpo);
    }

    private (HttpStatusCode Estado, string Cuerpo, bool Perder) CrearOrden(JsonElement pedido, string clave)
    {
        var pago = pedido.GetProperty("transactions").GetProperty("payments")[0];
        var medio = pago.GetProperty("payment_method");
        var token = medio.GetProperty("token").GetString()!;
        var referencia = pedido.GetProperty("external_reference").GetString()!;
        var total = decimal.Parse(pedido.GetProperty("total_amount").GetString()!, CultureInfo.InvariantCulture);
        var payer = pedido.GetProperty("payer");
        _cobros.Add(new CobroRecibido(
            referencia,
            clave,
            medio.GetProperty("id").GetString()!,
            medio.GetProperty("type").GetString()!,
            payer.TryGetProperty("email", out var correo) && !string.IsNullOrWhiteSpace(correo.GetString()),
            payer.TryGetProperty("identification", out _),
            payer.TryGetProperty("phone", out _)));
        if (token == RedCaida)
        {
            throw new HttpRequestException("La red cayó.");
        }

        if (token == ErrorDelServidor)
        {
            return (HttpStatusCode.InternalServerError, """{"message":"Internal server error","status":500}""", false);
        }

        if (pedido.GetProperty("type").GetString() != "online" || pedido.GetProperty("processing_mode").GetString() != "automatic" || medio.GetProperty("id").GetString() is not { Length: > 0 })
        {
            return (HttpStatusCode.BadRequest, """{"errors":[{"code":"invalid_params","message":"Invalid order"}]}""", false);
        }

        var orden = new Orden($"ORDSIM{(++_secuencia).ToString("D26", CultureInfo.InvariantCulture)}", $"PAYSIM{_secuencia.ToString("D22", CultureInfo.InvariantCulture)}", 191739175000 + _secuencia, referencia, total);
        _ordenes.Add(orden);
        if (token == FondosInsuficientes)
        {
            orden.Rechazar("insufficient_amount");
            return (HttpStatusCode.PaymentRequired, "{\"errors\":[{\"code\":\"failed\",\"message\":\"The following transactions failed\",\"details\":[\"" + orden.IdDelPago + ": insufficient_amount\"]}],\"data\":" + orden.Json() + "}", false);
        }

        if (token == AccionRequerida)
        {
            orden.QuedaPendiente();
            return (HttpStatusCode.Created, orden.Json(), false);
        }

        orden.Acreditar(token == OtroImporte ? total + 1m : total);
        return (HttpStatusCode.Created, orden.Json(), token == RespuestaPerdida);
    }

    private HttpResponseMessage Buscar(string? referencia)
    {
        var pagos = _ordenes.Where(o => o.Referencia == referencia).Reverse().Select(o => o.JsonDelPago());
        return Json(HttpStatusCode.OK, "{\"paging\":{\"total\":" + pagos.Count().ToString(CultureInfo.InvariantCulture) + "},\"results\":[" + string.Join(",", pagos) + "]}");
    }

    private (HttpStatusCode Estado, string Cuerpo, bool Perder) Reembolsar(string idDeLaOrden, JsonElement? cuerpo)
    {
        var orden = _ordenes.FirstOrDefault(o => o.Id == idDeLaOrden);
        if (orden is null)
        {
            return (HttpStatusCode.NotFound, """{"errors":[{"code":"order_not_found","message":"Order not found"}]}""", false);
        }

        decimal monto;
        if (cuerpo is { ValueKind: JsonValueKind.Object } objeto && objeto.TryGetProperty("transactions", out var transacciones))
        {
            var transaccion = transacciones[0];
            monto = decimal.Parse(transaccion.GetProperty("amount").GetString()!, CultureInfo.InvariantCulture);
            if (transaccion.GetProperty("id").GetString() != orden.IdDelPago)
            {
                return (HttpStatusCode.BadRequest, """{"errors":[{"code":"invalid_transaction","message":"Transaction not found in the order"}]}""", false);
            }
        }
        else
        {
            monto = orden.Pagado - orden.Reembolsado;
        }

        if (RechazarReembolsos || orden.Estado != "processed" || monto <= 0m || orden.Reembolsado + monto > orden.Pagado)
        {
            return (HttpStatusCode.UnprocessableEntity, """{"errors":[{"code":"refund_not_allowed","message":"The refund cannot be processed"}]}""", false);
        }

        orden.Reembolsado += monto;
        _reembolsos++;
        var total = orden.Reembolsado == orden.Pagado;
        return (HttpStatusCode.Created, "{\"id\":\"" + orden.Id + "\",\"status\":\"" + (total ? "refunded" : "processed") + "\",\"status_detail\":\"" + (total ? "refunded" : "partially_refunded") + "\"}", PerderLaRespuestaDeLosReembolsos);
    }

    private static HttpResponseMessage Json(HttpStatusCode estado, string cuerpo) => new(estado) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") };

    /// <summary>Lo que llegó en un <c>POST /v1/orders</c>: sin el token del medio ni el documento ni el celular, solo si venían.</summary>
    internal sealed record CobroRecibido(string ReferenciaPropia, string ClaveDeIdempotencia, string MetodoDePago, string TipoDeMedio, bool ConCorreo, bool ConDocumento, bool ConCelular);

    private sealed class Orden(string id, string idDelPago, long numeroDelPago, string referencia, decimal total)
    {
        public string Id { get; } = id;

        public string IdDelPago { get; } = idDelPago;

        public long NumeroDelPago { get; } = numeroDelPago;

        public string Referencia { get; } = referencia;

        public decimal Total { get; } = total;

        public decimal Pagado { get; private set; }

        public decimal Reembolsado { get; set; }

        public string Estado { get; private set; } = "processed";

        private string Detalle { get; set; } = "accredited";

        public void Acreditar(decimal pagado) => Pagado = pagado;

        public void Rechazar(string motivo)
        {
            Estado = "failed";
            Detalle = motivo;
        }

        public void QuedaPendiente()
        {
            Estado = "action_required";
            Detalle = "waiting_payment";
        }

        private static string Monto(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);

        private bool Devuelta => Estado == "processed" && Reembolsado > 0m && Reembolsado == Pagado;

        public string Json() =>
            $$$"""
            {"id":"{{{Id}}}","type":"online","processing_mode":"automatic","external_reference":"{{{Referencia}}}","total_amount":"{{{Monto(Total)}}}","total_paid_amount":"{{{Monto(Pagado)}}}","country_code":"PER","status":"{{{(Devuelta ? "refunded" : Estado)}}}","status_detail":"{{{(Devuelta ? "refunded" : Detalle)}}}","currency":"PEN","transactions":{"payments":[{"id":"{{{IdDelPago}}}","amount":"{{{Monto(Total)}}}","paid_amount":"{{{Monto(Pagado)}}}","status":"{{{Estado}}}","status_detail":"{{{Detalle}}}"}]}}
            """;

        /// <summary>El pago como lo devuelve <c>/v1/payments/search</c>: el importe es un número y la orden va anidada.</summary>
        public string JsonDelPago()
        {
            var (estado, detalle) = Estado switch
            {
                "processed" when Devuelta => ("refunded", "refunded"),
                "processed" => ("approved", "accredited"),
                "failed" => ("rejected", "cc_rejected_" + Detalle),
                _ => ("pending", "pending_waiting_payment"),
            };
            var importe = (Estado == "processed" ? Pagado : Total).ToString("0.##", CultureInfo.InvariantCulture);
            return $$$"""{"id":{{{NumeroDelPago.ToString(CultureInfo.InvariantCulture)}}},"status":"{{{estado}}}","status_detail":"{{{detalle}}}","transaction_amount":{{{importe}}},"currency_id":"PEN","external_reference":"{{{Referencia}}}","order":{"id":"{{{Id}}}"}}""";
        }
    }
}
