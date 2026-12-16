using System.Globalization;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Plataforma.Interno;
using BabelHub.Ecommerce.Domain.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using BabelHub.Shared.Contratos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StackExchange.Redis;

namespace BabelHub.Ecommerce.Infrastructure.Composicion;

/// <summary>El verificador de persona nulo del ensayo y de la restauración: nunca llama a Cloudflare y responde <see cref="ResultadoDeVerificacionDePersona.NoDisponible"/>.</summary>
public sealed class VerificadorDePersonaNulo : IVerificadorDePersona
{
    public Task<ResultadoDeVerificacionDePersona> Verificar(string token, string accion, CancellationToken cancelacion = default) => Task.FromResult(ResultadoDeVerificacionDePersona.NoDisponible);
}

/// <summary>
/// El Redis dedicado de contadores del E-commerce (SEG-26): la dirección <c>host:puerto</c>, el usuario ACL restringido <c>limites</c> y su contraseña (<c>BABELHUB__Seguridad__ClaveDeRedisDeLimites</c>); con TLS en el despliegue.
/// Sin él (solo fuera de producción) los límites usan el contador local por instancia.
/// </summary>
public sealed record OpcionesDelRedisDeLimites(string Direccion, ValorSecreto Clave, bool ConTls = false, string Usuario = "limites")
{
    public override string ToString() => "[configuración del Redis de límites]";
}

/// <summary>
/// Los límites por cliente del asistente de compra (<c>asistente-compra-ia</c> D09, ASI-09): 10 consultas por minuto y 100 en 24 horas deslizantes por defecto, ajustables con <c>Asistente:Limites:PorMinuto</c> y
/// <c>Asistente:Limites:PorDia</c>. La ventana y el comportamiento de las políticas no cambian: solo el máximo.
/// </summary>
public sealed record OpcionesDeLimitesDelAsistente(int PorMinuto = 10, int PorDia = 100)
{
    public const string RutaPorMinuto = "Asistente:Limites:PorMinuto";

    public const string RutaPorDia = "Asistente:Limites:PorDia";

    /// <summary>Lee los dos valores; uno ausente queda con su valor por defecto y uno que no es un entero positivo se rechaza nombrando la variable (nunca su valor).</summary>
    public static OpcionesDeLimitesDelAsistente Leer(IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        var porDefecto = new OpcionesDeLimitesDelAsistente();
        var problemas = new List<string>();
        var porMinuto = Entero(configuracion, RutaPorMinuto, porDefecto.PorMinuto, problemas);
        var porDia = Entero(configuracion, RutaPorDia, porDefecto.PorDia, problemas);
        return problemas.Count == 0 ? new OpcionesDeLimitesDelAsistente(porMinuto, porDia) : throw new ArgumentException(string.Join("; ", problemas));
    }

    /// <summary>Las políticas con los máximos del asistente ajustados; las demás quedan igual.</summary>
    public IEnumerable<PoliticaDeLimite> Aplicar(IEnumerable<PoliticaDeLimite> politicas)
    {
        ArgumentNullException.ThrowIfNull(politicas);
        return politicas.Select(p =>
            p.Nombre == PoliticasDeSeguridad.AsistentePorClienteMinuto.Nombre ? p.ConMaximo(PorMinuto)
            : p.Nombre == PoliticasDeSeguridad.AsistentePorClienteDia.Nombre ? p.ConMaximo(PorDia)
            : p);
    }

    private static int Entero(IConfiguration configuracion, string ruta, int porDefecto, List<string> problemas)
    {
        var texto = configuracion[ruta];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return porDefecto;
        }

        if (int.TryParse(texto.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var valor) && valor > 0)
        {
            return valor;
        }

        problemas.Add($"{LectorDeSecretos.Variable(ruta)}: debe ser un número entero positivo");
        return porDefecto;
    }
}

