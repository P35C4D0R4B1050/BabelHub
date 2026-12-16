using System.Diagnostics;
using System.Net;
using System.Text;
using BabelHub.Inventario.Application.Plataforma;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;

namespace BabelHub.Inventario.Infrastructure.Plataforma;

/// <summary>Lo que cada llamada entre servicios declara sobre sí misma, como opciones de la solicitud (nunca como cabeceras).</summary>
public static class OpcionesDeLaSolicitudDeServicio
{
    public static readonly HttpRequestOptionsKey<AlcanceDeServicio> Alcance = new("babelhub.alcance");
    public static readonly HttpRequestOptionsKey<string> TokenDeUsuario = new("babelhub.token-de-usuario");
    public static readonly HttpRequestOptionsKey<bool> Idempotente = new("babelhub.idempotente");
    public static readonly HttpRequestOptionsKey<bool> ConOrigenReenviado = new("babelhub.con-origen-reenviado");

    /// <summary>El alcance de la credencial de servicio que autoriza esta operación.</summary>
    public static HttpRequestMessage ConAlcance(this HttpRequestMessage solicitud, AlcanceDeServicio alcance)
    {
        solicitud.Options.Set(Alcance, alcance);
        return solicitud;
    }

    /// <summary>El token del usuario en cuyo nombre se llama (una operación de usuario lo exige); nunca va una cabecera de actor.</summary>
    public static HttpRequestMessage ConTokenDeUsuario(this HttpRequestMessage solicitud, string token)
    {
        solicitud.Options.Set(TokenDeUsuario, token);
        return solicitud;
    }

    /// <summary>Marca una operación que lleva clave de idempotencia: aunque sea un POST, se puede reintentar.</summary>
    public static HttpRequestMessage ComoIdempotente(this HttpRequestMessage solicitud)
    {
        solicitud.Options.Set(Idempotente, true);
        return solicitud;
    }

    /// <summary>Marca una escritura que nunca se reintenta, aunque su método sea de los que el protocolo da por repetibles (un PUT sin clave del que no se sabe si se aplicó).</summary>
    public static HttpRequestMessage SinReintentos(this HttpRequestMessage solicitud)
    {
        solicitud.Options.Set(Idempotente, false);
        return solicitud;
    }

    /// <summary>Reenvía la dirección del cliente final con la credencial de alcance «origen reenviado» (SEG-17).</summary>
    public static HttpRequestMessage ConOrigenDelCliente(this HttpRequestMessage solicitud)
    {
        solicitud.Options.Set(ConOrigenReenviado, true);
        return solicitud;
    }
}

/// <summary>
/// Credenciales de servicio de salida: un secreto estático por alcance, de al menos 32 bytes y distinto en cada alcance (D10); vienen
/// del entorno y su texto nunca se registra.
/// </summary>
public sealed class OpcionesDeCredencialesDeSalida
{
    public const int LongitudMinimaDelSecreto = 32;

    private readonly Dictionary<AlcanceDeServicio, ValorSecreto> _secretos;

    public OpcionesDeCredencialesDeSalida(IEnumerable<KeyValuePair<AlcanceDeServicio, ValorSecreto>> secretosPorAlcance)
    {
        ArgumentNullException.ThrowIfNull(secretosPorAlcance);
        _secretos = [];
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (alcance, secreto) in secretosPorAlcance)
        {
            var texto = secreto.Revelar();
            if (Encoding.UTF8.GetByteCount(texto) < LongitudMinimaDelSecreto)
            {
                throw new ArgumentException($"El secreto del alcance «{alcance.NombreEstable()}» debe tener al menos {LongitudMinimaDelSecreto} bytes.", nameof(secretosPorAlcance));
            }

            if (!vistos.Add(texto))
            {
                throw new ArgumentException("Cada alcance necesita un secreto distinto.", nameof(secretosPorAlcance));
            }

            if (!_secretos.TryAdd(alcance, secreto))
            {
                throw new ArgumentException($"El alcance «{alcance.NombreEstable()}» está repetido.", nameof(secretosPorAlcance));
            }
        }
    }

    internal string Secreto(AlcanceDeServicio alcance) =>
        _secretos.TryGetValue(alcance, out var secreto)
            ? secreto.Revelar()
            : throw new InvalidOperationException($"No hay una credencial de servicio configurada para el alcance «{alcance.NombreEstable()}».");
}

