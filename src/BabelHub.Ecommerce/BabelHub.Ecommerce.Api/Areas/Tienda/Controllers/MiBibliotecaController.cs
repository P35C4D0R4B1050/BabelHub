using BabelHub.Ecommerce.Api.Biblioteca;
using BabelHub.Ecommerce.Api.Carrito;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Api.Web.Errores;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Application.Biblioteca;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Tienda.Controllers;

/// <summary>Mi biblioteca (T16, T19; BIB-02): los libros digitales del cliente, la página pedida y el estado estándar que los reemplaza (vacío, error, sin permiso, servicio no disponible). Sin la clave del archivo ni ninguna URL.</summary>
public sealed class MiBibliotecaVista : ModeloBaseDePagina
{
    public IReadOnlyList<LibroDeBibliotecaVista> Libros { get; set; } = [];

    public int Pagina { get; set; } = 1;

    public int Tamano { get; set; }

    public int Total { get; set; }

    public EstadoVista? Estado { get; set; }

    public required BuscadorVista Buscador { get; set; }

    public bool HayAnterior => Pagina > 1;

    public bool HaySiguiente => (long)Pagina * Tamano < Total;
}

/// <summary>
/// La biblioteca del cliente (T16; BIB-02, BIB-16; plan §4): <c>GET /biblioteca</c> la lista y <c>POST /biblioteca/{id}/ayuda</c> pide ayuda sobre un libro. <b>Presentación pura</b>: llama a <see cref="IBibliotecaDelCliente"/> e <see cref="IAyudaDeLaBiblioteca"/>, que
/// comprueban rol, textos legales pendientes y titularidad (la cuenta sale de la sesión, nunca de la solicitud); un acceso ajeno o inexistente responde <b>igual</b> (<c>ECO-NO-ENCONTRADO</c>) y queda registrado. La descarga misma es de <see cref="BibliotecaController"/>
/// (<c>POST /biblioteca/{id}/descargar</c>): esta página lleva el formulario, por eso abre <c>form-action</c> al almacén solo aquí (WEB-40). Toda respuesta es <c>no-store</c>.
/// </summary>
[Area("Tienda")]
[RequestSizeLimit(4096)]
public sealed class MiBibliotecaController(IBibliotecaDelCliente biblioteca, IAyudaDeLaBiblioteca ayuda, ContextoDePagina pagina, OpcionesDeErrores errores) : Controller
{
    private const int TamanoPorOmision = 12;

    private const string Titulo = "Mi biblioteca";

