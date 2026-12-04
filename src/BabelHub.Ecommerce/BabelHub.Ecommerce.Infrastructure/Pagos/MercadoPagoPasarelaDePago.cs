using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pagos;
using Microsoft.Extensions.Logging;
using MedioDelDominio = BabelHub.Ecommerce.Domain.Pagos.MedioDePago;

namespace BabelHub.Ecommerce.Infrastructure.Pagos;

/// <summary>
/// Lo que el adaptador de Mercado Pago necesita para hablar con la API (T59): el Access Token (solo de la configuración del entorno, PAG-12 y PAG-62) con su texto siempre redactado. La dirección base es la misma para pruebas y producción
/// (<see cref="UrlDeLaApi"/>): el ambiente lo decide la credencial (D30).
/// </summary>
internal sealed record OpcionesDeMercadoPago(ValorSecreto TokenDeAcceso, string? AmbienteDeclarado = null, TimeSpan? EsperaEntreBusquedas = null)
{
    /// <summary>La búsqueda de órdenes tarda en indexar un cobro recién hecho (sandbox real: vacía a los 0,2 s y con la orden a los 1,3 s): cuánto se espera entre los intentos de hallarla.</summary>
    public TimeSpan EsperaDeLaBusqueda => EsperaEntreBusquedas ?? TimeSpan.FromSeconds(1);

    /// <summary>Cuántas veces se vuelve a buscar la orden (tras el primer intento) antes de conservar la referencia del pago.</summary>
    public const int ReintentosDeLaBusqueda = 3;

    public const string UrlDeLaApi = "https://api.mercadopago.com/";

    /// <summary>Nombre del cliente HTTP con la resiliencia (plazo, circuito y reintento solo de lecturas).</summary>
    public const string NombreDelCliente = "mercadopago";

    /// <summary>Cuánto se espera a Mercado Pago en cada llamada: el plazo de SEG-14 y PAG-07.</summary>
    public static readonly TimeSpan PlazoPorLlamada = TimeSpan.FromSeconds(10);

    public override string ToString() => "OpcionesDeMercadoPago { TokenDeAcceso = [redactado] }";
}

/// <summary>
/// La pasarela real, Mercado Pago (T59; D28, D31): una capa anticorrupción sobre la API de Orders que traduce a los tipos propios y nunca deja pasar su texto. El cobro es <c>POST /v1/orders</c> en modo automático con el <c>intentoId</c> como
/// <c>X-Idempotency-Key</c> y como <c>external_reference</c>. <b>Un rechazo llega como HTTP <c>402</c> con la orden en <c>data</c></b> y el motivo en <c>errors[0].details</c> (spike del 2026-12-02): es definitivo y no «sin respuesta». Lo pendiente
/// (<c>processing</c>, <c>action_required</c>), un estado no previsto, un error del servicio, un conflicto, un tiempo agotado, un circuito abierto o un cuerpo ilegible son «sin respuesta»: decide la consulta, que busca por la referencia propia
/// (<c>GET /v1/payments/search?external_reference=</c>, D31). Un importe, una moneda o una referencia que no coinciden se devuelven tal cual para que <see cref="ResultadoDeCobro.Validar"/> los trate como dudosos (PAG-58). Solo viajan el importe, la moneda
/// de la orden, el correo de la cuenta, el documento y, en Yape, el celular (PAG-30); ni nombre ni dirección. Ni el token de acceso, ni el token del medio, ni el correo, ni el documento, ni el celular ni el cuerpo de una respuesta llegan a un registro.
/// El reembolso (S6, a validar en integración) y la consulta de reembolsos del cargo siguen la misma prudencia: <see cref="Reembolsar"/> no se reintenta y lleva el <c>reembolsoId</c> como clave de idempotencia.
/// </summary>
internal sealed partial class MercadoPagoPasarelaDePago(HttpClient http, OpcionesDeMercadoPago opciones, ILogger<MercadoPagoPasarelaDePago>? registro = null) : IPasarelaDePago
{
    private const int TopeDeLaRespuesta = 256 * 1024;
    private const int TopeDelAviso = 16 * 1024;
    private const string CodigoDeAreaDelPeru = "51";
    private const string ReferenciaDePago = "pago-";

    private int _ambienteComprobado;

