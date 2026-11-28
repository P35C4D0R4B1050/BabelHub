using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Application.Catalogo;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Tienda.Controllers;

/// <summary>Un libro del destacado o del estante: su portada enlazada a la ficha.</summary>
public sealed record LibroDeLaPortada(Guid ObraId, string Titulo, string Autor, string PortadaHuella);

/// <summary>Una colección de la portada, con su número de obras ya escrito y el enlace al catálogo filtrado.</summary>
public sealed record ColeccionDeInicio(string Categoria, string Cantidad, string Ruta);

/// <summary>Modelo de la portada de la tienda: el muestrario o, en su lugar, el estado que corresponda (MUE-09, MUE-16). Una sección sin libros no se pinta (MUE-08).</summary>
public sealed class InicioVista : ModeloBaseDePagina
{
    public EstadoVista? Estado { get; set; }

    public LibroDeLaPortada? Destacado { get; set; }

    public IReadOnlyList<LibroDeLaPortada> Estante { get; set; } = [];

    public IReadOnlyList<TarjetaDeObra> NuevosYDestacados { get; set; } = [];

    public IReadOnlyList<TarjetaDeObra> DisponiblesAlInstante { get; set; } = [];

    public IReadOnlyList<ColeccionDeInicio> Colecciones { get; set; } = [];

    /// <summary>Alguna impresa de las tarjetas no tiene una respuesta actual de disponibilidad (CAT-12).</summary>
    public bool DisponibilidadDudosa { get; set; }
}

/// <summary>Portada de la tienda (<c>GET /</c>). Presentación pura: pide el muestrario al Catálogo, que es el mismo para cualquiera (MUE-12), y lo pinta. Funciona sin JavaScript.</summary>
[Area("Tienda")]
public sealed class InicioController(IMuestrarioDeLaPortada muestrario, ContextoDePagina pagina) : Controller
{
    [HttpGet("/")]
    public async Task<IActionResult> Index(CancellationToken cancelacion)
    {
        var vista = await pagina.Completar(new InicioVista(), "Inicio", cancelacion: cancelacion, conSucursales: false);
        var portada = await muestrario.Obtener(cancelacion);

        // Una baja o una licencia vencida se ve en la carga siguiente (MUE-11).
        Response.Headers.CacheControl = "no-store";
        switch (portada.Estado)
        {
            case EstadoDelMuestrario.NoDisponible:
                vista.Estado = EstadoVista.ServicioNoDisponible("No podemos mostrar los libros ahora.", "/");
                break;
            case EstadoDelMuestrario.Vacio:
                vista.Estado = EstadoVista.Vacio("Por ahora no hay libros a la venta", "Vuelve pronto o revisa el catálogo.", "Ir al catálogo", "/catalogo");
                break;
            default:
                vista.Destacado = portada.Destacado is { } destacado ? ALibro(destacado) : null;
                vista.Estante = [.. portada.Estante.Select(ALibro)];
                vista.NuevosYDestacados = [.. portada.NuevosYDestacados.Select(CatalogoController.ATarjeta)];
                vista.DisponiblesAlInstante = [.. portada.DisponiblesAlInstante.Select(CatalogoController.ATarjeta)];
                vista.Colecciones = [.. portada.Colecciones.Select(c => new ColeccionDeInicio(
                    c.Categoria,
                    c.ObrasOfrecibles == 1 ? "1 obra" : $"{c.ObrasOfrecibles} obras",
                    "/catalogo?categoria=" + Uri.EscapeDataString(c.Categoria)))];
                vista.DisponibilidadDudosa = portada.NuevosYDestacados.Concat(portada.DisponiblesAlInstante)
                    .SelectMany(o => o.Ediciones)
                    .Any(e => e.Formato == FormatoDeEdicion.Impresa && e.Disponibilidad.Frescura != FrescuraDeLaDisponibilidad.Reciente);
                break;
        }

        return View(vista);
    }

    private static LibroDeLaPortada ALibro(ResumenDeObra obra) => new(obra.ObraId, obra.Titulo, obra.Autor, obra.PortadaHuella);
}
