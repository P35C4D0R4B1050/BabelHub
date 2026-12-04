using System.Globalization;
using BabelHub.Ecommerce.Api.Controllers;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Api.Web.Errores;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Api.Web.Formato;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;
using EstadoDeDisponibilidadDelCatalogo = BabelHub.Ecommerce.Application.Catalogo.EstadoDeDisponibilidad;
using EstadoDeDisponibilidadWeb = BabelHub.Ecommerce.Api.Web.Estados.EstadoDeDisponibilidad;

namespace BabelHub.Ecommerce.Api.Areas.Tienda.Controllers;

/// <summary>Los filtros de la búsqueda tal como la persona los escribió (se vuelven a pintar en el buscador).</summary>
public sealed record FiltrosDelCatalogo(string? Texto, string? Autor, string? Editorial, string? Categoria, string? Formato, string? PrecioMinimo, string? PrecioMaximo, bool SoloDisponibles)
{
    public static FiltrosDelCatalogo Ninguno { get; } = new(null, null, null, null, null, null, null, false);
}

/// <summary>Una edición de una tarjeta o de la ficha, ya lista para pintar: precio con formato peruano, la disponibilidad con texto, icono y color, y si la ficha ofrece agregarla al carrito (CAT-12).</summary>
public sealed record EdicionDeLaVista(Guid EdicionId, bool EsDigital, string Isbn, decimal Precio, string PrecioTexto, DisponibilidadVista Disponibilidad, string? Aviso, bool SePuedeAgregar, DatosAdicionalesDeEdicion? Datos = null);

/// <summary>
/// Una sucursal de la ficha: lo vendible si se pudo confirmar (nulo si no), si se puede elegir, si va preseleccionada, hasta cuántas unidades admite una adición y su texto; el estado nunca va solo con color.
/// </summary>
public sealed record OpcionDeSucursal(string Codigo, string Nombre, int? Vendible, bool SePuedeElegir, bool Elegida, int Maximo, string Texto, string Estado, string Icono);


/// <summary>La pestaña de un formato en la ficha (FIC-10 a FIC-15): su estado con la leyenda, el tono del punto y el nombre accesible (formato y estado); la actual y la desactivada no llevan a otra página.</summary>
public sealed record PestanaDeFormato(string Formato, string Rotulo, string Leyenda, string Tono, bool Activa, bool Desactivada)
{
    public string NombreAccesible => Rotulo + ", " + Leyenda.ToLowerInvariant();
}

public sealed record TarjetaDeObra(Guid ObraId, string Titulo, string Autor, string Categoria, string PortadaHuella, string DesdeTexto, IReadOnlyList<EdicionDeLaVista> Ediciones);

/// <summary>La página del catálogo: filtros, resultados y, en su lugar, el estado que corresponda.</summary>
public sealed class CatalogoVista : ModeloBaseDePagina
{
    public FiltrosDelCatalogo Filtros { get; set; } = FiltrosDelCatalogo.Ninguno;

    /// <summary>La respuesta es solo la región de resultados (htmx): repone además, fuera de banda, lo que cambia en el buscador.</summary>
    public bool EsParcial { get; set; }

    /// <summary>El buscador común: el texto busca por título, autor, editorial e ISBN y el embudo reúne los filtros de CAT-09 (BUS-01, BUS-04).</summary>
    public BuscadorVista Buscador => new(
        "/catalogo",
        "Buscar en el catálogo",
        new CampoDeBusquedaEnPantalla("Buscar por título, autor, editorial o ISBN", Filtros.Texto, BuscadorVista.SugerenciasDe(ClavesDeListas.CatalogoDeLaTienda)),
        [
            new FiltroDeLista("formato", "Formato", Filtros.Formato, [new OpcionDeFiltro("impresa", "Impreso"), new OpcionDeFiltro("digital", "Digital")]),
            FiltroDeLista.Escrito("categoria", "Categoría", Filtros.Categoria, maximo: 60),
            FiltroDeLista.Escrito("precioMin", "Precio desde (S/)", Filtros.PrecioMinimo, maximo: 12, modoDeEntrada: "decimal"),
            FiltroDeLista.Escrito("precioMax", "Precio hasta (S/)", Filtros.PrecioMaximo, maximo: 12, modoDeEntrada: "decimal"),
            FiltroDeLista.Casilla("disponible", "Solo con stock en la red o digitales vigentes", Filtros.SoloDisponibles, valor: "1"),
            FiltroDeLista.Escrito("autor", "Autor", Filtros.Autor),
            FiltroDeLista.Escrito("editorial", "Editorial", Filtros.Editorial),
        ])
    {
        DestinoHtmx = "#resultados",
        IndicadorHtmx = "#cargando",
    };

