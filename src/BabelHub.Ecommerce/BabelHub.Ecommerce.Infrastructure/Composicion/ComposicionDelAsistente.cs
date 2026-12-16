using System.Globalization;
using BabelHub.Ecommerce.Application.Asistente;
using BabelHub.Ecommerce.Application.Asistente.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Asistente;
using BabelHub.Ecommerce.Infrastructure.Asistente;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BabelHub.Ecommerce.Infrastructure.Composicion;

/// <summary>El adaptador del proveedor del asistente (D11).</summary>
public enum AdaptadorDelAsistente
{
    /// <summary>Por omisión, y siempre en Restauracion y Ensayo: el asistente queda apagado («no disponible»).</summary>
    Nulo,

    /// <summary>Solo Development y Test: el proveedor simulado (T11).</summary>
    Simulado,

    /// <summary>El proveedor real (D07), tras la compuerta de D12: llave, transferencia autorizada y host constante.</summary>
    Claude,
}

/// <summary>Lo que quedó compuesto, para la Api: el adaptador elegido y si el asistente está encendido (el descriptor <c>IAdaptadorSaliente</c> y el panel lo leen de aquí).</summary>
public sealed record AsistenteCompuesto(AdaptadorDelAsistente Adaptador, bool Activo)
{
    public bool EsNulo => Adaptador == AdaptadorDelAsistente.Nulo;
}

/// <summary>Una configuración del asistente inválida: nombra la variable, nunca su valor.</summary>
public sealed class ConfiguracionDelAsistenteInvalidaException(string mensaje) : InvalidOperationException(mensaje);

/// <summary>
/// La composición del asistente de compra (T14, D11). Configuración (<c>Asistente:*</c>, en el entorno como <c>BABELHUB__Asistente__*</c>):
/// <list type="bullet">
/// <item><c>Adaptador</c>: <c>Nulo</c> (por omisión), <c>Simulado</c> (solo Development y Test) o <c>Claude</c>; en los modos que prohíben llamadas reales siempre es el nulo.</item>
/// <item><c>Activo</c>: falso apaga el asistente (ASI-25); rige al reiniciar. Con el nulo también queda apagado.</item>
/// <item><c>Claude</c> exige <c>Credencial:Llave</c> (solo en el entorno), <c>TransferenciaAutorizada = true</c> (D12) y usa el host constante; solo Development y Test pueden
/// cambiarlo con <c>Host</c>. <c>Modelo</c> es opcional (<c>claude-haiku-5-5</c>).</item>
/// <item><c>Gasto:TopeEnDolares</c> y <c>Gasto:Precio*</c> (por millón de tokens) son opcionales (D08). El contador del gasto va en el almacén de contadores; sin él, solo
/// Development y Test usan uno en memoria.</item>
/// </list>
/// Un problema de configuración impide arrancar nombrando la variable (nunca su valor).
/// </summary>
public static class ComposicionDelAsistente
{
    public const string RutaDelAdaptador = "Asistente:Adaptador";
    public const string RutaActivo = "Asistente:Activo";
    public const string RutaDeLaLlave = "Asistente:Credencial:Llave";
    public const string RutaDeLaTransferencia = "Asistente:TransferenciaAutorizada";
    public const string RutaDelHost = "Asistente:Host";
    public const string RutaDelModelo = "Asistente:Modelo";
    public const string RutaDelModoSimulado = "Asistente:Simulado:Modo";
    public const string RutaDeLaDemoraSimulada = "Asistente:Simulado:DemoraEnSegundos";
    public const string RutaDelTope = "Asistente:Gasto:TopeEnDolares";

    /// <summary>El nombre del cliente HTTP hacia el proveedor (D16).</summary>
    public const string ClienteHttp = "asistente-proveedor";

    private static readonly string[] EntornosDeDesarrollo = ["Development", "Test"];