    public async Task<ResultadoDeCobro> Cobrar(SolicitudDeCobroEnPasarela solicitud, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        // Sin el correo de la cuenta o sin el identificador del medio no hay llamada y no hay cobro (rechazo, no «sin respuesta»: nada se envió).
        if (string.IsNullOrWhiteSpace(solicitud.CorreoDelTitular) || solicitud.CorreoDelTitular.Length > 254 || string.IsNullOrWhiteSpace(solicitud.IdDelMetodoDePago))
        {
            return ResultadoDeCobro.Rechazado(MotivoDeRechazo.Otro);
        }

        // PAG-58, PAG-62: antes del primer cobro se comprueba que la cuenta de las credenciales es del ambiente declarado. Un token productivo declarado «pruebas» cobraría dinero real; uno de prueba declarado «producción» acreditaría sin dinero.
        if (opciones.AmbienteDeclarado is not null && !await AmbienteEsCoherente(cancelacion).ConfigureAwait(false))
        {
            return ResultadoDeCobro.Rechazado(MotivoDeRechazo.Otro);
        }

        var importe = solicitud.Importe.Valor.ToString("0.00", CultureInfo.InvariantCulture);
        var pagador = new Dictionary<string, object?> { ["email"] = solicitud.CorreoDelTitular };
        // PAG-30: a la pasarela solo viaja lo que cada medio pide: el documento con la tarjeta y el celular con Yape.
        if (solicitud.Documento is not null && solicitud.Medio == MedioDelDominio.Tarjeta)
        {
            pagador["identification"] = new Dictionary<string, string> { ["type"] = "DNI", ["number"] = solicitud.Documento.Revelar() };
        }

        if (solicitud.Celular is not null && solicitud.Medio == MedioDelDominio.Yape)
        {
            pagador["phone"] = new Dictionary<string, string> { ["area_code"] = CodigoDeAreaDelPeru, ["number"] = solicitud.Celular.Revelar() };
        }

        var cuerpo = new Dictionary<string, object?>
        {
            ["type"] = "online",
            ["processing_mode"] = "automatic",
            ["total_amount"] = importe,
            ["external_reference"] = solicitud.ReferenciaOpaca.ToString("D"),
            ["payer"] = pagador,
            ["transactions"] = new Dictionary<string, object?>
            {
                ["payments"] = new[]
                {
                    new Dictionary<string, object?>
                    {
                        ["amount"] = importe,
                        ["payment_method"] = new Dictionary<string, object?>
                        {
                            ["id"] = solicitud.IdDelMetodoDePago,
                            ["type"] = solicitud.Medio == MedioDelDominio.Yape ? "debit_card" : "credit_card",
                            ["token"] = solicitud.Token.Revelar(),
                            ["installments"] = 1,
                        },
                    },
                },
            },
        };

        try
        {
            using var respuesta = await Enviar(HttpMethod.Post, "v1/orders", JsonSerializer.Serialize(cuerpo), solicitud.ReferenciaOpaca, cancelacion).ConfigureAwait(false);
            return TraducirElCobro(respuesta, solicitud.Medio);
        }
        catch (Exception ex) when (EsDeLaLlamada(ex))
        {
            Anotar("cobrar", ex);
            return ResultadoDeCobro.SinRespuesta();
        }
    }