    public IReadOnlyList<TarjetaDeObra> Tarjetas { get; set; } = [];

    public int Total { get; set; }

    public int Pagina { get; set; } = 1;

    public int TotalDePaginas { get; set; } = 1;

    /// <summary>Un estado que reemplaza a los resultados (vacío, error, límite, servicio no disponible).</summary>
    public EstadoVista? Estado { get; set; }

    /// <summary>Un aviso sobre los filtros escritos (formato inválido), sin trazas.</summary>
    public string? AvisoDeFiltros { get; set; }

    /// <summary>Algún dato de disponibilidad es de hace más de 30 segundos o no se pudo confirmar (AC-CAT-09).</summary>
    public bool DisponibilidadDudosa { get; set; }

    public string RutaDeLaPagina(int pagina) => Buscador.RutaDePagina(pagina);
}

/// <summary>La ficha de una obra: sus ediciones, el selector y la disponibilidad.</summary>
public sealed class FichaVista : ModeloBaseDePagina
{
    public Guid ObraId { get; set; }

    public string Autor { get; set; } = string.Empty;

    public string Editorial { get; set; } = string.Empty;

    public string Categoria { get; set; } = string.Empty;

    /// <summary>La descripción de la obra (CAT-24): texto plano o nulo si no tiene; la vista la escapa y no muestra un bloque vacío.</summary>
    public string? Descripcion { get; set; }

    public string PortadaHuella { get; set; } = string.Empty;

    public string ObraTitulo { get; set; } = string.Empty;

    public EdicionDeLaVista? Impresa { get; set; }

    public EdicionDeLaVista? Digital { get; set; }

    /// <summary>Las sucursales que se pueden elegir para el impreso, con su stock si se pudo confirmar (CAR-42, CAR-43).</summary>
    public IReadOnlyList<OpcionDeSucursal> Opciones { get; set; } = [];

    /// <summary>La edición que se muestra: <c>impresa</c> o <c>digital</c>.</summary>
    public string EdicionActiva { get; set; } = "impresa";

    public bool DisponibilidadDudosa { get; set; }

    /// <summary>Las dos pestañas de formato, físico primero (FIC-10).</summary>
    public IReadOnlyList<PestanaDeFormato> Pestanas { get; set; } = [];
}

/// <summary>
/// El catálogo público (WEB-17 y CAT-09, CAT-10): <c>GET /catalogo</c> (búsqueda con filtros, con el buscador común) y <c>GET /catalogo/obras/{id}</c> (ficha). Presentación pura: lee los filtros con esquema estricto, llama a <see cref="IConsultaDeCatalogo"/> y pinta lo que devuelve, con la disponibilidad como
/// texto e icono y los estados estándar de pantalla. Funciona sin JavaScript (un formulario <c>GET</c>); con htmx solo reemplaza los resultados. La ficha ofrece comprar con un formulario <c>POST /carrito/lineas</c>, que atiende <see cref="CarritoController"/>.
/// </summary>
[Area("Tienda")]
public sealed class CatalogoController(IConsultaDeCatalogo catalogo, ContextoDePagina pagina, OpcionesDeErrores opciones, IPreferenciaDeSucursal sucursales) : Controller
{
    private const int TamanoDePagina = 12;

    private static readonly string[] Parametros = ["q", "autor", "editorial", "categoria", "formato", "precioMin", "precioMax", "disponible", "pagina"];