    /// <param name="sinLlamadasReales">Los modos <c>Restauracion</c> y <c>Ensayo</c>: el adaptador es siempre el nulo.</param>
    /// <param name="conAlmacenDeContadores">Si la plataforma registró la conexión al almacén de contadores (<see cref="ConexionDelAlmacenDeContadores"/>).</param>
    public static AsistenteCompuesto AgregarAsistente(
        this IServiceCollection servicios,
        IConfiguration configuracion,
        string entorno,
        bool sinLlamadasReales,
        bool conAlmacenDeContadores)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);
        var desarrollo = EntornosDeDesarrollo.Contains(entorno, StringComparer.Ordinal);
        var adaptador = sinLlamadasReales ? AdaptadorDelAsistente.Nulo : LeerAdaptador(configuracion[RutaDelAdaptador]);
        var activo = adaptador != AdaptadorDelAsistente.Nulo && LeerBooleano(configuracion[RutaActivo], RutaActivo, porOmision: true);
        var opciones = new OpcionesDelAsistente
        {
            Activo = activo,
            TopeDiario = LeerTope(configuracion),
            Precios = LeerPrecios(configuracion),
        };

        servicios.AddSingleton(opciones);
        servicios.AddSingleton(new LimitadorDeConsultasAlModelo(opciones.MaximoDeConsultasSimultaneas, opciones.MaximoDeConsultasPorCliente));
        servicios.AddSingleton<AvisoDelTopeDiario>();
        servicios.AddSingleton<EstadoDelCatalogoCompacto>();
        servicios.AddScoped<CatalogoCompactoDelAsistente>();
        servicios.AddSingleton<IAyudaDelAsistente, AyudaEmbebidaDelAsistente>();
        servicios.AddSingleton<IRegistroDelAsistente, RegistroDelAsistenteEnElLog>();
        servicios.AddScoped<ArmarLasFichas>();
        servicios.AddScoped<FlujoDeLaConsulta>();
        servicios.AddScoped<IAsistenteDeCompra, ConsultarAlAsistente>();

        if (conAlmacenDeContadores)
        {
            servicios.AddSingleton<IContadorDeGastoDelAsistente>(sp => new RedisContadorDeGastoDelAsistente(sp.GetRequiredService<ConexionDelAlmacenDeContadores>().Conexion, sp.GetRequiredService<IReloj>()));
        }
        else if (desarrollo || !activo)
        {
            // Sin almacén: solo en desarrollo y pruebas (se pierde al reiniciar), o con el asistente apagado, que nunca lo usa.
            servicios.AddSingleton<IContadorDeGastoDelAsistente, MemoriaContadorDeGastoDelAsistente>();
        }
        else
        {
            throw new ConfiguracionDelAsistenteInvalidaException($"{RutaDelAdaptador}: el asistente encendido fuera de Development y Test necesita el almacén de contadores para medir el gasto (D08).");
        }

        switch (adaptador)
        {
            case AdaptadorDelAsistente.Simulado:
                if (!desarrollo)
                {
                    throw new ConfiguracionDelAsistenteInvalidaException($"{LectorDeSecretos.Variable(RutaDelAdaptador)}: el proveedor simulado solo corre en Development y Test, no en {entorno}.");
                }

                servicios.AddSingleton(new OpcionesDelProveedorSimulado
                {
                    Modo = LeerModoSimulado(configuracion[RutaDelModoSimulado]),
                    Demora = TimeSpan.FromSeconds(LeerEntero(configuracion[RutaDeLaDemoraSimulada], RutaDeLaDemoraSimulada, porOmision: 30)),
                });
                servicios.AddSingleton<IProveedorDeLenguaje, SimuladoProveedorDeLenguaje>();
                break;
            case AdaptadorDelAsistente.Claude:
                var claude = LeerClaude(configuracion, desarrollo);
                servicios.AgregarClienteDeProveedorExterno(ClienteHttp, claude.HostEfectivo);
                servicios.AddSingleton(claude);
                servicios.AddScoped<IProveedorDeLenguaje>(sp => new ClaudeProveedorDeLenguaje(
                    FabricaDelClienteDeClaude.Crear(claude, sp.GetRequiredService<IHttpClientFactory>().CreateClient(ClienteHttp)),
                    claude));
                break;
            default:
                servicios.AddSingleton<IProveedorDeLenguaje, NuloProveedorDeLenguaje>();
                break;
        }

        return new AsistenteCompuesto(adaptador, activo);
    }

    private static AdaptadorDelAsistente LeerAdaptador(string? valor) => valor?.Trim() switch
    {
        null or "" or "Nulo" => AdaptadorDelAsistente.Nulo,
        "Simulado" => AdaptadorDelAsistente.Simulado,
        "Claude" => AdaptadorDelAsistente.Claude,
        _ => throw new ConfiguracionDelAsistenteInvalidaException($"{LectorDeSecretos.Variable(RutaDelAdaptador)}: debe ser «Nulo», «Simulado» o «Claude».")
    };

    private static OpcionesDeClaude LeerClaude(IConfiguration configuracion, bool desarrollo)
    {
        var problemas = new List<string>();
        var llave = configuracion[RutaDeLaLlave];
        if (string.IsNullOrWhiteSpace(llave))
        {
            problemas.Add($"{LectorDeSecretos.Variable(RutaDeLaLlave)}: falta la llave del proveedor del asistente.");
        }

        if (!LeerBooleano(configuracion[RutaDeLaTransferencia], RutaDeLaTransferencia, porOmision: false))
        {
            problemas.Add($"{LectorDeSecretos.Variable(RutaDeLaTransferencia)}: el proveedor real exige la transferencia autorizada (D12).");
        }

        Uri? host = null;
        if (configuracion[RutaDelHost] is { Length: > 0 } texto)
        {
            if (!desarrollo)
            {
                problemas.Add($"{LectorDeSecretos.Variable(RutaDelHost)}: el host del proveedor es constante fuera de Development y Test.");
            }
            else if (!Uri.TryCreate(texto, UriKind.Absolute, out host) || host.Scheme is not ("http" or "https"))
            {
                problemas.Add($"{LectorDeSecretos.Variable(RutaDelHost)}: no es una dirección http(s) válida.");
            }
        }

        var modelo = configuracion[RutaDelModelo] is { Length: > 0 } m ? m.Trim() : OpcionesDeClaude.ModeloPorOmision;
        if (problemas.Count > 0)
        {
            throw new ConfiguracionDelAsistenteInvalidaException(string.Join(" ", problemas));
        }

        return new OpcionesDeClaude(new ValorSecreto(llave!), modelo, host);
    }

    private static ModoDelProveedorSimulado LeerModoSimulado(string? valor) =>
        string.IsNullOrWhiteSpace(valor)
            ? ModoDelProveedorSimulado.Normal
            : Enum.TryParse<ModoDelProveedorSimulado>(valor.Trim(), ignoreCase: false, out var modo) && Enum.IsDefined(modo)
                ? modo
                : throw new ConfiguracionDelAsistenteInvalidaException($"{LectorDeSecretos.Variable(RutaDelModoSimulado)}: no es un modo del proveedor simulado.");

    private static CostoDeConsulta LeerTope(IConfiguration configuracion) =>
        CostoDeConsulta.DeDolares(LeerDecimal(configuracion[RutaDelTope], RutaDelTope, porOmision: 2m));

    private static PreciosDelModelo LeerPrecios(IConfiguration configuracion)
    {
        var porOmision = new OpcionesDelAsistente().Precios;
        return new PreciosDelModelo(
            LeerDecimal(configuracion["Asistente:Gasto:PrecioDeEntrada"], "Asistente:Gasto:PrecioDeEntrada", porOmision.Entrada),
            LeerDecimal(configuracion["Asistente:Gasto:PrecioDeEscrituraDeCache"], "Asistente:Gasto:PrecioDeEscrituraDeCache", porOmision.EscrituraDeCache),
            LeerDecimal(configuracion["Asistente:Gasto:PrecioDeLecturaDeCache"], "Asistente:Gasto:PrecioDeLecturaDeCache", porOmision.LecturaDeCache),
            LeerDecimal(configuracion["Asistente:Gasto:PrecioDeSalida"], "Asistente:Gasto:PrecioDeSalida", porOmision.Salida));
    }

    private static decimal LeerDecimal(string? valor, string ruta, decimal porOmision) =>
        string.IsNullOrWhiteSpace(valor)
            ? porOmision
            : decimal.TryParse(valor.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var numero) && numero >= 0
                ? numero
                : throw new ConfiguracionDelAsistenteInvalidaException($"{LectorDeSecretos.Variable(ruta)}: debe ser un número no negativo con punto decimal.");

    private static int LeerEntero(string? valor, string ruta, int porOmision) =>
        string.IsNullOrWhiteSpace(valor)
            ? porOmision
            : int.TryParse(valor.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var numero) && numero > 0
                ? numero
                : throw new ConfiguracionDelAsistenteInvalidaException($"{LectorDeSecretos.Variable(ruta)}: debe ser un entero positivo.");

    private static bool LeerBooleano(string? valor, string ruta, bool porOmision) =>
        string.IsNullOrWhiteSpace(valor)
            ? porOmision
            : bool.TryParse(valor.Trim(), out var si)
                ? si
                : throw new ConfiguracionDelAsistenteInvalidaException($"{LectorDeSecretos.Variable(ruta)}: debe ser «true» o «false».");
}