/// <summary>
/// La plataforma del E-commerce (COMP-1; SEG-05, SEG-15, SEG-26, SEG-32): la unidad de trabajo sobre PostgreSQL, el reloj y el actor, la huella, la matriz de alcances con las operaciones que declaran los módulos (rechazo por defecto),
/// el autorizador de las llamadas de servicio y el resolutor del origen, el catálogo de políticas y el control de límites (Redis con el motor local de respaldo para los generales; sin Redis, solo fuera de producción, el local). Vive en la
/// composición porque une piezas de Plataforma que ningún otro proyecto debe ver por dentro. Necesita ya registrados <see cref="IOrigenDeSolicitud"/> y <see cref="IPublicadorDeEventosDeSeguridad"/> (Auditoría).
/// </summary>
public static class ComposicionDeLaPlataformaDelEcommerce
{
    public static IServiceCollection AgregarPlataformaDelEcommerce(
        this IServiceCollection servicios,
        NpgsqlDataSource aplicacion,
        ConfiguracionDeSeguridad seguridad,
        OpcionesDeTurnstile turnstile,
        bool conLlamadasReales,
        IEnumerable<(OperacionDeServicio Operacion, AlcanceDeServicio Alcance)> declaraciones,
        OpcionesDelRedisDeLimites? redis,
        OpcionesDeLimitesDelAsistente? limitesDelAsistente = null)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(aplicacion);
        ArgumentNullException.ThrowIfNull(seguridad);
        ArgumentNullException.ThrowIfNull(declaraciones);

        servicios.AddSingleton<IReloj, RelojDelSistema>();
        servicios.AddSingleton(aplicacion);
        servicios.AddSingleton(sp => new UnidadDeTrabajoPostgres(sp.GetRequiredService<NpgsqlDataSource>()));
        servicios.AddSingleton<IUnidadDeTrabajo>(sp => sp.GetRequiredService<UnidadDeTrabajoPostgres>());
        servicios.AddSingleton<IConexionDeLaUnidadDeTrabajo>(sp => sp.GetRequiredService<UnidadDeTrabajoPostgres>());
        servicios.AddSingleton<IRegistroDeTrabajosDeFondo>(sp => new RegistroDeTrabajosDeFondoPostgres(sp.GetRequiredService<UnidadDeTrabajoPostgres>()));
        servicios.AddSingleton<ICalculadorDeHuella>(new CalculadorDeHuellaHmac(seguridad.Huella));
        servicios.AddSingleton(seguridad.CredencialesDeEntrada);
        servicios.AddSingleton(seguridad.CredencialesDeSalida);

        var matriz = new MatrizDeAlcances(declaraciones);
        servicios.AddSingleton<IMatrizDeAlcancesDeServicio>(matriz);
        servicios.AddSingleton(new CatalogoDePoliticas((limitesDelAsistente ?? new OpcionesDeLimitesDelAsistente()).Aplicar(PoliticasDeSeguridad.Todas.Concat(PoliticasDeSeguridad.Generales))));
        servicios.AddScoped<IAutorizadorDeLlamadasDeServicio>(sp => new AutorizarLlamadaDeServicio(
            matriz, sp.GetRequiredService<IActorActual>(), sp.GetRequiredService<IOrigenDeSolicitud>(), sp.GetRequiredService<IPublicadorDeEventosDeSeguridad>(), sp.GetRequiredService<IReloj>()));
        servicios.AddScoped<IResolutorDeOrigenDeServicio>(sp => new ResolverOrigenDeLlamadaDeServicio(
            sp.GetRequiredService<ICalculadorDeHuella>(), sp.GetRequiredService<IPublicadorDeEventosDeSeguridad>(), sp.GetRequiredService<IReloj>()));

        var local = new MotorDeLimitesLocal();
        // Una sola conexión perezosa al almacén de contadores, compartida por el motor y el contador del gasto del asistente (asistente-compra-ia D08).
        if (redis is not null)
        {
            servicios.AddSingleton(new ConexionDelAlmacenDeContadores(() => ConectarRedis(redis)));
        }

