using BabelHub.Ecommerce.Api.Web.Acceso;
using BabelHub.Ecommerce.Api.Web.Contacto;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BabelHub.Ecommerce.Api.Web;

/// <summary>Los nombres de las cookies de preferencia (sin datos sensibles, D16).</summary>
public static class PreferenciasDeLaPagina
{
    public const string CookieDeSucursal = "bh-sucursal";

    private static readonly TimeSpan UnAnio = TimeSpan.FromDays(365);

    /// <summary>Las cookies de preferencia: de todo el sitio, solo por HTTPS, de un año y legibles por el script del tema.</summary>
    public static CookieOptions OpcionesDeCookie(TimeSpan? duracion = null) => new()
    {
        Path = "/",
        Secure = true,
        HttpOnly = false,
        SameSite = SameSiteMode.Lax,
        MaxAge = duracion ?? UnAnio,
        IsEssential = true,
    };
}

/// <summary>Los temas que la interfaz conoce; cualquier otro valor de la cookie se ignora.</summary>
public static class Temas
{
    public const string Claro = "babelhub";
    public const string Oscuro = "babelhub-dark";
    public const string Cookie = "bh-tema";

    public static string? Validar(string? valor) => valor is Claro or Oscuro ? valor : null;
}

/// <summary>
/// Arma la parte común del modelo de cada página: el tema recordado y el menú. El menú es provisional hasta que la sesión (WEB-1b) y el
/// módulo <c>Web</c> (<c>IMenuDeNavegacion</c>) lo entreguen ya filtrado por el rol y el alcance de quien mira (T15, T18).
/// </summary>
public sealed class ContextoDePagina(IHttpContextAccessor acceso, IPreferenciaDeSucursal sucursales, IMenuDeNavegacion? menu = null, DatosDeContacto? contacto = null, DireccionDelAccesoDelPersonal? personal = null, OpcionesDelHostWeb? anfitrion = null, ISucursalDelPersonal? sucursalDelPersonal = null)
{
    /// <summary>
    /// Clave de <c>HttpContext.Items</c> con la que la política de textos pendientes (T37) avisa a la página de que la persona debe aceptar
    /// los textos legales: <see cref="Completar{T}"/> la copia al modelo y los tag helpers de acciones dejan de ofrecer cambios y pagos.
    /// </summary>
    public const string ClaveTextosPendientes = "bh.textos-pendientes";

    /// <param name="conSucursales">Falso en la pantalla que no ofrece sucursales y no debe esperar al Inventario para pintarse (la portada, MUE-14).</param>
    public async Task<T> Completar<T>(T modelo, string titulo, AreaDeLaPagina area = AreaDeLaPagina.Tienda, CancellationToken cancelacion = default, bool conSucursales = true)
        where T : ModeloBaseDePagina
    {
        ArgumentNullException.ThrowIfNull(modelo);
        modelo.Titulo = titulo;
        var actor = acceso.HttpContext?.ActorDeLaSolicitud();
        modelo.EnLaGestion = anfitrion?.Host == HostWeb.Gestion;
        // En la gestión, las pantallas comunes (cuenta, textos, estados) se ven dentro del área del personal: con su insignia y su menú (hallazgo del 2026-11-28), no con el de la tienda, que ese host no sirve.
        modelo.Area = modelo.EnLaGestion && area == AreaDeLaPagina.Tienda && actor is { } delPersonal ? AreaDelPersonal(delPersonal.Rol) ?? area : area;
        modelo.Tema = Temas.Validar(acceso.HttpContext?.Request.Cookies[Temas.Cookie]);
        modelo.Menu = await MenuDe(modelo.Area, actor, cancelacion).ConfigureAwait(false);
        modelo.ContactoDelComercio = contacto;
        // «Acceso del personal» solo en la tienda y solo si está configurado: el mismo enlace para cualquiera (web-acceso ACC-10, ACC-11).
        modelo.AccesoDelPersonal = anfitrion?.Host == HostWeb.Tienda ? personal?.Enlace : null;
        modelo.TextosPendientes = acceso.HttpContext?.Items[ClaveTextosPendientes] is true;
        // La cabecera ofrece «Mi cuenta» y «Cerrar sesión» en toda página de quien tiene sesión, no solo en las que lo piden a mano (hallazgo del E2E de la sesión).
        modelo.HaySesion |= actor is not null;
        if (area == AreaDeLaPagina.Tienda && conSucursales)
        {
            // La lista de sucursales (la última conocida) para las pantallas que la ofrecen. La preferida ya no se lee aquí: solo preselecciona en la ficha (WEB-16).
            var elegibles = await sucursales.Resolver(null, cancelacion).ConfigureAwait(false);
            modelo.Sucursales = [.. elegibles.Sucursales.Select(s => new SucursalElegible(s.Codigo, s.Nombre))];
        }

        return modelo;
    }