/// <summary>El registro técnico del asistente (D14) en el registro de la aplicación: identificador aleatorio, intención, resultado, duración, tokens y costo; nunca textos ni el cliente.</summary>
internal sealed partial class RegistroDelAsistenteEnElLog(ILogger<RegistroDelAsistenteEnElLog> registro) : IRegistroDelAsistente
{
    public void Registrar(RegistroDeConsultaAlAsistente r)
    {
        ArgumentNullException.ThrowIfNull(r);
        try
        {
            Consulta(registro, r.Id, r.Intencion?.ToString() ?? "-", r.Resultado, (long)r.Duracion.TotalMilliseconds,
                r.Consumo?.Entrada ?? 0, r.Consumo?.EscrituraDeCache ?? 0, r.Consumo?.LecturaDeCache ?? 0, r.Consumo?.Salida ?? 0, r.Costo?.Microdolares ?? 0);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // El registro técnico nunca interrumpe una respuesta.
        }
    }

    [LoggerMessage(EventId = 7100, Level = LogLevel.Information,
        Message = "Asistente: consulta {Id} intención {Intencion} resultado {Resultado} en {DuracionMs} ms; tokens entrada {Entrada}, caché escrita {CacheEscrita}, caché leída {CacheLeida}, salida {Salida}; costo {Microdolares} µUS$")]
    private static partial void Consulta(ILogger registro, Guid id, string intencion, string resultado, long duracionMs, long entrada, long cacheEscrita, long cacheLeida, long salida, long microdolares);
}
