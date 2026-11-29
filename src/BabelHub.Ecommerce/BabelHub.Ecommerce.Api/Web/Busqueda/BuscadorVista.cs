using System.Globalization;
using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Web.Busqueda;

public sealed record OpcionDeFiltro(string Valor, string Texto);

/// <summary>Un filtro del embudo: una lista de opciones, con «sin elegir» primero, una casilla (<see cref="EsCasilla"/>) o un dato que se escribe (<see cref="EsEscrito"/>). <see cref="Valor"/> nulo: no está aplicado.</summary>
public sealed record FiltroDeLista(string Nombre, string Titulo, string? Valor, IReadOnlyList<OpcionDeFiltro> Opciones, string SinElegir = "Todos", bool EsCasilla = false)
{
    public const string Marcada = "si";

    /// <summary>Se escribe (la categoría, un precio) en lugar de elegirse.</summary>
    public bool EsEscrito { get; init; }

    /// <summary>El tope de caracteres de un filtro escrito.</summary>
    public int Maximo { get; init; } = ReglasDeBusqueda.MaximoDeCaracteres;

    /// <summary>El teclado que conviene a un filtro escrito (<c>decimal</c> en un precio).</summary>
    public string? ModoDeEntrada { get; init; }

    /// <summary>El tipo del dato que se escribe (<c>date</c> en una fecha).</summary>
    public string TipoDeEntrada { get; init; } = "text";

    /// <summary>La casilla aparte (por ejemplo «Solo demorados»).</summary>
    public static FiltroDeLista Casilla(string nombre, string titulo, bool marcada, string valor = Marcada) =>
        new(nombre, titulo, marcada ? valor : null, [new OpcionDeFiltro(valor, titulo)], EsCasilla: true);

    public static FiltroDeLista Escrito(string nombre, string titulo, string? valor, int maximo = ReglasDeBusqueda.MaximoDeCaracteres, string? modoDeEntrada = null) =>
        new(nombre, titulo, valor, []) { EsEscrito = true, Maximo = maximo, ModoDeEntrada = modoDeEntrada };

    /// <summary>Un filtro por sucursal; la elegida figura aunque la lista conocida no la traiga, para poder verla y quitarla. Sin opciones no se ofrece.</summary>
    public static FiltroDeLista DeSucursal(string nombre, string titulo, string? elegida, IReadOnlyList<OpcionDeFiltro> conocidas) =>
        new(nombre, titulo, elegida, elegida is null || conocidas.Any(o => o.Valor == elegida) ? conocidas : [.. conocidas, new OpcionDeFiltro(elegida, elegida)], "Todas");

    /// <summary>Lo elegido, como se lee en la ficha del filtro activo.</summary>
    public string? TextoElegido => Valor is null ? null : EsCasilla ? Titulo : $"{Titulo}: {Opciones.FirstOrDefault(o => o.Valor == Valor)?.Texto ?? Valor}";
}

/// <summary>
/// El campo de texto de una lista. <see cref="Sugerencias"/> es la dirección de sus sugerencias (nulo si la lista no sugiere): solo la usa el guion, sin él no aparece ningún control (BUS-09).
/// </summary>
public sealed record CampoDeBusquedaEnPantalla(string Etiqueta, string? Valor, string? Sugerencias = null, int Maximo = ReglasDeBusqueda.MaximoDeCaracteres, string Nombre = "q");

/// <summary>
/// El buscador común de las tablas y listas (<c>web-busqueda-en-listas</c> T15; BUS-04 a BUS-06, BUS-09): el campo de texto, los filtros reunidos en un embudo con su contador, y las direcciones para quitarlos. Es un formulario normal: al
/// enviarlo se empieza en la primera página, porque la página no es un campo suyo. No decide qué se encuentra: eso es de la Aplicación.
/// </summary>
public sealed record BuscadorVista(string Ruta, string Nombre, CampoDeBusquedaEnPantalla? Campo, IReadOnlyList<FiltroDeLista> Filtros)
{
    /// <summary>Parámetros de la pantalla que no son búsqueda ni filtro (el orden, la pestaña) y viajan con el formulario.</summary>
    public IReadOnlyList<KeyValuePair<string, string?>> Conservar { get; init; } = [];

    /// <summary>
    /// El formulario se envía por <c>POST</c> con antifalsificación (Usuarios, BUS-13): nada de lo escrito va en la dirección, el campo no se autocompleta y quitar un filtro es otro botón de envío (campo <see cref="CampoDeQuitar"/>), nunca un enlace con lo buscado.
    /// </summary>
    public bool PorEnvio { get; init; }

    /// <summary>El botón que, enviado por <c>POST</c>, quita un filtro (su nombre) o todos (<see cref="TodosLosFiltros"/>).</summary>
    public const string CampoDeQuitar = "quitar";

    public const string TodosLosFiltros = "filtros";

    /// <summary>Por qué no se buscó (BUS-15); nunca repite el valor rechazado.</summary>
    public string? Error { get; init; }

    /// <summary>
    /// La región que htmx reemplaza al enviar, si la lista la tiene (el catálogo de la tienda). El formulario queda fuera de ella: la respuesta parcial repone además, fuera de banda, lo que cambia en el buscador (<see cref="ParteDelBuscador"/>).
    /// </summary>
    public string? DestinoHtmx { get; init; }

    /// <summary>Lo que htmx muestra mientras llega la respuesta.</summary>
    public string? IndicadorHtmx { get; init; }