    [HttpGet("/catalogo")]
    public async Task<IActionResult> Index(CancellationToken cancelacion)
    {
        var vista = await pagina.Completar(new CatalogoVista(), "Catálogo", cancelacion: cancelacion);
        var (busqueda, filtros, aviso) = LeerLosFiltros(Request.Query);
        vista.Filtros = filtros;
        vista.Pagina = busqueda?.Pagina ?? 1;
        Response.Headers.CacheControl = "no-store";
        if (busqueda is null)
        {
            return Rechazada(vista, aviso ?? "Algún filtro no tiene la forma esperada.");
        }

        var resultado = await catalogo.BuscarObras(busqueda, cancelacion);
        if (!resultado.EsExito)
        {
            if (resultado.Error!.Categoria == CategoriaDeError.Validacion && ExplicacionDelRechazo(resultado.Error) is { } explicacion)
            {
                return Rechazada(vista, explicacion);
            }

            var problema = ProblemasHttp.Crear(HttpContext, opciones, resultado.Error!);
            var traduccion = TraductorDeErrores.Traducir(problema, rutaDeReintento: Request.Path + Request.QueryString, parteAfectada: "No podemos mostrar el catálogo ahora.");
            vista.Estado = resultado.Error!.Clave == "busqueda-demasiado-amplia"
                ? EstadoVista.Vacio("Tu búsqueda es muy amplia", "Agrega un filtro (formato, categoría o precio) o escribe parte del título para acotarla.", "Limpiar filtros", "/catalogo")
                : traduccion.Vista;
            return Respuesta(vista, resultado.Error.Clave == "busqueda-demasiado-amplia" ? StatusCodes.Status422UnprocessableEntity : traduccion.EstadoHttp);
        }


        var pagina_ = resultado.Valor;
        vista.Tarjetas = [.. pagina_.Obras.Select(ATarjeta)];
        vista.Total = pagina_.Total;
        vista.Pagina = pagina_.Pagina;
        vista.TotalDePaginas = Math.Max(1, (int)Math.Ceiling(pagina_.Total / (double)Math.Max(1, pagina_.Tamano)));
        vista.DisponibilidadDudosa = pagina_.Obras.SelectMany(o => o.Ediciones).Any(e => e.Disponibilidad.Frescura != FrescuraDeLaDisponibilidad.Reciente && e.Disponibilidad.Estado != EstadoDeDisponibilidadDelCatalogo.DisponibleAlInstante && e.Disponibilidad.Estado != EstadoDeDisponibilidadDelCatalogo.NoSeOfrece);
        if (pagina_.Total == 0)
        {
            // Sin coincidencias no es lo mismo que un catálogo sin libros (BUS-06).
            vista.Estado = vista.Buscador.HayCriterio
                ? EstadoVista.Vacio("Sin coincidencias", "Ningún libro coincide con tu búsqueda y tus filtros.", "Quitar la búsqueda y los filtros", vista.Buscador.RutaSinNada)
                : EstadoVista.Vacio("No encontramos libros", "Prueba con otra búsqueda o quita algunos filtros.");
        }

        return Respuesta(vista, StatusCodes.Status200OK);
    }

    /// <summary>Una búsqueda que no se hace (BUS-15): se explica sin buscar, y ni el aviso ni el buscador repiten lo escrito.</summary>
    private IActionResult Rechazada(CatalogoVista vista, string aviso)
    {
        vista.Filtros = FiltrosDelCatalogo.Ninguno;
        vista.AvisoDeFiltros = aviso;
        vista.Estado = EstadoVista.Vacio("Revisa los filtros", aviso, "Limpiar filtros", "/catalogo");
        return Respuesta(vista, StatusCodes.Status400BadRequest);
    }

    private static string? ExplicacionDelRechazo(ErrorDeAplicacion error) =>
        error.Errores is [{ Campo: "categoria", Clave: ConstructorDeValidacion.DemasiadoLargo }]
            ? "La categoría admite hasta 60 caracteres."
            : RechazoDeBusquedaEnPantalla.Mensaje(error, "q", "autor", "editorial", "categoria", "formato", "precioMin", "precioMax");