/// <summary>
/// Adjunta a toda llamada saliente entre servicios la credencial del alcance de su operación (<c>X-Credencial-De-Servicio</c>), el
/// token del usuario cuando la operación actúa por uno (<c>Authorization</c>, nunca una cabecera de actor) y, si se pide, la
/// dirección del cliente final con la credencial de origen. Descarta antes toda cabecera de credencial, de reenvío o de actor que
/// el llamador hubiera puesto, de modo que una cabecera enviada por un cliente no llega al otro servicio (SEG-15, SEG-17). Una llamada
/// que no declara su alcance no sale.
/// </summary>
public sealed class CredencialesDeSalidaHandler(OpcionesDeCredencialesDeSalida credenciales, IOrigenDeSolicitud origenes) : DelegatingHandler
{
    public const string CabeceraDeCredencial = "X-Credencial-De-Servicio";
    public const string CabeceraDeCredencialDeOrigen = "X-Credencial-De-Origen";
    public const string CabeceraDeOrigenReenviado = "X-Origen-Reenviado";

    /// <summary>
    /// Los alcances de las operaciones que se hacen en nombre de un usuario (<c>RequiereTokenDeUsuario</c> de <c>docs/03/08</c>): llevan su token verificable y la Aplicación del Inventario lo comprueba; sin él la
    /// llamada no sale. La lectura de alertas nuevas (<c>lectura-alertas</c>) no lleva token.
    /// </summary>
    internal static readonly HashSet<AlcanceDeServicio> AlcancesQueActuanPorUnUsuario =
    [
        AlcanceDeServicio.OperacionDeUsuario,
        AlcanceDeServicio.ConsultaDeAuditoria,
        AlcanceDeServicio.MarcarAlerta,
        AlcanceDeServicio.Historial,
    ];

    internal static readonly string[] CabecerasQueElLlamadorNoPuedeFijar =
    [
        CabeceraDeCredencial,
        CabeceraDeCredencialDeOrigen,
        CabeceraDeOrigenReenviado,
        "X-Forwarded-For",
        "X-Forwarded-Host",
        "Forwarded",
        "X-Origen-Cliente",
        "X-Actor",
        "X-Usuario",
        "X-Rol",
        "Authorization",
    ];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!request.Options.TryGetValue(OpcionesDeLaSolicitudDeServicio.Alcance, out var alcance))
        {
            throw new InvalidOperationException("Una llamada entre servicios debe declarar el alcance de su credencial.");
        }

        foreach (var cabecera in CabecerasQueElLlamadorNoPuedeFijar)
        {
            request.Headers.Remove(cabecera);
        }

        request.Headers.TryAddWithoutValidation(CabeceraDeCredencial, credenciales.Secreto(alcance));

        if (AlcancesQueActuanPorUnUsuario.Contains(alcance))
        {
            if (!request.Options.TryGetValue(OpcionesDeLaSolicitudDeServicio.TokenDeUsuario, out var token) || string.IsNullOrWhiteSpace(token))
            {
                throw new InvalidOperationException("Una operación de usuario lleva el token del usuario en cuyo nombre se llama.");
            }

            request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
        }

        if (request.Options.TryGetValue(OpcionesDeLaSolicitudDeServicio.ConOrigenReenviado, out var conOrigen) && conOrigen
            && origenes.Actual is { Direccion: { } direccion })
        {
            request.Headers.TryAddWithoutValidation(CabeceraDeOrigenReenviado, direccion);
            request.Headers.TryAddWithoutValidation(CabeceraDeCredencialDeOrigen, credenciales.Secreto(AlcanceDeServicio.OrigenReenviado));
        }

        return base.SendAsync(request, cancellationToken);
    }
}

