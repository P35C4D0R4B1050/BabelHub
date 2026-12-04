using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace BabelHub.Ecommerce.Infrastructure.Pagos;

/// <summary>
/// El cliente HTTP de Mercado Pago con la resiliencia de las dependencias externas (T59; SEG-14, PAG-07): <b>10 segundos por llamada</b>, un cortacircuitos y <b>un solo reintento y solo para lecturas</b> (<c>GET</c>). Un <c>POST</c>
/// (el cobro y el reembolso) <b>nunca se reintenta</b>: la corrección descansa en el intento persistido, la clave de idempotencia y la consulta por la referencia propia (S5 se valida en integración). Sin redirecciones.
/// </summary>
internal static class ClienteHttpDeMercadoPago
{
    /// <summary>Los reintentos de una lectura (el cobro y el reembolso no los tienen).</summary>
    public const int ReintentosDeLecturas = 1;

    public static IHttpClientBuilder AgregarClienteDeMercadoPago(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        var cliente = servicios.AddHttpClient(OpcionesDeMercadoPago.NombreDelCliente, http => http.BaseAddress = new Uri(OpcionesDeMercadoPago.UrlDeLaApi));
        cliente.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(5), PooledConnectionLifetime = TimeSpan.FromMinutes(5) });
        cliente.AddResilienceHandler("mercadopago", Configurar);
        return cliente;
    }

    /// <summary>La política, aparte para probarla con un manejador falso.</summary>
    internal static void Configurar(ResiliencePipelineBuilder<HttpResponseMessage> constructor)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        constructor.AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = ReintentosDeLecturas,
            Delay = TimeSpan.FromMilliseconds(200),
            BackoffType = DelayBackoffType.Constant,
            UseJitter = true,
            ShouldHandle = argumentos =>
            {
                var solicitud = argumentos.Context.GetRequestMessage();
                return ValueTask.FromResult(solicitud is not null && solicitud.Method == HttpMethod.Get && HttpClientResiliencePredicates.IsTransient(argumentos.Outcome));
            },
        });
        constructor.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
        {
            MinimumThroughput = 5,
            FailureRatio = 0.5,
            SamplingDuration = TimeSpan.FromSeconds(30),
            BreakDuration = TimeSpan.FromSeconds(15),
        });
        constructor.AddTimeout(OpcionesDeMercadoPago.PlazoPorLlamada);
    }
}
