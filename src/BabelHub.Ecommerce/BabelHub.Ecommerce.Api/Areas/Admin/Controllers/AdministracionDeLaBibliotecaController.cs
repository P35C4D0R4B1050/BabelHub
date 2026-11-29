using System.Globalization;
using BabelHub.Ecommerce.Api.Biblioteca;
using BabelHub.Ecommerce.Api.Carrito;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Api.Web.Errores;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Api.Web.Formato;
using BabelHub.Ecommerce.Application.Biblioteca;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary>La biblioteca de un cliente vista por la administración central (T17, T20; BIB-12): la consulta queda auditada y la pantalla lo avisa.</summary>
public sealed class BibliotecaDeUnClienteVista : ModeloBaseDePagina
{
    public Guid CuentaId { get; set; }

    public IReadOnlyList<LibroDeBibliotecaVista> Libros { get; set; } = [];

    /// <summary>El buscador común (BUS-01): por título, con los filtros por formato y estado.</summary>
    public required BuscadorVista Buscador { get; set; }

    public EstadoVista? Estado { get; set; }
}

/// <summary>Una solicitud de ayuda lista para pintar: el acceso (identificador corto), el motivo en español, la fecha y el estado. <b>Sin datos de la cuenta</b> (RNF23).</summary>
public sealed record AyudaVista(Guid AyudaId, Guid AccesoId, string Motivo, string CreadaTexto, bool Abierta, string? CerradaTexto)
{
    public string AccesoCorto => AccesoId.ToString("N")[..8];
}

/// <summary>Las ayudas de la biblioteca para la administración central (T17, T20; BIB-16): abiertas, cerradas o todas, con la restitución de descargas.</summary>
public sealed class AyudasDeBibliotecaVista : ModeloBaseDePagina
{
    public IReadOnlyList<AyudaVista> Ayudas { get; set; } = [];

    /// <summary>El buscador común (BUS-01): por número de acceso, con el filtro por estado (las abiertas sin elegir).</summary>
    public required BuscadorVista Buscador { get; set; }

    public int Pagina { get; set; } = 1;

    public int Tamano { get; set; }

    public int Total { get; set; }

    public EstadoVista? Estado { get; set; }

    public bool HayAnterior => Pagina > 1;

    public bool HaySiguiente => (long)Pagina * Tamano < Total;
}

/// <summary>
/// La administración de la biblioteca (T17; BIB-08, BIB-12, BIB-16; plan §4): <c>GET /administracion/clientes/{cuentaId}/biblioteca</c> (consulta <b>auditada</b>), <c>GET /administracion/biblioteca/ayudas</c>, <c>POST /administracion/biblioteca/accesos/{id}/restituir</c> y
/// <c>POST /administracion/biblioteca/ayudas/{id}/cerrar</c>. <b>Presentación pura</b>: <see cref="IAdministracionDeLaBiblioteca"/> decide quién puede (solo la administración central; cualquier otro rol recibe <c>ECO-PROHIBIDO</c> y queda el acceso denegado por cada intento) y audita.
/// Las ayudas no traen datos de la cuenta. Toda respuesta es <c>no-store</c>.
/// </summary>
[Area("Admin")]
[RequestSizeLimit(4096)]
public sealed class AdministracionDeLaBibliotecaController(IAdministracionDeLaBiblioteca administracion, ContextoDePagina pagina, OpcionesDeErrores errores) : Controller
{
    private const int TamanoPorOmision = 20;

    public const string RutaDeAyudas = "/administracion/biblioteca/ayudas";

    private const string TituloDeLaBiblioteca = "Biblioteca del cliente";

    private const string TituloDeLasAyudas = "Ayudas de la biblioteca";

