using System.Security.Cryptography;
using System.Text;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.Ecommerce.Api.Asistente;

/// <summary>Si el asistente está encendido (ASI-25): lo decide la composición al arrancar (apagado por configuración o con el proveedor nulo, D11).</summary>
public sealed record ConfiguracionDelPanelDelAsistente(bool Activo);

/// <summary>Qué muestra el panel al pintarse (D13 y la maqueta aprobada); los demás estados los pinta <c>asistente.js</c> según el código de la respuesta.</summary>
public enum EstadoDelPanel
{
    /// <summary>La pantalla no lleva el asistente: checkout, pago, ingreso, aceptación de textos, contacto (ASI-26) o la gestión.</summary>
    Oculto,

    /// <summary>Sin sesión: la invitación a ingresar con una cuenta de cliente (ASI-19).</summary>
    Visitante,

    /// <summary>Una cuenta del personal: la misma invitación (ASI-19).</summary>
    Personal,

    /// <summary>La cuenta debe aceptar la versión vigente de los textos (ASI-32).</summary>
    TextosPendientes,

    /// <summary>Apagado por configuración (ASI-25).</summary>
    Apagado,

    /// <summary>Un cliente con los textos al día: el panel con el campo de consulta.</summary>
    Cliente,
}

/// <summary>
/// Lo que la Presentación decide del panel del asistente, sin reglas de negocio: dónde se muestra (ASI-26), qué estado pinta al cargarse y la <b>marca de la sesión</b>
/// (D13): la huella con propósito exclusivo del identificador de la sesión que guarda el servidor (el SHA-256 del valor de la cookie), nunca la cookie ni la cuenta. El
/// navegador la guarda junto a la conversación y la Api la compara en cada consulta; durante la rotación de la clave se acepta también la anterior.
/// </summary>
public sealed class PanelDelAsistenteWeb(ICalculadorDeHuella huellas, OpcionesDelHostWeb host, ConfiguracionDelPanelDelAsistente configuracion)
{
    public const string PropositoDeLaMarca = "asistente-marca-de-sesion";

    /// <summary>Las rutas de la tienda sin el botón (ASI-26, COM-06): por prefijo de segmento. La página <c>/asistente</c> dibuja el panel completo en su lugar.</summary>
    public static readonly IReadOnlyList<string> RutasSinElBoton =
        ["/checkout", "/ingreso", "/registro", "/recuperacion", "/verificacion", "/textos/aceptar", "/contacto", "/asistente"];

    public bool Activo => configuracion.Activo;

    public static bool OcultaElBoton(PathString ruta) => RutasSinElBoton.Any(r => ruta.StartsWithSegments(r, StringComparison.OrdinalIgnoreCase));

    /// <summary>El estado inicial del panel para esta página (sin decidir si se muestra el botón).</summary>
    public EstadoDelPanel Estado(HttpContext contexto, ModeloBaseDePagina pagina)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(pagina);
        if (pagina.Area != AreaDeLaPagina.Tienda || pagina.EnLaGestion)
        {
            return EstadoDelPanel.Oculto;
        }

        if (!configuracion.Activo)
        {
            return EstadoDelPanel.Apagado;
        }

        return contexto.ActorDeLaSolicitud() switch
        {
            null => EstadoDelPanel.Visitante,
            { Rol: not RolWeb.Cliente } => EstadoDelPanel.Personal,
            _ when pagina.TextosPendientes => EstadoDelPanel.TextosPendientes,
            _ => EstadoDelPanel.Cliente,
        };
    }

    /// <summary>La marca de la sesión de esta solicitud (con la clave actual), o <see langword="null"/> sin una sesión asegurada.</summary>
    public string? Marca(HttpContext contexto) => Marcas(contexto).FirstOrDefault();

    /// <summary>Si <paramref name="enviada"/> es la marca de esta sesión (con la clave actual o, durante la rotación, la anterior), comparada en tiempo constante.</summary>
    public bool Coincide(HttpContext contexto, string? enviada)
    {
        if (string.IsNullOrEmpty(enviada) || enviada.Length > 200)
        {
            return false;
        }

        var bytes = Encoding.UTF8.GetBytes(enviada);
        return Marcas(contexto).Any(m => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(m), bytes));
    }

    private IEnumerable<string> Marcas(HttpContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        if (contexto.ActorDeLaSolicitud() is null || CookieDeSesionWeb.Leer(contexto.Request, host.Host) is not { } cookie)
        {
            return [];
        }

        var identificador = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(cookie)));
        return huellas.DeSujetoEnRotacion(identificador, PropositoDeLaMarca).Select(h => h.Valor);
    }
}

/// <summary>Lo que dibuja el panel: su estado inicial, la marca de la sesión (solo para un cliente) y si va a página completa.</summary>
public sealed record PanelDelAsistenteVista(EstadoDelPanel Estado, string? Marca, bool APaginaCompleta);

/// <summary>La comprobación de arranque de la lista cerrada de enlaces del asistente (ASI-12, plan §6): cada ruta debe coincidir con una pantalla <c>GET</c> mapeada.</summary>
public static class RutasDelAsistente
{
    /// <summary>La ruta de la consulta: si está mapeada, la tienda sirve el asistente.</summary>
    public const string Ruta = "/asistente/consultas";

    public static void Validar(IEnumerable<Endpoint> endpoints) => Validar(endpoints, Application.Asistente.PantallasDelAsistente.Rutas);

    public static void Validar(IEnumerable<Endpoint> endpoints, IEnumerable<string> rutas)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(rutas);
        var mapeados = endpoints.OfType<RouteEndpoint>().ToList();

        // Solo donde la tienda mapea el asistente: un anfitrión sin sus pantallas (la gestión, un anfitrión de prueba) no tiene enlaces que comprobar.
        if (!mapeados.Any(e => string.Equals("/" + (e.RoutePattern.RawText ?? string.Empty).TrimStart('/'), Ruta, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var plantillas = mapeados
            .Where(e => e.Metadata.GetMetadata<IHttpMethodMetadata>() is { } metodos && metodos.HttpMethods.Contains(HttpMethods.Get, StringComparer.OrdinalIgnoreCase))
            .Select(e => "/" + (e.RoutePattern.RawText ?? string.Empty).TrimStart('/'))
            .ToList();
        var faltan = rutas.Where(r => !plantillas.Any(p => Coincide(p, r))).ToList();
        if (faltan.Count > 0)
        {
            throw new InvalidOperationException("La lista cerrada de enlaces del asistente tiene rutas que no son pantallas mapeadas: " + string.Join(", ", faltan));
        }
    }

    /// <summary>Una ruta concreta coincide con una plantilla si tienen los mismos segmentos y cada parámetro (<c>{…}</c>) acepta cualquier segmento.</summary>
    public static bool Coincide(string plantilla, string ruta)
    {
        var p = plantilla.Trim('/').Split('/');
        var r = ruta.Trim('/').Split('/');
        return p.Length == r.Length && p.Zip(r).All(x => (x.First.StartsWith('{') && x.First.EndsWith('}')) || string.Equals(x.First, x.Second, StringComparison.OrdinalIgnoreCase));
    }
}