    [HttpGet("/catalogo/obras/{id:guid}")]
    public async Task<IActionResult> Obra(Guid id, [FromQuery] string? edicion, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var resultado = await catalogo.ObtenerObra(id, cancelacion);
        if (!resultado.EsExito)
        {
            var problema = ProblemasHttp.Crear(HttpContext, opciones, resultado.Error!);
            var traduccion = TraductorDeErrores.Traducir(problema, rutaDeReintento: Request.Path, parteAfectada: "No podemos mostrar este libro ahora.");
            var estado = resultado.Error!.Categoria == BabelHub.Ecommerce.Application.Plataforma.CategoriaDeError.NoEncontrado
                ? EstadoVista.Vacio("No encontramos este libro", "Puede que ya no esté en el catálogo.", "Ver el catálogo", "/catalogo")
                : traduccion.Vista;
            var modelo = await pagina.Completar(new PantallaDeEstadoVista { Estado = estado }, "Libro", cancelacion: cancelacion);
            Response.StatusCode = resultado.Error.Categoria == BabelHub.Ecommerce.Application.Plataforma.CategoriaDeError.NoEncontrado ? StatusCodes.Status404NotFound : traduccion.EstadoHttp;
            return View("~/Views/Estados/Pantalla.cshtml", modelo);
        }

        var obra = resultado.Valor;
        var vista = await pagina.Completar(new FichaVista(), obra.Titulo, cancelacion: cancelacion);
        vista.ObraId = obra.ObraId;
        vista.ObraTitulo = obra.Titulo;
        vista.Autor = obra.Autor;
        vista.Editorial = obra.Editorial;
        vista.Categoria = obra.Categoria;
        vista.Descripcion = obra.Descripcion;
        vista.PortadaHuella = obra.PortadaHuella;
        var impresa = obra.Ediciones.FirstOrDefault(e => e.Formato == FormatoDeEdicion.Impresa);
        vista.Impresa = impresa is null ? null : AEdicion(impresa);
        // La última sucursal elegida solo preselecciona aquí, y solo si consta que tiene stock (CAR-42).
        var conocidas = impresa is null ? null : await sucursales.Resolver(Request.Cookies[PreferenciasDeLaPagina.CookieDeSucursal], cancelacion);
        vista.Opciones = impresa is null ? [] : Opciones(impresa.Disponibilidad, conocidas!);
        vista.Digital = obra.Ediciones.Where(e => e.Formato == FormatoDeEdicion.Digital).Select(AEdicion).FirstOrDefault();
        vista.EdicionActiva = edicion switch
        {
            "digital" when vista.Digital is not null => "digital",
            "impresa" when vista.Impresa is not null => "impresa",
            _ => vista.Impresa is not null ? "impresa" : "digital",
        };
        if (impresa is not null && impresa.Disponibilidad.Estado == EstadoDeDisponibilidadDelCatalogo.Disponible)
        {
            // FIC-16: junto al precio, en cuántas sucursales hay stock.
            vista.Impresa = vista.Impresa! with { Disponibilidad = DisponibilidadVista.DisponibleEnSucursales(impresa.Disponibilidad.PorFuente.Count(f => f.Vendible > 0)) };
        }

        var digital = obra.Ediciones.FirstOrDefault(e => e.Formato == FormatoDeEdicion.Digital);
        vista.Pestanas = [Pestana(FormatoDeEdicion.Impresa, impresa, vista.EdicionActiva == "impresa"), Pestana(FormatoDeEdicion.Digital, digital, vista.EdicionActiva == "digital")];
        vista.DisponibilidadDudosa = obra.Ediciones.Any(e => e.Disponibilidad.Frescura != FrescuraDeLaDisponibilidad.Reciente && e.Formato == FormatoDeEdicion.Impresa);
        return View("Obra", vista);
    }

    private IActionResult Respuesta(CatalogoVista vista, int estado)
    {
        Response.StatusCode = estado;
        // Al volver atrás htmx pide la página entera aunque se anuncie como suya (BUS-05).
        vista.EsParcial = Request.Headers.ContainsKey("HX-Request") && !Request.Headers.ContainsKey("HX-History-Restore-Request");
        return vista.EsParcial ? PartialView("_Resultados", vista) : View("Index", vista);
    }

    // ---------- Los filtros ----------

    /// <summary>Lee la consulta con esquema estricto: un parámetro repetido o un valor con otra forma es un aviso (nunca se devuelve el valor recibido) y no se llama al catálogo.</summary>
    internal static (BusquedaDeObras? Busqueda, FiltrosDelCatalogo Filtros, string? Aviso) LeerLosFiltros(IQueryCollection consulta)
    {
        foreach (var nombre in Parametros)
        {
            if (consulta[nombre].Count > 1)
            {
                return (null, new FiltrosDelCatalogo(null, null, null, null, null, null, null, false), "Algún filtro está repetido.");
            }
        }

        string? Texto(string nombre) => consulta[nombre].ToString() is { Length: > 0 } valor && !string.IsNullOrWhiteSpace(valor) ? valor.Trim() : null;
        var filtros = new FiltrosDelCatalogo(Texto("q"), Texto("autor"), Texto("editorial"), Texto("categoria"), Texto("formato"), Texto("precioMin"), Texto("precioMax"), Texto("disponible") == "1");

        if (filtros.Formato is not null and not ("impresa" or "digital"))
        {
            return (null, filtros, "El formato debe ser impreso o digital.");
        }

        if (Texto("disponible") is not (null or "1"))
        {
            return (null, filtros, RechazoDeBusquedaEnPantalla.FiltroDesconocido);
        }

        if (!TryPrecio(filtros.PrecioMinimo, out var minimo) || !TryPrecio(filtros.PrecioMaximo, out var maximo))
        {
            return (null, filtros, "El precio debe ser un número en soles, por ejemplo 100 o 49,90.");
        }

        if (minimo is { } a && maximo is { } b && a > b)
        {
            return (null, filtros, "El precio mínimo no puede ser mayor que el máximo.");
        }

        var paginaPedida = 1;
        if (Texto("pagina") is { } texto && (!int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out paginaPedida) || paginaPedida < 1))
        {
            return (null, filtros, "La página debe ser un número positivo.");
        }