/// <summary>Plazos y cortacircuitos de un cliente hacia otro servicio o proveedor (SEG-14).</summary>
public sealed record OpcionesDelClienteDeServicio
{
    /// <summary>Espera total de una llamada: 10 segundos (30 para el proveedor del modelo de lenguaje).</summary>
    public TimeSpan Espera { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Reintentos de las operaciones idempotentes.</summary>
    public int ReintentosMaximos { get; init; } = 2;

    public TimeSpan RetrasoDelReintento { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>Cuántas llamadas (como mínimo) se miden antes de poder abrir el cortacircuitos.</summary>
    public int LlamadasMinimasParaCortar { get; init; } = 5;

    public double ProporcionDeFallosParaCortar { get; init; } = 0.5;

    public TimeSpan VentanaDeMedicion { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Cuánto dura abierto: durante ese tiempo falla al instante y las demás operaciones siguen funcionando.</summary>
    public TimeSpan DuracionDelCorte { get; init; } = TimeSpan.FromSeconds(15);

    public static OpcionesDelClienteDeServicio ParaLaClase(ClaseDeDependencia clase) =>
        new() { Espera = clase == ClaseDeDependencia.ProveedorDeLlm ? TimeSpan.FromSeconds(30) : TimeSpan.FromSeconds(10) };
}

/// <summary>
/// La respuesta de un proveedor externo supera el tope de <see cref="ClientesHttpDeServicio.MaximoDeRespuestaDeProveedor"/> bytes (D16 de <c>asistente-compra-ia</c>): se rechaza sin leer el resto, se haya declarado su largo o
/// llegue por flujo. Su mensaje nunca lleva nada de la respuesta.
/// </summary>
public sealed class RespuestaExternaDemasiadoGrandeException : HttpRequestException
{
    public RespuestaExternaDemasiadoGrandeException()
        : base("La respuesta del proveedor externo supera el tope de tamaño.")
    {
    }

    public RespuestaExternaDemasiadoGrandeException(string message)
        : base(message)
    {
    }

    public RespuestaExternaDemasiadoGrandeException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Quita de una llamada a un proveedor externo toda cabecera de credencial interna, de reenvío, de actor y de verificación de persona, aunque el llamador las haya puesto: nada interno sale hacia un tercero. El
/// <c>Authorization</c> sí pasa: en esta cadena no hay ningún manejador que ponga uno interno (ni la credencial de servicio ni el token del usuario), y es por donde el SDK del proveedor manda su propia llave. Las cabeceras de
/// trazas no las agrega el manejador primario (no propaga el contexto).
/// </summary>
internal sealed class SinCabecerasInternasHandler : DelegatingHandler
{
    private static readonly string[] Quitadas =
        [.. CredencialesDeSalidaHandler.CabecerasQueElLlamadorNoPuedeFijar.Where(c => !string.Equals(c, "Authorization", StringComparison.OrdinalIgnoreCase)), "X-Verificacion-De-Persona"];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        foreach (var cabecera in Quitadas)
        {
            request.Headers.Remove(cabecera);
        }

        return base.SendAsync(request, cancellationToken);
    }
}

/// <summary>
/// Rechaza la respuesta de un proveedor externo de más de <paramref name="maximo"/> bytes: si declara un largo mayor, al recibir las cabeceras; si no, al leer el byte que pasa el tope, también cuando el cuerpo se lee por flujo y no
/// se carga entero (donde <c>MaxResponseContentBufferSize</c> no aplica).
/// </summary>
internal sealed class LimiteDeRespuestaHandler(long maximo) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var respuesta = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (respuesta.Content.Headers.ContentLength > maximo)
        {
            respuesta.Dispose();
            throw new RespuestaExternaDemasiadoGrandeException();
        }

        respuesta.Content = new ContenidoLimitado(respuesta.Content, maximo);
        return respuesta;
    }

    /// <summary>El contenido de la respuesta leído a través de un flujo que cuenta los bytes; conserva las cabeceras del original.</summary>
    private sealed class ContenidoLimitado : HttpContent
    {
        private readonly HttpContent _original;
        private readonly long _maximo;

        public ContenidoLimitado(HttpContent original, long maximo)
        {
            _original = original;
            _maximo = maximo;
            foreach (var cabecera in original.Headers)
            {
                Headers.TryAddWithoutValidation(cabecera.Key, cabecera.Value);
            }
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
        {
            var origen = await CreateContentReadStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (origen.ConfigureAwait(false))
            {
                await origen.CopyToAsync(stream, cancellationToken).ConfigureAwait(false);
            }
        }

        protected override Task<Stream> CreateContentReadStreamAsync() => CreateContentReadStreamAsync(CancellationToken.None);

        protected override async Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) =>
            new FlujoLimitado(await _original.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), _maximo);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _original.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>Un flujo de solo lectura que falla al pasar el tope de bytes leídos.</summary>
    private sealed class FlujoLimitado(Stream original, long maximo) : Stream
    {
        private long _leidos;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Contar(original.Read(buffer, offset, count));

        public override int Read(Span<byte> buffer) => Contar(original.Read(buffer));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Contar(await original.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask DisposeAsync()
        {
            await original.DisposeAsync().ConfigureAwait(false);
            await base.DisposeAsync().ConfigureAwait(false);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                original.Dispose();
            }

            base.Dispose(disposing);
        }

        private int Contar(int leidos)
        {
            _leidos += leidos;
            return _leidos > maximo ? throw new RespuestaExternaDemasiadoGrandeException() : leidos;
        }
    }
}

public static class ClientesHttpDeServicio
{
    /// <summary>El tope de una respuesta de un proveedor externo: 64 KiB (D16 de <c>asistente-compra-ia</c>).</summary>
    public const long MaximoDeRespuestaDeProveedor = 64 * 1024;