    /// <summary>
    /// El menú del área para quien mira (WEB-02): lo decide el módulo <c>Web</c> por el rol de la sesión (visitante si no hay). La administración central ve su menú también en las pantallas de logística que puede abrir; el encargado, con el código
    /// de <b>su</b> sucursal (el de su credencial; si no se puede traducir, el de la ruta). Se marca activa la opción de la pantalla en curso. Sin el módulo registrado no hay menú.
    /// </summary>
    private async Task<List<ItemDeMenu>> MenuDe(AreaDeLaPagina area, ActorVerificado? actor, CancellationToken cancelacion)
    {
        if (menu is null)
        {
            return [];
        }

        var rol = actor?.Rol ?? RolWeb.Visitante;
        var areaWeb = area switch
        {
            AreaDeLaPagina.Sucursal when rol == RolWeb.AdministradorCentral => AreaWeb.Administracion,
            AreaDeLaPagina.Sucursal => AreaWeb.Sucursal,
            AreaDeLaPagina.Admin => AreaWeb.Administracion,
            _ => AreaWeb.Tienda,
        };
        var codigo = rol == RolWeb.Encargado && sucursalDelPersonal is not null ? await CodigoDelEncargado(actor!, cancelacion).ConfigureAwait(false) : null;
        codigo ??= acceso.HttpContext?.Request.RouteValues["codigo"] as string;
        var ruta = acceso.HttpContext?.Request.Path.Value ?? string.Empty;
        var opciones = menu.Resolver(rol, areaWeb, codigo);
        // La opción activa es la de ruta más larga que coincide (una ruta es prefijo de sus detalles: «/administracion/pedidos/…»).
        var activa = opciones.Where(o => EsDeLaRuta(ruta, o.Ruta)).MaxBy(o => o.Ruta.Length);
        return [.. opciones.Select(o => new ItemDeMenu(o.Texto, o.Ruta, o.Icono, ReferenceEquals(o, activa)))];
    }

    private async Task<string?> CodigoDelEncargado(ActorVerificado actor, CancellationToken cancelacion)
    {
        try
        {
            return await sucursalDelPersonal!.CodigoDe(actor.SucursalId, cancelacion).ConfigureAwait(false);
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            // Sin la lista de sucursales el menú usa el código de la ruta: nunca impide pintar la página.
            return null;
        }
    }

    private static bool EsDeLaRuta(string ruta, string opcion) =>
        ruta.Equals(opcion, StringComparison.OrdinalIgnoreCase) || (ruta.StartsWith(opcion, StringComparison.OrdinalIgnoreCase) && ruta.Length > opcion.Length && ruta[opcion.Length] == '/');

    private static AreaDeLaPagina? AreaDelPersonal(RolWeb rol) => rol switch
    {
        RolWeb.AdministradorCentral => AreaDeLaPagina.Admin,
        RolWeb.Encargado or RolWeb.Logistica => AreaDeLaPagina.Sucursal,
        _ => null,
    };
}

public static class InterfazWebExtensiones
{
    /// <summary>Registra lo común de la interfaz: acceso al contexto HTTP y el armado de las páginas.</summary>
    public static IServiceCollection AgregarInterfazWeb(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        servicios.AddHttpContextAccessor();
        servicios.AddScoped<ContextoDePagina>();
        // El rechazo por un límite se pinta para quien navega (WEB-24); el resto recibe el problema en JSON.
        servicios.TryAddSingleton<BabelHub.Ecommerce.Api.Plataforma.IPantallaDeLimite, BabelHub.Ecommerce.Api.Web.Errores.PantallaDeLimiteDeLaWeb>();
        return servicios;
    }
}

public static class IngresoWebExtensiones
{
    /// <summary>Registra el cierre del ingreso (sesión del servidor, cookies y fusión del carrito): necesita <c>ISesionesWeb</c>, el host de la web, el establecedor de actor y Carrito, que componen el anfitrión.</summary>
    public static IServiceCollection AgregarIngresoWeb(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        servicios.AddScoped<CierreDelIngresoWeb>();
        return servicios;
    }
}
