using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.Ecommerce.Api.Gestion;

/// <summary>Cómo se nombra un valor en la dirección, en pantalla y con qué icono: el estado nunca depende solo del color.</summary>
public sealed record Etiqueta<T>(T Valor, string Clave, string Texto, string Icono, string Chip = "");

/// <summary>Las listas cerradas que usan los filtros y los formularios de gestión.</summary>
public static class EtiquetasDeGestion
{
    public static readonly IReadOnlyList<Etiqueta<EstadoDeStockDeGestion>> Stock =
    [
        new(EstadoDeStockDeGestion.SinStock, "sin-stock", "Sin stock vendible", "agotado", "bh-chip-error"),
        new(EstadoDeStockDeGestion.Bajo, "bajo", "Stock bajo", "aviso", "bh-chip-aviso"),
        new(EstadoDeStockDeGestion.Normal, "normal", "Con stock", "exito", "bh-chip-exito"),
    ];

    public static readonly IReadOnlyList<Etiqueta<MotivoDeAjusteDeGestion>> Ajustes =
    [
        new(MotivoDeAjusteDeGestion.Merma, "merma", "Merma", "aviso"),
        new(MotivoDeAjusteDeGestion.Danio, "danio", "Producto dañado", "error"),
        new(MotivoDeAjusteDeGestion.CorreccionDeConteo, "correccion-de-conteo", "Corrección de conteo", "documento"),
        new(MotivoDeAjusteDeGestion.IngresoDeMercaderia, "ingreso-de-mercaderia", "Ingreso de mercadería", "bandeja"),
        new(MotivoDeAjusteDeGestion.Devolucion, "devolucion", "Devolución de cliente", "devolver"),
    ];

    public static readonly IReadOnlyList<Etiqueta<EstadoDeTrasladoDeGestion>> Traslados =
    [
        new(EstadoDeTrasladoDeGestion.Solicitado, "solicitado", "Solicitado", "reloj", "bh-chip-aviso"),
        new(EstadoDeTrasladoDeGestion.Aprobado, "aprobado", "Aprobado", "documento", "bh-chip-info"),
        new(EstadoDeTrasladoDeGestion.EnTransito, "en-transito", "En tránsito", "camion", "bh-chip-info"),
        new(EstadoDeTrasladoDeGestion.Recibido, "recibido", "Recibido", "exito", "bh-chip-exito"),
        new(EstadoDeTrasladoDeGestion.Rechazado, "rechazado", "Rechazado", "error", "bh-chip-error"),
        new(EstadoDeTrasladoDeGestion.Cancelado, "cancelado", "Cancelado", "candado"),
    ];

    public static readonly IReadOnlyList<Etiqueta<AccionDeTraslado>> Acciones =
    [
        new(AccionDeTraslado.Aprobar, "aprobar", "Aprobar", "exito"),
        new(AccionDeTraslado.Rechazar, "rechazar", "Rechazar", "error"),
        new(AccionDeTraslado.Cancelar, "cancelar", "Cancelar traslado", "cerrar"),
        new(AccionDeTraslado.Despachar, "despachar", "Despachar", "camion"),
        new(AccionDeTraslado.Recibir, "recibir", "Recibir", "bandeja"),
        new(AccionDeTraslado.RegistrarGuia, "guia", "Registrar guía", "documento"),
    ];

    public const string HechoSolicitar = "solicitar";

    /// <summary>Lo que dice la lista tras cada acción aplicada.</summary>
    public static readonly IReadOnlyDictionary<string, string> AvisosDeTraslado = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [HechoSolicitar] = "Solicitud enviada",
        ["aprobar"] = "Traslado aprobado",
        ["rechazar"] = "Traslado rechazado",
        ["cancelar"] = "Traslado cancelado",
        ["despachar"] = "Traslado despachado",
        ["recibir"] = "Traslado recibido",
        ["guia"] = "Guía registrada",
    };

    /// <summary>El valor de la clave de una dirección; <see langword="false"/> si la clave no existe. Sin clave no hay filtro.</summary>
    public static bool Leer<T>(IReadOnlyList<Etiqueta<T>> lista, string? clave, out T? valor)
        where T : struct
    {
        ArgumentNullException.ThrowIfNull(lista);
        valor = null;
        if (string.IsNullOrEmpty(clave))
        {
            return true;
        }

        var encontrada = lista.FirstOrDefault(e => string.Equals(e.Clave, clave, StringComparison.Ordinal));
        valor = encontrada?.Valor;
        return encontrada is not null;
    }

    public static Etiqueta<T> De<T>(IReadOnlyList<Etiqueta<T>> lista, T valor)
        where T : struct
    {
        ArgumentNullException.ThrowIfNull(lista);
        return lista.First(e => EqualityComparer<T>.Default.Equals(e.Valor, valor));
    }
}