    /// <summary>
    /// Registra un cliente HTTP hacia otro servicio con el plazo, los reintentos solo de operaciones idempotentes y el cortacircuitos
    /// de <c>Microsoft.Extensions.Http.Resilience</c>, y con el manejador de salida que adjunta las credenciales (que queda dentro
    /// de la resiliencia, de modo que cada reintento lleva credenciales recién puestas).
    /// </summary>
    public static IHttpClientBuilder AgregarClienteDeServicio(
        this IServiceCollection servicios,
        string nombre,
        Uri direccion,
        OpcionesDelClienteDeServicio? opciones = null)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        ArgumentNullException.ThrowIfNull(direccion);
        var configuracion = opciones ?? new OpcionesDelClienteDeServicio();

        servicios.TryAddTransient<CredencialesDeSalidaHandler>();
        var cliente = servicios.AddHttpClient(nombre, http => http.BaseAddress = direccion);
        cliente.AddResilienceHandler($"servicio-{nombre}", constructor => Configurar(constructor, configuracion));
        cliente.AddHttpMessageHandler<CredencialesDeSalidaHandler>();
        return cliente;
    }

    /// <summary>
    /// Registra un cliente HTTP hacia un <b>proveedor externo</b> (D16 de <c>asistente-compra-ia</c>; CTL-38, SEG-14): el mismo plazo y cortacircuitos que <see cref="AgregarClienteDeServicio"/>, pero <b>sin</b> el manejador de credenciales
    /// (adjuntaría la credencial interna de servicio a un tercero) ni el del token del usuario, y quitando toda cabecera interna (el <c>Authorization</c> que pone quien llama, la llave del proveedor, sí pasa); <b>sin reintentos</b> aunque <paramref name="opciones"/> los pida; sin seguir redirecciones; sin cookies;
    /// sin los registros del cliente HTTP (la telemetría de la resiliencia solo anota el evento, nunca el cuerpo ni las cabeceras); sin propagar el contexto de trazas al tercero; y con el tope de
    /// <see cref="MaximoDeRespuestaDeProveedor"/> bytes en la respuesta, también leída por flujo. El plazo cubre también la lectura del cuerpo cuando se carga entero. Por omisión, es el del proveedor del modelo de lenguaje
    /// (30 segundos).
    /// </summary>
    public static IHttpClientBuilder AgregarClienteDeProveedorExterno(
        this IServiceCollection servicios,
        string nombre,
        Uri direccion,
        OpcionesDelClienteDeServicio? opciones = null)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        ArgumentNullException.ThrowIfNull(direccion);
        var configuracion = (opciones ?? OpcionesDelClienteDeServicio.ParaLaClase(ClaseDeDependencia.ProveedorDeLlm)) with { ReintentosMaximos = 0 };