    [HttpGet(PantallasDeBiblioteca.RutaDeMiBiblioteca)]
    [RequiereSesion]
    [PoliticaDeContenido(ContenidoDeTerceros.DescargaDeLibro)]
    public async Task<IActionResult> Index([FromQuery(Name = "pagina")] string? numero, [FromQuery] string? tamano, CancellationToken cancelacion = default)
    {
        Response.Headers.CacheControl = "no-store";
        if (Request.Query.Any(q => q.Value.Count != 1))
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("consulta"), cancelacion);
        }

        if (await EntradasHttpDelCarrito.RechazarConsulta(HttpContext, ["pagina", "tamano", "q", "formato"]) is { } consulta)
        {
            return await Falla(consulta, cancelacion);
        }

        if (!TryEntero(numero, 1, out var paginaPedida))
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("pagina"), cancelacion);
        }

        if (!TryEntero(tamano, TamanoPorOmision, out var tamanoPedido))
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("tamano"), cancelacion);
        }

        var texto = Request.Query["q"].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;
        var clave = Request.Query["formato"].ToString() is { Length: > 0 } pedido ? pedido : null;
        var formato = TextosDeBiblioteca.FormatosDelFiltro.Where(f => f.Clave == clave).Select(f => (FormatoDeArchivoDigital?)f.Formato).FirstOrDefault();
        if (clave is not null && formato is null)
        {
            return PantallasDeBiblioteca.PrefiereHtml(Request)
                ? await this.PintarBusquedaRechazada(pagina, Buscador(null, null, tamano), RechazoDeBusquedaEnPantalla.FiltroDesconocido, Titulo, cancelacion)
                : await Falla(EntradasHttpDelCarrito.Invalido("formato"), cancelacion);
        }

        var resultado = texto is null && formato is null
            ? await biblioteca.Listar(paginaPedida, tamanoPedido, cancelacion)
            : await biblioteca.Listar(paginaPedida, tamanoPedido, new FiltroDeBiblioteca(texto, formato), cancelacion);
        if (!resultado.EsExito)
        {
            // La biblioteca rechaza sin decir qué campo: si el texto pasa de su tope, eso es lo que se explica (BUS-15).
            return resultado.Error!.Categoria == CategoriaDeError.Validacion && TextoBuscado.Leer(texto).DemasiadoLargo && PantallasDeBiblioteca.PrefiereHtml(Request)
                ? await this.PintarBusquedaRechazada(pagina, Buscador(null, null, tamano), RechazoDeBusquedaEnPantalla.TextoDemasiadoLargo, Titulo, cancelacion)
                : await Falla(resultado.Error!, cancelacion);
        }

        var modelo = await pagina.Completar(
            new MiBibliotecaVista
            {
                Libros = [.. resultado.Valor.Accesos.Select(TextosDeBiblioteca.AVista)],
                Pagina = resultado.Valor.Pagina,
                Tamano = resultado.Valor.Tamano,
                Total = resultado.Valor.Total,
                Buscador = Buscador(texto, clave, tamano),
            },
            Titulo,
            AreaDeLaPagina.Tienda,
            cancelacion);
        modelo.HaySesion = true; // la ruta exige sesión: la cabecera muestra «Mi cuenta» y «Cerrar sesión»
        if (modelo.Libros.Count == 0)
        {
            modelo.Estado = modelo.Buscador.HayCriterio
                ? EstadoVista.Vacio("Sin coincidencias", "Ningún libro de tu biblioteca coincide con tu búsqueda y tus filtros.", "Quitar la búsqueda y los filtros", modelo.Buscador.RutaSinNada)
                : EstadoVista.Vacio("Aún no tienes libros digitales", "Cuando compres uno, aparecerá aquí al instante.", "Ver libros digitales", "/catalogo?formato=digital");
        }

        return View("~/Areas/Tienda/Views/MiBiblioteca/Index.cshtml", modelo);
    }

    /// <summary>El buscador de la biblioteca: por título, filtrada por formato (<c>web-busqueda-en-listas</c> spec §5); el tamaño de página pedido viaja con él.</summary>
    private static BuscadorVista Buscador(string? texto, string? formato, string? tamano) => new(
        PantallasDeBiblioteca.RutaDeMiBiblioteca,
        "Buscar en mi biblioteca",
        new CampoDeBusquedaEnPantalla("Buscar por título", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.MiBiblioteca)),
        [new FiltroDeLista("formato", "Formato", formato, [.. TextosDeBiblioteca.FormatosDelFiltro.Select(f => new OpcionDeFiltro(f.Clave, f.Texto))])])
    {
        Conservar = tamano is null ? [] : [new KeyValuePair<string, string?>("tamano", tamano)],
    };

    [HttpPost("/biblioteca/{id:guid}/ayuda")]
    [RequiereSesion]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ayuda(Guid id, CancellationToken cancelacion = default)
    {
        Response.Headers.CacheControl = "no-store";
        var (campos, error) = await EntradasHttpDeAdministracion.Leer(HttpContext, ["motivo"], cancelacion);
        if (campos is null)
        {
            return await Falla(error!, cancelacion);
        }

        if (!campos.TryGetValue("motivo", out var motivo))
        {
            return await Falla(EntradasHttpDelCarrito.Falta("motivo"), cancelacion);
        }

        var resultado = await ayuda.Pedir(id, motivo, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, cancelacion);
        }

        if (Request.EsHtmx())
        {
            return new HxRedirectResult(PantallasDeBiblioteca.RutaDeMiBiblioteca);
        }

        Response.StatusCode = StatusCodes.Status303SeeOther;
        Response.Headers.Location = PantallasDeBiblioteca.RutaDeMiBiblioteca;
        return new EmptyResult();
    }

    private static bool TryEntero(string? texto, int porOmision, out int valor)
    {
        valor = porOmision;
        return texto is null || (texto.Length is > 0 and <= 9 && texto.All(char.IsAsciiDigit) && int.TryParse(texto, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out valor));
    }

    private async Task<IActionResult> Falla(ErrorDeAplicacion error, CancellationToken cancelacion)
    {
        if (!PantallasDeBiblioteca.PrefiereHtml(Request))
        {
            await ProblemasDeBiblioteca.Escribir(HttpContext, errores, error);
            return new EmptyResult();
        }

        return await PantallasDeBiblioteca.Escribir(this, pagina, errores, error, PantallasDeBiblioteca.RutaDeMiBiblioteca, AreaDeLaPagina.Tienda, cancelacion);
    }
}