    public async Task<ResultadoDeCobro> ConsultarEstado(Guid referenciaOpaca, CancellationToken cancelacion = default, DateTimeOffset? iniciadoEn = null)
    {
        var ruta = $"v1/payments/search?external_reference={referenciaOpaca:D}&sort=date_created&criteria=desc&limit=5";
        try
        {
            using var respuesta = await Enviar(HttpMethod.Get, ruta, null, null, cancelacion).ConfigureAwait(false);
            if (respuesta.Estado != HttpStatusCode.OK || respuesta.Json is not { RootElement: { ValueKind: JsonValueKind.Object } raiz } || !raiz.TryGetProperty("results", out var resultados) || resultados.ValueKind != JsonValueKind.Array)
            {
                AnotarEstado("consultar", respuesta);
                return ResultadoDeCobro.SinRespuesta();
            }

            var referencia = referenciaOpaca.ToString("D");
            JsonElement? elegido = null;
            foreach (var pago in resultados.EnumerateArray())
            {
                if (pago.ValueKind != JsonValueKind.Object || !string.Equals(Texto(pago, "external_reference"), referencia, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (Texto(pago, "status") == "approved")
                {
                    elegido = pago;
                    break;
                }

                elegido ??= pago;
            }

            if (elegido is not { } pagoElegido)
            {
                return ResultadoDeCobro.SinRespuesta();
            }

            var traducido = TraducirElPago(pagoElegido, referenciaOpaca);

            // El pago de la búsqueda trae la orden vacía (sandbox real, 2026-12-03) y solo se puede reembolsar por su orden: se resuelve por la referencia propia para devolver lo mismo que devolvió Cobrar. Si no se puede, conserva la del pago.
            if (traducido is { Tipo: TipoDeResultadoDeCobro.Aprobado, ReferenciaDePasarela: { } delPago, Importe: { } importeDelPago, Moneda: { } monedaDelPago } && delPago.StartsWith(ReferenciaDePago, StringComparison.Ordinal)
                && await BuscarLaOrden(referenciaOpaca, iniciadoEn, cancelacion).ConfigureAwait(false) is { } orden)
            {
                return ResultadoDeCobro.Aprobado(orden, importeDelPago, monedaDelPago, referenciaOpaca);
            }

            return traducido;
        }
        catch (Exception ex) when (EsDeLaLlamada(ex))
        {
            Anotar("consultar", ex);
            return ResultadoDeCobro.SinRespuesta();
        }
    }

    public async Task<ResultadoDeReembolsoEnPasarela> Reembolsar(Guid reembolsoId, string referenciaDelCargo, Importe monto, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(referenciaDelCargo);

        // La referencia del cargo es la orden; cualquier otra forma no se reembolsa por aquí (no se arma una ruta con texto ajeno).
        if (!IdDeOrden().IsMatch(referenciaDelCargo))
        {
            return ResultadoDeReembolsoEnPasarela.NoSoportado;
        }

        try
        {
            // Se lee la orden para saber la transacción y si el monto es el total: un reembolso total no lleva cuerpo, uno parcial indica el monto y la transacción.
            string? transaccion;
            decimal? pagado;
            using (var lectura = await Enviar(HttpMethod.Get, "v1/orders/" + referenciaDelCargo, null, null, cancelacion).ConfigureAwait(false))
            {
                if (lectura.Estado != HttpStatusCode.OK || lectura.Json is not { RootElement: { ValueKind: JsonValueKind.Object } orden })
                {
                    AnotarEstado("leer-orden", lectura);
                    return ResultadoDeReembolsoEnPasarela.SinRespuesta;
                }

                (transaccion, pagado) = LeerLaTransaccion(orden);
            }

            if (transaccion is null || pagado is null)
            {
                return ResultadoDeReembolsoEnPasarela.SinRespuesta;
            }

            string? cuerpo = monto.Valor == pagado
                ? null
                : JsonSerializer.Serialize(new Dictionary<string, object?> { ["transactions"] = new[] { new Dictionary<string, string> { ["id"] = transaccion, ["amount"] = monto.Valor.ToString("0.00", CultureInfo.InvariantCulture) } } });
            using var respuesta = await Enviar(HttpMethod.Post, $"v1/orders/{referenciaDelCargo}/refund", cuerpo ?? "{}", reembolsoId, cancelacion).ConfigureAwait(false);
            var codigo = CodigoDelError(respuesta.Json);
            AnotarEstado("reembolsar", respuesta, codigo);
            return ClasificarElReembolso(respuesta.Estado, codigo, esTotal: monto.Valor == pagado, referenciaDelCargo);
        }
        catch (Exception ex) when (EsDeLaLlamada(ex))
        {
            Anotar("reembolsar", ex);
            return ResultadoDeReembolsoEnPasarela.SinRespuesta;
        }
    }

    /// <summary>
    /// Cómo se entiende la respuesta de un reembolso (documentación de Orders y sandbox del 2026-12-03). Aplicado: 200 y 201, y un 409 <c>order_already_refunded</c> cuando lo pedido era el total (ya está devuelto). Definitivos (<c>Rechazado</c>): 400 y 404 (monto de más,
    /// transacción inexistente), y los 409 <c>cannot_refund_order</c>, <c>idempotency_key_already_used</c> y <c>order_already_refunded</c> de un parcial. Reintentables con la misma clave (<c>SinRespuesta</c>): <c>order_refund_already_in_process</c>, el <b>422 «Post processing rejected»</b>
    /// (observado como transitorio justo tras el cobro: a los 3 s la misma clave dio 201), los límites de uso, los 5xx, las credenciales y cualquier cosa que no se conozca.
    /// </summary>
    private static ResultadoDeReembolsoEnPasarela ClasificarElReembolso(HttpStatusCode estado, string? codigo, bool esTotal, string referenciaDelCargo)
    {
        var diagnostico = $"http={(int)estado};codigo={codigo ?? "-"}";
        if (estado is HttpStatusCode.OK or HttpStatusCode.Created || (estado == HttpStatusCode.Conflict && codigo == "order_already_refunded" && esTotal))
        {
            return ResultadoDeReembolsoEnPasarela.Aplicado(referenciaDelCargo).ConDiagnostico(diagnostico);
        }

        var resultado = (estado, codigo) switch
        {
            (_, "order_refund_already_in_process") => ResultadoDeReembolsoEnPasarela.SinRespuesta,
            (HttpStatusCode.BadRequest or HttpStatusCode.NotFound, _) => ResultadoDeReembolsoEnPasarela.Rechazado,
            (HttpStatusCode.Conflict, "cannot_refund_order" or "idempotency_key_already_used" or "order_already_refunded") => ResultadoDeReembolsoEnPasarela.Rechazado,
            _ => ResultadoDeReembolsoEnPasarela.SinRespuesta,
        };
        return resultado.ConDiagnostico(diagnostico);
    }

    /// <summary>
    /// Mercado Pago no lista los reembolsos de una orden con la identidad del nuestro (la forma exacta está por confirmar, S6), así que no hay nada que «ya aplicado» reconocer aquí: se devuelve una lista vacía (no «no sé») y es el reintento quien
    /// vuelve a pedir el reembolso con la <b>misma</b> clave de idempotencia (<c>reembolsoId</c>): Mercado Pago devuelve el mismo resultado y no crea otro. Si la clave ya venció, la pasarela rechaza un reembolso total sobre una orden devuelta (queda pendiente y visible,
    /// nunca duplicado); el riesgo de un parcial repetido tras vencer la clave queda registrado en <c>progress/hallazgos.md</c> hasta comprobarlo con la sandbox (T65).
    /// </summary>
    public Task<IReadOnlyList<ReembolsoEnPasarela>?> ConsultarReembolsos(string referenciaDelCargo, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<ReembolsoEnPasarela>?>([]);

    /// <summary>La orden de un cobro por su referencia propia (<c>GET /v1/orders?external_reference=</c>, con las fechas obligatorias de hasta 30 días), con reintentos por el retraso de indexación: <c>null</c> si tras ellos no se puede leer, no hay o la que hay no es de esa referencia.</summary>
    private async Task<string?> BuscarLaOrden(Guid referenciaOpaca, DateTimeOffset? iniciadoEn, CancellationToken cancelacion)
    {
        // La búsqueda de órdenes indexa con retraso un cobro recién hecho: se vuelve a buscar unas veces con una espera corta antes de rendirse.
        for (var intento = 0; intento <= OpcionesDeMercadoPago.ReintentosDeLaBusqueda; intento++)
        {
            if (intento > 0 && opciones.EsperaDeLaBusqueda > TimeSpan.Zero)
            {
                await Task.Delay(opciones.EsperaDeLaBusqueda, cancelacion).ConfigureAwait(false);
            }

            if (await BuscarLaOrdenUnaVez(referenciaOpaca, iniciadoEn, cancelacion).ConfigureAwait(false) is { } orden)
            {
                return orden;
            }
        }

        return null;
    }

    private async Task<string?> BuscarLaOrdenUnaVez(Guid referenciaOpaca, DateTimeOffset? iniciadoEn, CancellationToken cancelacion)
    {
        try
        {
            var fin = DateTimeOffset.UtcNow.AddHours(1);
            var inicio = (iniciadoEn ?? DateTimeOffset.UtcNow.AddDays(-2)).AddHours(-1);
            if (fin - inicio > TimeSpan.FromDays(29))
            {
                inicio = fin.AddDays(-29);
            }

            var ruta = $"v1/orders?external_reference={referenciaOpaca:D}&begin_date={FechaRfc3339(inicio)}&end_date={FechaRfc3339(fin)}&limit=5";
            using var respuesta = await Enviar(HttpMethod.Get, ruta, null, null, cancelacion).ConfigureAwait(false);
            if (respuesta.Estado != HttpStatusCode.OK || respuesta.Json is not { } json)
            {
                AnotarEstado("buscar-orden", respuesta, CodigoDelError(respuesta.Json));
                return null;
            }

            var lista = json.RootElement.ValueKind == JsonValueKind.Array
                ? json.RootElement
                : json.RootElement.TryGetProperty("data", out var datos) && datos.ValueKind == JsonValueKind.Array ? datos
                : json.RootElement.TryGetProperty("results", out var resultados) && resultados.ValueKind == JsonValueKind.Array ? resultados
                : default;
            if (lista.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var referencia = referenciaOpaca.ToString("D");
            foreach (var orden in lista.EnumerateArray())
            {
                if (Texto(orden, "id") is { } id && IdDeOrden().IsMatch(id) && string.Equals(Texto(orden, "external_reference"), referencia, StringComparison.OrdinalIgnoreCase))
                {
                    return id;
                }
            }

            return null;
        }
        catch (Exception ex) when (EsDeLaLlamada(ex))
        {
            Anotar("buscar-orden", ex);
            return null;
        }
    }

    private static string FechaRfc3339(DateTimeOffset instante) => instante.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    public AvisoDeLaPasarela? InterpretarAviso(ReadOnlyMemory<byte> cuerpo)
    {
        if (cuerpo.IsEmpty || cuerpo.Length > TopeDelAviso)
        {
            return null;
        }

        try
        {
            using var json = JsonDocument.Parse(cuerpo);
            if (json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty("data", out var datos) || datos.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var id = Texto(datos, "id");
            if (string.IsNullOrWhiteSpace(id) || id.Length > 100 || !Guid.TryParse(Texto(datos, "external_reference"), out var referencia) || referencia == Guid.Empty)
            {
                return null;
            }

            return new AvisoDeLaPasarela(id, referencia);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Lee la cuenta de las credenciales (<c>GET /users/me</c>) una vez y compara si es de pruebas (su <c>nickname</c> empieza con <c>TEST</c>, observación de las cuentas de prueba de Mercado Pago, a verificar con la spike) con el ambiente declarado. Solo una incoherencia positiva cierra el cobro: si la
    /// cuenta no se puede leer o no trae el dato, no se concluye nada (se anota) para no cerrar la tienda por un campo que cambió. Un resultado coherente se recuerda; uno incoherente se vuelve a comprobar en cada cobro.
    /// </summary>
    private async Task<bool> AmbienteEsCoherente(CancellationToken cancelacion)
    {
        if (Volatile.Read(ref _ambienteComprobado) == 1)
        {
            return true;
        }

        try
        {
            using var respuesta = await Enviar(HttpMethod.Get, "users/me", null, null, cancelacion).ConfigureAwait(false);
            if (respuesta.Estado != HttpStatusCode.OK || respuesta.Json is not { RootElement: { ValueKind: JsonValueKind.Object } cuenta } || Texto(cuenta, "nickname") is not { Length: > 0 } nickname)
            {
                AnotarEstado("ambiente", respuesta);
                return NoSePudoComprobar();
            }

            var esDePruebas = nickname.StartsWith("TEST", StringComparison.OrdinalIgnoreCase);
            var coherente = esDePruebas == string.Equals(opciones.AmbienteDeclarado, "pruebas", StringComparison.Ordinal);
            if (coherente)
            {
                Volatile.Write(ref _ambienteComprobado, 1);
            }
            else
            {
                registro?.LogError("MercadoPago: la cuenta de las credenciales no corresponde al ambiente declarado; el cobro se cierra");
            }

            return coherente;
        }
        catch (Exception ex) when (EsDeLaLlamada(ex))
        {
            Anotar("ambiente", ex);
            return NoSePudoComprobar();
        }
    }

    /// <summary>
    /// Sin poder leer la cuenta (error, tiempo agotado o un dato que no viene) no se concluye que las credenciales sean del ambiente, y se decide por el lado seguro de cada ambiente: declarado «pruebas», <b>no se cobra</b> (un token productivo declarado «pruebas»
    /// cobraría dinero real); declarado «producción», se cobra (un token de pruebas no mueve dinero y no se cierra la tienda por un campo que cambió). Ambos casos quedan anotados.
    /// </summary>
    private bool NoSePudoComprobar()
    {
        var sinCobrar = string.Equals(opciones.AmbienteDeclarado, "pruebas", StringComparison.Ordinal);
        if (sinCobrar)
        {
            registro?.LogError("MercadoPago: no se pudo comprobar que la cuenta de las credenciales es de pruebas; el cobro se cierra");
        }

        return !sinCobrar;
    }

    // ---------- Traducciones ----------

    private ResultadoDeCobro TraducirElCobro(RespuestaDeMercadoPago respuesta, MedioDelDominio medio)
    {
        AnotarEstado("cobrar", respuesta);
        var estado = (int)respuesta.Estado;
        var raiz = respuesta.Json?.RootElement;
        if (raiz is not { ValueKind: JsonValueKind.Object } objeto)
        {
            // Un cuerpo ilegible o vacío: con un error de cliente definitivo es rechazo; en lo demás, sin respuesta.
            return EsRechazoDefinitivo(estado) ? ResultadoDeCobro.Rechazado(MotivoDeRechazo.Otro) : ResultadoDeCobro.SinRespuesta();
        }

        if (respuesta.Estado is HttpStatusCode.OK or HttpStatusCode.Created)
        {
            return TraducirLaOrden(objeto, medio, null);
        }

        if (respuesta.Estado == HttpStatusCode.PaymentRequired)
        {
            var orden = objeto.TryGetProperty("data", out var datos) && datos.ValueKind == JsonValueKind.Object ? datos : default;
            var detalle = MotivoDelError(objeto);
            if (orden.ValueKind == JsonValueKind.Object ? Texto(orden, "status") == "failed" : detalle is not null)
            {
                return ResultadoDeCobro.Rechazado(MotivoDelRechazo(detalle, medio));
            }

            return ResultadoDeCobro.SinRespuesta();
        }

        return EsRechazoDefinitivo(estado) ? ResultadoDeCobro.Rechazado(MotivoDelRechazo(MotivoDelError(objeto), medio)) : ResultadoDeCobro.SinRespuesta();
    }

    private static ResultadoDeCobro TraducirLaOrden(JsonElement orden, MedioDelDominio medio, string? detalleDelError)
    {
        var estado = Texto(orden, "status");
        var detalle = Texto(orden, "status_detail");
        if (estado == "failed")
        {
            return ResultadoDeCobro.Rechazado(MotivoDelRechazo(detalleDelError ?? MotivoDelPago(orden), medio));
        }

        if (estado != "processed" || detalle != "accredited")
        {
            return ResultadoDeCobro.SinRespuesta();
        }

        var id = Texto(orden, "id");
        var moneda = Texto(orden, "currency");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(moneda) || !Guid.TryParse(Texto(orden, "external_reference"), out var referencia) || referencia == Guid.Empty)
        {
            return ResultadoDeCobro.SinRespuesta();
        }

        var cobrado = Decimal(Texto(orden, "total_paid_amount")) ?? Decimal(Texto(orden, "total_amount"));
        return cobrado is { } valor && TryImporte(valor, out var importe) ? ResultadoDeCobro.Aprobado(id, importe, moneda, referencia) : ResultadoDeCobro.SinRespuesta();
    }

    private static ResultadoDeCobro TraducirElPago(JsonElement pago, Guid referenciaOpaca)
    {
        var estado = Texto(pago, "status");
        var detalle = Texto(pago, "status_detail");
        switch (estado)
        {
            case "approved":
                var orden = pago.TryGetProperty("order", out var datosDeLaOrden) ? Texto(datosDeLaOrden, "id") : null;
                var idDelPago = pago.TryGetProperty("id", out var numero) && numero.ValueKind is JsonValueKind.Number ? numero.GetRawText() : Texto(pago, "id");
                var referenciaDelCargo = !string.IsNullOrWhiteSpace(orden) ? orden : (string.IsNullOrWhiteSpace(idDelPago) ? null : ReferenciaDePago + idDelPago);
                var moneda = Texto(pago, "currency_id");
                if (referenciaDelCargo is null || string.IsNullOrWhiteSpace(moneda) || !pago.TryGetProperty("transaction_amount", out var monto) || monto.ValueKind != JsonValueKind.Number || !monto.TryGetDecimal(out var valor) || !TryImporte(valor, out var importe))
                {
                    return ResultadoDeCobro.SinRespuesta();
                }

                return ResultadoDeCobro.Aprobado(referenciaDelCargo, importe, moneda, referenciaOpaca);
            case "rejected" or "cancelled":
                return ResultadoDeCobro.Rechazado(MotivoDelRechazo(detalle, null));
            default:
                return ResultadoDeCobro.SinRespuesta();
        }
    }

    /// <summary>El motivo del primer error: <c>details[0]</c> tiene la forma <c>PAY…: insufficient_amount</c>; se toma lo que sigue a los dos puntos.</summary>
    private static string? MotivoDelError(JsonElement raiz)
    {
        if (!raiz.TryGetProperty("errors", out var errores) || errores.ValueKind != JsonValueKind.Array || errores.GetArrayLength() == 0)
        {
            return null;
        }

        var primero = errores[0];
        if (primero.ValueKind != JsonValueKind.Object || !primero.TryGetProperty("details", out var detalles) || detalles.ValueKind != JsonValueKind.Array || detalles.GetArrayLength() == 0 || detalles[0].ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var texto = detalles[0].GetString();
        var dosPuntos = texto?.IndexOf(':', StringComparison.Ordinal) ?? -1;
        return dosPuntos < 0 ? null : texto![(dosPuntos + 1)..].Trim();
    }

    private static string? MotivoDelPago(JsonElement orden)
    {
        if (orden.TryGetProperty("transactions", out var transacciones) && transacciones.TryGetProperty("payments", out var pagos) && pagos.ValueKind == JsonValueKind.Array && pagos.GetArrayLength() > 0)
        {
            return Texto(pagos[0], "status_detail");
        }

        return null;
    }

    private static (string? Transaccion, decimal? Pagado) LeerLaTransaccion(JsonElement orden)
    {
        if (!orden.TryGetProperty("transactions", out var transacciones) || !transacciones.TryGetProperty("payments", out var pagos) || pagos.ValueKind != JsonValueKind.Array || pagos.GetArrayLength() == 0)
        {
            return (null, null);
        }

        var transaccion = Texto(pagos[0], "id");
        var pagado = Decimal(Texto(orden, "total_paid_amount")) ?? Decimal(Texto(pagos[0], "paid_amount"));
        return (transaccion, pagado);
    }

    /// <summary>
    /// Traduce el detalle de Mercado Pago a la lista cerrada propia; lo que no se conoce es <see cref="MotivoDeRechazo.Otro"/>. Con Yape cualquier rechazo es <see cref="MotivoDeRechazo.YapeRechazado"/>. El texto de la pasarela nunca se muestra ni se guarda.
    /// </summary>
    internal static MotivoDeRechazo MotivoDelRechazo(string? detalle, MedioDelDominio? medio)
    {
        if (medio == MedioDelDominio.Yape)
        {
            return MotivoDeRechazo.YapeRechazado;
        }

        return detalle switch
        {
            "insufficient_amount" or "cc_rejected_insufficient_amount" => MotivoDeRechazo.FondosInsuficientes,
            "rejected_by_issuer" or "cc_rejected_call_for_authorize" or "cc_rejected_card_disabled" or "cc_rejected_blacklist" or "cc_rejected_high_risk" or "cc_rejected_card_error" => MotivoDeRechazo.TarjetaRechazada,
            "cc_rejected_bad_filled_security_code" or "invalid_security_code" => MotivoDeRechazo.CodigoDeSeguridadInvalido,
            "cc_rejected_bad_filled_date" or "expired_card" => MotivoDeRechazo.TarjetaVencida,
            _ => MotivoDeRechazo.Otro,
        };
    }

    /// <summary>Un error de cliente que no se arregla reintentando (la solicitud no se aceptó): rechazo. Quedan fuera las credenciales (401 y 403: una credencial mala no es una tarjeta rechazada), el tiempo agotado, el conflicto y el límite de uso, que son «sin respuesta».</summary>
    private static bool EsRechazoDefinitivo(int estado) => estado is >= 400 and < 500 && estado is not (401 or 403 or 408 or 409 or 425 or 429);

    private static bool TryImporte(decimal valor, out Importe importe)
    {
        try
        {
            importe = Importe.De(valor);
            return true;
        }
        catch (ArgumentException)
        {
            importe = default;
            return false;
        }
    }

    private static decimal? Decimal(string? texto) => decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor) ? valor : null;

    // ---------- La llamada HTTP ----------

    private sealed class RespuestaDeMercadoPago(HttpStatusCode estado, JsonDocument? json) : IDisposable
    {
        public HttpStatusCode Estado { get; } = estado;

        public JsonDocument? Json { get; } = json;

        public void Dispose() => Json?.Dispose();
    }

    private async Task<RespuestaDeMercadoPago> Enviar(HttpMethod metodo, string ruta, string? cuerpo, Guid? claveDeIdempotencia, CancellationToken cancelacion)
    {
        using var solicitud = new HttpRequestMessage(metodo, ruta);
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opciones.TokenDeAcceso.Revelar());
        solicitud.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (claveDeIdempotencia is { } clave)
        {
            solicitud.Headers.TryAddWithoutValidation("X-Idempotency-Key", clave.ToString("D"));
        }

        if (cuerpo is not null)
        {
            solicitud.Content = new StringContent(cuerpo, Encoding.UTF8, "application/json");
        }

        // El plazo de 10 s cubre la llamada completa, también la lectura del cuerpo (aunque quien llama no ponga el suyo).
        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
        plazo.CancelAfter(OpcionesDeMercadoPago.PlazoPorLlamada);
        cancelacion = plazo.Token;
        using var respuesta = await http.SendAsync(solicitud, HttpCompletionOption.ResponseHeadersRead, cancelacion).ConfigureAwait(false);
        var estado = respuesta.StatusCode;
        if (respuesta.Content.Headers.ContentLength is > TopeDeLaRespuesta)
        {
            return new RespuestaDeMercadoPago(estado, null);
        }

        await using var flujo = await respuesta.Content.ReadAsStreamAsync(cancelacion).ConfigureAwait(false);
        using var memoria = new MemoryStream();
        var buffer = new byte[8192];
        int leidos;
        while ((leidos = await flujo.ReadAsync(buffer, cancelacion).ConfigureAwait(false)) > 0)
        {
            if (memoria.Length + leidos > TopeDeLaRespuesta)
            {
                return new RespuestaDeMercadoPago(estado, null);
            }

            memoria.Write(buffer, 0, leidos);
        }

        if (memoria.Length == 0)
        {
            return new RespuestaDeMercadoPago(estado, null);
        }

        try
        {
            memoria.Position = 0;
            return new RespuestaDeMercadoPago(estado, await JsonDocument.ParseAsync(memoria, cancellationToken: cancelacion).ConfigureAwait(false));
        }
        catch (JsonException)
        {
            return new RespuestaDeMercadoPago(estado, null);
        }
    }

    // ---------- Utilidades ----------

    private static string? Texto(JsonElement objeto, string propiedad) =>
        objeto.ValueKind == JsonValueKind.Object && objeto.TryGetProperty(propiedad, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;

    /// <summary>Las excepciones de una llamada que se reducen a «sin respuesta»: red, tiempo agotado, circuito abierto, flujo cortado y formato. Las del propio programa no se esconden.</summary>
    private static bool EsDeLaLlamada(Exception ex) => ex is HttpRequestException or OperationCanceledException or TimeoutException or IOException or JsonException or Polly.CircuitBreaker.BrokenCircuitException or Polly.CircuitBreaker.IsolatedCircuitException or Polly.Timeout.TimeoutRejectedException;

    /// <summary>Anota solo la operación y el estado HTTP (ni el cuerpo, ni mensajes con datos del cliente).</summary>
    private void AnotarEstado(string operacion, RespuestaDeMercadoPago respuesta, string? codigo = null) =>
        registro?.LogWarning("MercadoPago {Operacion} respondió {Estado} ({Codigo})", operacion, (int)respuesta.Estado, codigo ?? "-");

    /// <summary>El <c>code</c> del primer error de la pasarela (<c>errors[0].code</c>), solo si es un identificador corto de la forma <c>minusculas_con_guion_bajo</c>: es lo único del cuerpo que se anota, nunca su texto.</summary>
    private static string? CodigoDelError(JsonDocument? json)
    {
        if (json is not { RootElement: { ValueKind: JsonValueKind.Object } raiz } || !raiz.TryGetProperty("errors", out var errores) || errores.ValueKind != JsonValueKind.Array || errores.GetArrayLength() == 0)
        {
            return null;
        }

        var codigo = Texto(errores[0], "code");
        return codigo is { Length: > 0 and <= 64 } && codigo.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.') ? codigo : null;
    }

    private void Anotar(string operacion, Exception ex) =>
        registro?.LogWarning("MercadoPago {Operacion} sin respuesta ({Tipo})", operacion, ex.GetType().Name);

    [GeneratedRegex(@"\A[A-Za-z0-9]{10,60}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 250)]
    private static partial Regex IdDeOrden();
}