        servicios.AddSingleton<IMotorDeLimites>(sp => redis is null ? local : new MotorDeLimitesRedis(sp.GetRequiredService<ConexionDelAlmacenDeContadores>().Conexion, new OpcionesDeMotorRedis()));
        servicios.AddScoped<IControlDeLimites>(sp => new EvaluarLimite(
            sp.GetRequiredService<CatalogoDePoliticas>(), sp.GetRequiredService<IMotorDeLimites>(), local, sp.GetRequiredService<IOrigenDeSolicitud>(), sp.GetRequiredService<IPublicadorDeEventosDeSeguridad>(), sp.GetRequiredService<IReloj>()));

        // Las entradas de integración (firma HMAC de proveedor, marca de tiempo, deduplicación): sin ningún proveedor habilitado todo se rechaza como «proveedor desconocido»; «mercadopago» se agrega cuando se configura su secreto de avisos.
        // El de Mercado Pago firma un manifiesto propio (PAG-19, PAG-60): su verificador atiende solo a «mercadopago» y pasa cualquier otro proveedor al genérico.
        servicios.AddSingleton<IVerificadorDeFirma>(new VerificadorDeFirmaDeMercadoPago(seguridad.Integraciones, new VerificadorDeFirmaHmac(seguridad.Integraciones)));
        servicios.AddSingleton<IAlmacenDeEntradasProcesadas>(sp => new AlmacenDeEntradasProcesadas(sp.GetRequiredService<UnidadDeTrabajoPostgres>()));
        var conAvisosDeMercadoPago = seguridad.Integraciones.SecretosDe(VerificadorDeFirmaDeMercadoPago.Proveedor) is not null;
        servicios.AddSingleton(new AvisosDeMercadoPagoHabilitados(conAvisosDeMercadoPago));
        servicios.AddSingleton(new OpcionesDeEntradasDeIntegracion(conAvisosDeMercadoPago ? [VerificadorDeFirmaDeMercadoPago.Proveedor] : []));
        servicios.AddScoped<IProcesadorDeEntradasDeIntegracion, ProcesarEntradaDeIntegracion>();

        // La verificación de persona (Turnstile, SEG-31): solo en el modo normal llama a Cloudflare; en el ensayo y al restaurar el verificador es el nulo y responde «no disponible» (falla cerrado).
        servicios.AddSingleton(new OpcionesDeVerificacionDePersona());
        servicios.AddSingleton(new OpcionesDeDependencias());
        servicios.AddSingleton<IDependenciasExternas>(sp => new DependenciasExternas(sp.GetRequiredService<OpcionesDeDependencias>()));
        servicios.AddHttpClient("turnstile", cliente =>
            {
                // El destino es fijo (nunca viene de un dato): la verificación del token en el servidor de Cloudflare.
                cliente.BaseAddress = new Uri(VerificadorTurnstile.UrlDeVerificacion);
                cliente.Timeout = TimeSpan.FromSeconds(10);
            }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(5) });
        if (conLlamadasReales)
        {
            servicios.AddSingleton<IVerificadorDePersona>(sp => new VerificadorTurnstile(sp.GetRequiredService<IHttpClientFactory>().CreateClient("turnstile"), turnstile, sp.GetRequiredService<IDependenciasExternas>()));
        }
        else
        {
            servicios.AddSingleton<IVerificadorDePersona, VerificadorDePersonaNulo>();
        }

        servicios.AddScoped<IExigenciaDeVerificacionDePersona, ExigirVerificacionDePersona>();
        return servicios;
    }

    /// <summary>La conexión al Redis de contadores: sin reintentos infinitos al arrancar (un Redis caído es «no disponible» del motor, SEG-26, no un arranque bloqueado) y con el usuario restringido.</summary>
    private static IConnectionMultiplexer ConectarRedis(OpcionesDelRedisDeLimites redis)
    {
        var opciones = ConfigurationOptions.Parse(redis.Direccion);
        opciones.User = redis.Usuario;
        var clave = redis.Clave.Revelar();
        opciones.Password = clave;
        opciones.Ssl = redis.ConTls;
        opciones.AbortOnConnectFail = false;
        opciones.ConnectTimeout = 2000;
        opciones.SyncTimeout = 2000;
        return ConnectionMultiplexer.Connect(opciones);
    }
}