    public int Aplicados => Filtros.Count(f => f.Valor is not null);

    public bool HayCriterio => !string.IsNullOrEmpty(Campo?.Valor) || Aplicados > 0;

    public string ResumenDeFiltros => Aplicados switch
    {
        0 => "ninguno aplicado",
        1 => "1 aplicado",
        var n => n.ToString(CultureInfo.InvariantCulture) + " aplicados",
    };

    /// <summary>Lo buscado y filtrado, para que la paginación lo conserve (BUS-05).</summary>
    public IReadOnlyList<KeyValuePair<string, string?>> Parametros =>
        [.. Conservar, .. Campo is null ? [] : new[] { new KeyValuePair<string, string?>(Campo.Nombre, Campo.Valor) }, .. Filtros.Select(f => new KeyValuePair<string, string?>(f.Nombre, f.Valor))];

    public string RutaSinFiltros => Direccion(Parametros.Where(p => Filtros.All(f => f.Nombre != p.Key)));

    public string RutaSinNada => Direccion(Conservar);

    public string RutaSin(FiltroDeLista filtro) => Direccion(Parametros.Where(p => p.Key != filtro.Nombre));

    /// <summary>La dirección de una página de la lista con lo buscado y filtrado (BUS-05); la primera no lleva su número.</summary>
    public string RutaDePagina(int pagina) =>
        Direccion(pagina > 1 ? Parametros.Append(new KeyValuePair<string, string?>("pagina", pagina.ToString(CultureInfo.InvariantCulture))) : Parametros);

    /// <summary>La dirección de las sugerencias de una lista; <paramref name="sucursal"/> o <paramref name="cuenta"/> cuando la pantalla es de una.</summary>
    public static string SugerenciasDe(string lista, string? sucursal = null, Guid? cuenta = null) =>
        "/sugerencias?lista=" + Uri.EscapeDataString(lista)
        + (sucursal is null ? string.Empty : "&sucursal=" + Uri.EscapeDataString(sucursal))
        + (cuenta is { } c ? "&cuenta=" + c.ToString("D") : string.Empty);

    /// <summary>Cuántos resultados hay, con su palabra (BUS-18).</summary>
    public static string Conteo(int total, string uno, string varios) => total.ToString(CultureInfo.InvariantCulture) + " " + (total == 1 ? uno : varios);

    private string Direccion(IEnumerable<KeyValuePair<string, string?>> parametros)
    {
        var consulta = string.Join('&', parametros.Where(p => !string.IsNullOrEmpty(p.Value)).Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));
        return consulta.Length == 0 ? Ruta : Ruta + "?" + consulta;
    }
}

/// <summary>Un trozo del buscador que cambia con lo buscado; <paramref name="FueraDeBanda"/> cuando viaja en una respuesta parcial de htmx.</summary>
public sealed record ParteDelBuscador(BuscadorVista Buscador, bool FueraDeBanda = false);

/// <summary>La pantalla de una búsqueda rechazada: el título de la lista, su buscador con la explicación y ningún resultado.</summary>
public sealed class BusquedaRechazadaVista : ModeloBaseDePagina
{
    public required string Encabezado { get; init; }

    public required BuscadorVista Buscador { get; init; }
}

/// <summary>Cómo se explica una búsqueda que la Aplicación no hace (BUS-15), sin repetir lo escrito.</summary>
public static class RechazoDeBusquedaEnPantalla
{
    public const string FiltroDesconocido = "Un filtro trae un valor que no existe en esta lista. Elige otro y vuelve a buscar.";

    public const string TextoDemasiadoLargo = "El texto es demasiado largo: admite hasta 100 caracteres.";

    public static string? Mensaje(ErrorDeAplicacion error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Categoria != CategoriaDeError.Validacion || error.Errores.Count == 0
            ? null
            : error.Errores.Any(e => e.Clave == ConstructorDeValidacion.DemasiadoLargo) ? TextoDemasiadoLargo : FiltroDesconocido;
    }

    /// <summary>Solo cuando todo lo rechazado son campos de la búsqueda: un error de otra cosa (la página) no se explica como búsqueda.</summary>
    public static string? Mensaje(ErrorDeAplicacion error, params string[] campos)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Errores.All(e => campos.Contains(e.Campo, StringComparer.Ordinal)) ? Mensaje(error) : null;
    }
}

/// <summary>La búsqueda rechazada de una lista (las de <c>web-paneles-de-gestion</c> la pintan con <c>ControladorDeGestion</c>, que antes comprueba el alcance).</summary>
public static class BusquedaRechazadaEnPantalla
{
    public static async Task<IActionResult> PintarBusquedaRechazada(
        this Controller controlador, ContextoDePagina pagina, BuscadorVista buscador, string mensaje, string titulo, CancellationToken cancelacion, AreaDeLaPagina area = AreaDeLaPagina.Tienda)
    {
        ArgumentNullException.ThrowIfNull(controlador);
        ArgumentNullException.ThrowIfNull(pagina);
        var vista = await pagina.Completar(new BusquedaRechazadaVista { Encabezado = titulo, Buscador = buscador with { Error = mensaje } }, titulo, area, cancelacion);
        controlador.Response.Headers.CacheControl = "no-store";
        controlador.Response.StatusCode = StatusCodes.Status400BadRequest;
        return controlador.View("~/Views/Shared/Busqueda/Rechazada.cshtml", vista);
    }
}