        FormatoDeEdicion? formato = filtros.Formato switch { "impresa" => FormatoDeEdicion.Impresa, "digital" => FormatoDeEdicion.Digital, _ => null };
        return (new BusquedaDeObras(filtros.Texto, filtros.Autor, filtros.Editorial, filtros.Categoria, formato, minimo, maximo, filtros.SoloDisponibles, paginaPedida, TamanoDePagina), filtros, null);
    }

    private static bool TryPrecio(string? texto, out decimal? valor)
    {
        valor = null;
        if (texto is null)
        {
            return true;
        }

        if (decimal.TryParse(texto.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var numero) && numero >= 0 && numero <= 9_999_999.99m)
        {
            valor = numero;
            return true;
        }

        return false;
    }

    // ---------- Del contrato a la vista ----------

    internal static TarjetaDeObra ATarjeta(ResumenDeObra obra)
    {
        var ediciones = obra.Ediciones.Select(AEdicion).ToList();
        var desde = ediciones.Count == 0 ? string.Empty : "Desde " + FormatoPeruano.Soles(ediciones.Min(e => e.Precio));
        return new TarjetaDeObra(obra.ObraId, obra.Titulo, obra.Autor, obra.Categoria, obra.PortadaHuella, desde, ediciones);
    }

    /// <summary>
    /// Las sucursales de la ficha de un impreso (CAR-42, CAR-43): las de la última lista conocida y las que informa el stock. Con dato, cada una con su vendible, y solo se pueden elegir las que tienen unidades (como máximo la menor cantidad
    /// entre 20 y lo vendible); sin dato, todas, sin cantidades, y el checkout valida el stock. Se preselecciona la última elegida solo si consta que tiene stock.
    /// </summary>
    internal static IReadOnlyList<OpcionDeSucursal> Opciones(DisponibilidadDeEdicion disponibilidad, SucursalesParaElegir conocidas)
    {
        var conDato = disponibilidad.Estado is EstadoDeDisponibilidadDelCatalogo.Disponible or EstadoDeDisponibilidadDelCatalogo.Agotada;
        var nombres = conocidas.Sucursales.ToDictionary(s => s.Codigo, s => s.Nombre, StringComparer.Ordinal);
        foreach (var fuente in disponibilidad.PorFuente)
        {
            nombres.TryAdd(fuente.CodigoDeFuente, fuente.NombreDeFuente);
        }

        return [.. nombres.Select(par =>
        {
            int? vendible = conDato ? Math.Max(0, disponibilidad.PorFuente.Where(f => f.CodigoDeFuente == par.Key).Sum(f => f.Vendible)) : null;
            var sePuede = vendible is null or > 0;
            var texto = vendible switch
            {
                null => par.Value,
                0 => $"{par.Value} — sin stock",
                1 => $"{par.Value} — 1 disponible",
                { } n => $"{par.Value} — {n} disponibles",
            };
            return new OpcionDeSucursal(
                par.Key,
                par.Value,
                vendible,
                sePuede,
                vendible > 0 && par.Key == conocidas.CodigoElegido,
                Math.Min(vendible ?? CarritoController.MaximoDeUnidades, CarritoController.MaximoDeUnidades),
                texto,
                EstadoDeStock(vendible ?? 0),
                IconoDeStock(vendible ?? 0));
        })];
    }

    /// <summary>El estado de la pestaña de un formato (FIC-13, FIC-20): solo mapea el estado y la frescura que entrega el catálogo, sin recalcular los 10 minutos.</summary>
    internal static PestanaDeFormato Pestana(FormatoDeEdicion formato, EdicionDeObra? edicion, bool activa)
    {
        var esDigital = formato == FormatoDeEdicion.Digital;
        var rotulo = esDigital ? "Libro digital" : "Libro físico";
        var (leyenda, tono) = edicion is null
            ? ("Sin edición", "error")
            : edicion.Disponibilidad.Estado switch
            {
                EstadoDeDisponibilidadDelCatalogo.Disponible => ("Con stock", "exito"),
                EstadoDeDisponibilidadDelCatalogo.Agotada => ("Sin stock", "error"),
                EstadoDeDisponibilidadDelCatalogo.DisponibleAlInstante => ("Se ofrece", "exito"),
                EstadoDeDisponibilidadDelCatalogo.NoSeOfrece => esDigital ? ("No se ofrece", "error") : ("Sin stock", "error"),
                _ => ("Sin confirmar", "aviso"),
            };
        return new PestanaDeFormato(esDigital ? "digital" : "impresa", rotulo, leyenda, tono, activa, edicion is null);
    }

    internal static EdicionDeLaVista AEdicion(EdicionDeObra edicion)
    {
        var d = edicion.Disponibilidad;
        var esDigital = edicion.Formato == FormatoDeEdicion.Digital;
        string? aviso = null;
        DisponibilidadVista vista;
        switch (d.Estado)
        {
            case EstadoDeDisponibilidadDelCatalogo.DisponibleAlInstante:
                vista = DisponibilidadVista.DisponibleAlInstante();
                break;
            case EstadoDeDisponibilidadDelCatalogo.NoSeOfrece:
                vista = new DisponibilidadVista(EstadoDeDisponibilidadWeb.NoSePuedeConfirmar, "No se ofrece", "candado", "badge-neutral");
                aviso = MotivoDeNoOfrecer(d.Motivo);
                break;
            case EstadoDeDisponibilidadDelCatalogo.NoSePuedeConfirmar:
                vista = DisponibilidadVista.NoSePuedeConfirmar();
                aviso = "No podemos confirmar el stock ahora. Intenta de nuevo en unos minutos.";
                break;
            case EstadoDeDisponibilidadDelCatalogo.Agotada:
                vista = DisponibilidadVista.Agotado();
                break;
            default:
                vista = DisponibilidadVista.EnSucursales(Math.Max(1, d.PorFuente.Count(f => f.Vendible > 0)));
                break;
        }

        if (d.Frescura == FrescuraDeLaDisponibilidad.PuedeEstarDesactualizada)
        {
            aviso = "La disponibilidad puede estar desactualizada (último dato de hace menos de 10 minutos).";
        }

        // Se ofrece comprar una digital a la venta y un impreso con stock o sin poder confirmarlo (CAT-12: se valida al iniciar el checkout); agotado en toda la red o fuera de venta, no.
        var sePuedeAgregar = esDigital
            ? d.Estado == EstadoDeDisponibilidadDelCatalogo.DisponibleAlInstante
            : d.Estado is EstadoDeDisponibilidadDelCatalogo.Disponible or EstadoDeDisponibilidadDelCatalogo.NoSePuedeConfirmar;
        return new EdicionDeLaVista(edicion.EdicionId, esDigital, edicion.Isbn, edicion.Precio, FormatoPeruano.Soles(edicion.Precio), vista, aviso, sePuedeAgregar, edicion.Datos);
    }

    private static string EstadoDeStock(int vendible) => vendible <= 0 ? "Sin stock" : vendible <= 2 ? "Pocas unidades" : "Disponible";

    private static string IconoDeStock(int vendible) => vendible <= 0 ? "agotado" : vendible <= 2 ? "aviso" : "exito";

    private static string MotivoDeNoOfrecer(MotivoDeNoDisponibleDeEdicion? motivo) => motivo switch
    {
        MotivoDeNoDisponibleDeEdicion.LicenciaVencida => "La licencia de esta edición digital venció y ya no se vende.",
        MotivoDeNoDisponibleDeEdicion.SinPeru => "La licencia de esta edición digital no incluye Perú.",
        MotivoDeNoDisponibleDeEdicion.RetiradaDeLaVenta => "Esta edición digital se retiró de la venta.",
        MotivoDeNoDisponibleDeEdicion.DadaDeBaja => "Esta edición ya no está en el catálogo.",
        _ => "Esta edición digital no está disponible por ahora.",
    };
}