    private static BuscadorVista BuscadorDelCliente(Guid cuentaId, string? texto, string? formato, string? estado) => new(
        RutaDelCliente(cuentaId),
        "Buscar en la biblioteca del cliente",
        new CampoDeBusquedaEnPantalla("Buscar por título", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.BibliotecaDeUnCliente, cuenta: cuentaId)),
        [
            new FiltroDeLista("formato", "Formato", formato, [.. TextosDeBiblioteca.FormatosDelFiltro.Select(f => new OpcionDeFiltro(f.Clave, f.Texto))]),
            new FiltroDeLista("estado", "Estado", estado, [.. TextosDeBiblioteca.EstadosDelFiltro.Select(e => new OpcionDeFiltro(e.Clave, e.Texto))]),
        ]);

    /// <summary>Las ayudas abiertas son la lista sin filtrar: solo «cerradas» y «todas» cuentan como filtro aplicado.</summary>
    private static BuscadorVista BuscadorDeAyudas(string? numero, string? estado, string? tamano) => new(
        RutaDeAyudas,
        "Buscar en las ayudas",
        new CampoDeBusquedaEnPantalla("Buscar por número de acceso", numero),
        [new FiltroDeLista("estado", "Estado", estado == "abiertas" ? null : estado, [new OpcionDeFiltro("cerradas", "Cerradas"), new OpcionDeFiltro("todas", "Todas")], "Abiertas")])
    {
        Conservar = tamano is null ? [] : [new KeyValuePair<string, string?>("tamano", tamano)],
    };

    [HttpGet("/administracion/clientes/{cuentaId:guid}/biblioteca")]
    public async Task<IActionResult> BibliotecaDeUnCliente(Guid cuentaId, CancellationToken cancelacion = default)
    {
        Response.Headers.CacheControl = "no-store";
        if (Request.Query.Any(q => q.Value.Count != 1))
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("consulta"), RutaDeAyudas, cancelacion);
        }

        if (await EntradasHttpDelCarrito.RechazarConsulta(HttpContext, ["q", "formato", "estado"]) is { } consulta)
        {
            return await Falla(consulta, RutaDeAyudas, cancelacion);
        }

        var texto = Request.Query["q"].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;
        var claveDeFormato = Request.Query["formato"].ToString() is { Length: > 0 } f ? f : null;
        var claveDeEstado = Request.Query["estado"].ToString() is { Length: > 0 } e ? e : null;
        var formato = TextosDeBiblioteca.FormatosDelFiltro.Where(x => x.Clave == claveDeFormato).Select(x => (FormatoDeArchivoDigital?)x.Formato).FirstOrDefault();
        var estado = TextosDeBiblioteca.EstadosDelFiltro.Where(x => x.Clave == claveDeEstado).Select(x => (EstadoDelAccesoDigital?)x.Estado).FirstOrDefault();
        var vacio = BuscadorDelCliente(cuentaId, null, null, null);
        if ((claveDeFormato is not null && formato is null) || (claveDeEstado is not null && estado is null))
        {
            // El área de la administración ya comprobó el rol: solo queda explicar el filtro, sin consultar la biblioteca (BUS-15).
            return await Rechazada(EntradasHttpDelCarrito.Invalido("formato"), RechazoDeBusquedaEnPantalla.FiltroDesconocido, vacio, TituloDeLaBiblioteca, RutaDelCliente(cuentaId), cancelacion);
        }

        // Con búsqueda o sin ella, la consulta se audita igual y falla igual (BIB-12, BUS-25).
        var resultado = texto is null && formato is null && estado is null
            ? await administracion.ConsultarBibliotecaDeUnCliente(cuentaId, cancelacion)
            : await administracion.ConsultarBibliotecaDeUnCliente(cuentaId, new FiltroDeBiblioteca(texto, formato, estado), cancelacion);
        if (!resultado.EsExito)
        {
            // La biblioteca rechaza sin decir qué campo: si el texto pasa de su tope, eso es lo que se explica (BUS-15).
            return resultado.Error!.Categoria == CategoriaDeError.Validacion && TextoBuscado.Leer(texto).DemasiadoLargo
                ? await Rechazada(resultado.Error!, RechazoDeBusquedaEnPantalla.TextoDemasiadoLargo, vacio, TituloDeLaBiblioteca, RutaDelCliente(cuentaId), cancelacion)
                : await Falla(resultado.Error!, RutaDelCliente(cuentaId), cancelacion);
        }

        var buscador = BuscadorDelCliente(cuentaId, texto, claveDeFormato, claveDeEstado);
        var modelo = await pagina.Completar(
            new BibliotecaDeUnClienteVista { CuentaId = cuentaId, Libros = [.. resultado.Valor.Select(TextosDeBiblioteca.AVista)], Buscador = buscador }, TituloDeLaBiblioteca, AreaDeLaPagina.Admin, cancelacion);
        if (modelo.Libros.Count == 0)
        {
            modelo.Estado = buscador.HayCriterio
                ? EstadoVista.Vacio("Sin coincidencias", "Ningún libro de esta cuenta coincide con tu búsqueda y tus filtros.", "Quitar la búsqueda y los filtros", buscador.RutaSinNada)
                : EstadoVista.Vacio("Este cliente no tiene libros digitales", "Todavía no compró ningún libro digital.");
        }

        return View("~/Areas/Admin/Views/AdministracionDeLaBiblioteca/BibliotecaDeUnCliente.cshtml", modelo);
    }

    /// <summary>Una búsqueda que no se hace (BUS-15): la pantalla la explica sin repetirla; a quien no pide HTML, el problema de siempre.</summary>
    private async Task<IActionResult> Rechazada(ErrorDeAplicacion error, string mensaje, BuscadorVista buscador, string titulo, string rutaDeReintento, CancellationToken cancelacion) =>
        PantallasDeBiblioteca.PrefiereHtml(Request)
            ? await this.PintarBusquedaRechazada(pagina, buscador, mensaje, titulo, cancelacion, AreaDeLaPagina.Admin)
            : await Falla(error, rutaDeReintento, cancelacion);

    [HttpGet(RutaDeAyudas)]
    public async Task<IActionResult> Ayudas([FromQuery] string? estado, [FromQuery(Name = "pagina")] string? numero, [FromQuery] string? tamano, [FromQuery] string? q, CancellationToken cancelacion = default)
    {
        Response.Headers.CacheControl = "no-store";
        if (Request.Query.Any(p => p.Value.Count != 1))
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("consulta"), RutaDeAyudas, cancelacion);
        }

        if (await EntradasHttpDelCarrito.RechazarConsulta(HttpContext, ["estado", "pagina", "tamano", "q"]) is { } consulta)
        {
            return await Falla(consulta, RutaDeAyudas, cancelacion);
        }

        EstadoDeLaAyudaDeBiblioteca? filtro;
        var etiqueta = estado ?? "abiertas";
        switch (etiqueta)
        {
            case "abiertas":
                filtro = EstadoDeLaAyudaDeBiblioteca.Abierta;
                break;
            case "cerradas":
                filtro = EstadoDeLaAyudaDeBiblioteca.Cerrada;
                break;
            case "todas":
                filtro = null;
                break;
            default:
                // El área de la administración ya comprobó el rol: solo queda explicar el filtro, sin buscar (BUS-15).
                return await Rechazada(EntradasHttpDelCarrito.Invalido("estado"), RechazoDeBusquedaEnPantalla.FiltroDesconocido, BuscadorDeAyudas(null, null, tamano), TituloDeLasAyudas, RutaDeAyudas, cancelacion);
        }

        if (!TryEntero(numero, 1, out var paginaPedida))
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("pagina"), RutaDeAyudas, cancelacion);
        }

        if (!TryEntero(tamano, TamanoPorOmision, out var tamanoPedido))
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("tamano"), RutaDeAyudas, cancelacion);
        }

        var texto = q?.Trim() is { Length: > 0 } escrito ? escrito : null;
        var resultado = texto is null
            ? await administracion.ListarAyudas(filtro, paginaPedida, tamanoPedido, cancelacion)
            : await administracion.ListarAyudas(filtro, texto, paginaPedida, tamanoPedido, cancelacion);
        if (!resultado.EsExito)
        {
            return resultado.Error!.Categoria == CategoriaDeError.Validacion && TextoBuscado.Leer(texto).DemasiadoLargo
                ? await Rechazada(resultado.Error!, RechazoDeBusquedaEnPantalla.TextoDemasiadoLargo, BuscadorDeAyudas(null, null, tamano), TituloDeLasAyudas, RutaDeAyudas, cancelacion)
                : await Falla(resultado.Error!, RutaDeAyudas, cancelacion);
        }

        var buscador = BuscadorDeAyudas(texto, estado, tamano);
        var modelo = await pagina.Completar(
            new AyudasDeBibliotecaVista
            {
                Ayudas = [.. resultado.Valor.Ayudas.Select(a => new AyudaVista(a.AyudaId, a.AccesoId, TextosDeBiblioteca.Motivo(a.Motivo), FormatoPeruano.FechaYHora(a.CreadaEn), a.Estado == EstadoDeLaAyudaDeBiblioteca.Abierta, a.CerradaEn is { } c ? FormatoPeruano.FechaYHora(c) : null))],
                Buscador = buscador,
                Pagina = resultado.Valor.Pagina,
                Tamano = resultado.Valor.Tamano,
                Total = resultado.Valor.Total,
            },
            TituloDeLasAyudas,
            AreaDeLaPagina.Admin,
            cancelacion);
        if (modelo.Ayudas.Count == 0)
        {
            modelo.Estado = buscador.HayCriterio
                ? EstadoVista.Vacio("Sin coincidencias", "Ninguna solicitud de ayuda coincide con tu búsqueda y tus filtros.", "Quitar la búsqueda y los filtros", buscador.RutaSinNada)
                : EstadoVista.Vacio("No hay solicitudes de ayuda", "No hay solicitudes abiertas por atender.");
        }

        return View("~/Areas/Admin/Views/AdministracionDeLaBiblioteca/Ayudas.cshtml", modelo);
    }

    [HttpPost("/administracion/biblioteca/accesos/{id:guid}/restituir")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restituir(Guid id, CancellationToken cancelacion = default)
    {
        Response.Headers.CacheControl = "no-store";
        var (campos, error) = await EntradasHttpDeAdministracion.Leer(HttpContext, ["cantidad", "motivo", "ayudaId", "cuentaId"], cancelacion);
        if (campos is null)
        {
            return await Falla(error!, RutaDeAyudas, cancelacion);
        }

        if (!campos.TryGetValue("cantidad", out var cantidadTexto))
        {
            return await Falla(EntradasHttpDelCarrito.Falta("cantidad"), RutaDeAyudas, cancelacion);
        }

        if (cantidadTexto.Length is 0 or > 3 || !cantidadTexto.All(char.IsAsciiDigit) || !int.TryParse(cantidadTexto, NumberStyles.None, CultureInfo.InvariantCulture, out var cantidad))
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("cantidad"), RutaDeAyudas, cancelacion);
        }

        if (!campos.TryGetValue("motivo", out var motivo))
        {
            return await Falla(EntradasHttpDelCarrito.Falta("motivo"), RutaDeAyudas, cancelacion);
        }

        Guid? ayudaId = null;
        if (campos.TryGetValue("ayudaId", out var ayudaTexto) && ayudaTexto.Length > 0)
        {
            if (!EntradasHttpDelCarrito.TryGuid(campos, "ayudaId", out var ayuda))
            {
                return await Falla(EntradasHttpDelCarrito.Invalido("ayudaId"), RutaDeAyudas, cancelacion);
            }

            ayudaId = ayuda;
        }

        Guid? cuentaDeRetorno = null;
        if (campos.TryGetValue("cuentaId", out var cuentaTexto) && cuentaTexto.Length > 0)
        {
            if (!EntradasHttpDelCarrito.TryGuid(campos, "cuentaId", out var cuenta))
            {
                return await Falla(EntradasHttpDelCarrito.Invalido("cuentaId"), RutaDeAyudas, cancelacion);
            }

            cuentaDeRetorno = cuenta;
        }

        var resultado = await administracion.RestituirDescargas(new RestituirDescargasEntrada(id, cantidad, motivo, ayudaId), cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, RutaDeAyudas, cancelacion);
        }

        // Solo vuelve a una de las dos pantallas de esta administración (nunca a un destino que mande la solicitud).
        return Volver(cuentaDeRetorno is { } c ? RutaDelCliente(c) : RutaDeAyudas);
    }

    [HttpPost("/administracion/biblioteca/ayudas/{id:guid}/cerrar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cerrar(Guid id, CancellationToken cancelacion = default)
    {
        Response.Headers.CacheControl = "no-store";
        var (campos, error) = await EntradasHttpDeAdministracion.Leer(HttpContext, [], cancelacion);
        if (campos is null)
        {
            return await Falla(error!, RutaDeAyudas, cancelacion);
        }

        var resultado = await administracion.CerrarAyuda(id, cancelacion);
        return resultado.EsExito ? Volver(RutaDeAyudas) : await Falla(resultado.Error!, RutaDeAyudas, cancelacion);
    }

    private static string RutaDelCliente(Guid cuentaId) => $"/administracion/clientes/{cuentaId:D}/biblioteca";

    private IActionResult Volver(string ruta)
    {
        if (Request.EsHtmx())
        {
            return new HxRedirectResult(ruta);
        }

        Response.StatusCode = StatusCodes.Status303SeeOther;
        Response.Headers.Location = ruta;
        return new EmptyResult();
    }

    private static bool TryEntero(string? texto, int porOmision, out int valor)
    {
        valor = porOmision;
        return texto is null || (texto.Length is > 0 and <= 9 && texto.All(char.IsAsciiDigit) && int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out valor));
    }

    private async Task<IActionResult> Falla(ErrorDeAplicacion error, string rutaDeReintento, CancellationToken cancelacion)
    {
        if (!PantallasDeBiblioteca.PrefiereHtml(Request))
        {
            await ProblemasDeBiblioteca.Escribir(HttpContext, errores, error);
            return new EmptyResult();
        }

        return await PantallasDeBiblioteca.Escribir(this, pagina, errores, error, rutaDeReintento, AreaDeLaPagina.Admin, cancelacion);
    }
}