        var cliente = servicios.AddHttpClient(nombre, http =>
        {
            http.BaseAddress = direccion;

            // El plazo de la resiliencia termina al llegar las cabeceras; este cubre también un cuerpo que llega despacio.
            http.Timeout = configuracion.Espera;
        });
        cliente.RemoveAllLoggers();
        cliente.AddResilienceHandler($"proveedor-{nombre}", constructor => Configurar(constructor, configuracion));
        cliente.AddHttpMessageHandler(() => new SinCabecerasInternasHandler());
        cliente.AddHttpMessageHandler(() => new LimiteDeRespuestaHandler(MaximoDeRespuestaDeProveedor));

        // Sin descompresión automática: el tope cuenta los bytes que llegan, y una respuesta comprimida no puede inflarse por encima de él.
        cliente.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(5),

            // Sin traceparent, tracestate, Request-Id ni baggage: el tercero no recibe identificadores con los que cruzar sus registros con los nuestros.
            ActivityHeadersPropagator = DistributedContextPropagator.CreateNoOutputPropagator(),
        });
        return cliente;
    }

    /// <summary>Reintenta solo lo idempotente: lo que la solicitud declare de sí misma (con clave de idempotencia, sí; <see cref="OpcionesDeLaSolicitudDeServicio.SinReintentos"/>, no) y, si no declara nada, los métodos que el protocolo define así.</summary>
    internal static bool EsIdempotente(HttpRequestMessage solicitud) =>
        solicitud.Options.TryGetValue(OpcionesDeLaSolicitudDeServicio.Idempotente, out var idempotente)
            ? idempotente
            : solicitud.Method == HttpMethod.Get
                || solicitud.Method == HttpMethod.Head
                || solicitud.Method == HttpMethod.Options
                || solicitud.Method == HttpMethod.Put
                || solicitud.Method == HttpMethod.Delete;

    /// <summary>
    /// Lo que se reintenta y cuenta para abrir el cortacircuitos: las fallas pasajeras <b>salvo el 429</b>. Un límite de uso es la respuesta a quien pidió, con su espera (SEG-07): repetirlo la haría vencer el plazo y llegaría como «no disponible», y cortar por él
    /// dejaría sin el servicio a todos los demás.
    /// </summary>
    private static bool EsFallaPasajera(Outcome<HttpResponseMessage> resultado) =>
        resultado.Result?.StatusCode != HttpStatusCode.TooManyRequests && HttpClientResiliencePredicates.IsTransient(resultado);

    /// <summary>El plazo, los reintentos (si los hay) y el cortacircuitos comunes de los clientes entre servicios y hacia proveedores externos.</summary>
    private static void Configurar(ResiliencePipelineBuilder<HttpResponseMessage> constructor, OpcionesDelClienteDeServicio opciones)
    {
        constructor.AddTimeout(opciones.Espera);

        if (opciones.ReintentosMaximos > 0)
        {
            constructor.AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = opciones.ReintentosMaximos,
                Delay = opciones.RetrasoDelReintento,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = argumentos =>
                {
                    var solicitud = argumentos.Context.GetRequestMessage();
                    return ValueTask.FromResult(solicitud is not null && EsIdempotente(solicitud) && EsFallaPasajera(argumentos.Outcome));
                },
            });
        }

        constructor.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
        {
            MinimumThroughput = opciones.LlamadasMinimasParaCortar,
            FailureRatio = opciones.ProporcionDeFallosParaCortar,
            SamplingDuration = opciones.VentanaDeMedicion,
            BreakDuration = opciones.DuracionDelCorte,
            ShouldHandle = argumentos => ValueTask.FromResult(EsFallaPasajera(argumentos.Outcome)),
        });

        // Con reintentos, el plazo total se reparte entre los intentos; sin reintentos, el único intento tiene todo el plazo (la consulta de auditoría acepta 9 segundos y corta a los 10, AUD-18).
        constructor.AddTimeout(opciones.ReintentosMaximos > 0 ? TimeSpan.FromTicks(Math.Max(opciones.Espera.Ticks / 2, TimeSpan.TicksPerMillisecond)) : opciones.Espera);
    }
}
