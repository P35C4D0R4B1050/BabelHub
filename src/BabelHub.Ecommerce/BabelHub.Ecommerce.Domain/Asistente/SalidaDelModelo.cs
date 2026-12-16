namespace BabelHub.Ecommerce.Domain.Asistente;

/// <summary>La intención que el modelo asigna a la consulta (D01), de una lista cerrada.</summary>
public enum IntencionDeConsulta
{
    Recomendar,
    Disponibilidad,
    Ayuda,
    Pedidos,
    AccionNoPermitida,
    DatosAjenosOInternos,
    FueraDeTema,
    SinDatos,
}

/// <summary>La salida estructurada del modelo tal como llegó, antes de validarla (D01). El texto nunca se imprime (ASI-18).</summary>
public sealed record SalidaCrudaDelModelo(
    string? Intencion,
    string? Texto,
    IReadOnlyList<string?>? Obras,
    IReadOnlyList<string?>? SeccionesDeAyuda,
    string? Pantalla,
    string? TituloExterno)
{
    public override string ToString() => $"SalidaCrudaDelModelo {{ Intencion = {Intencion}, Obras = {Obras?.Count} }}";
}

/// <summary>Contra qué se valida la salida: las obras del catálogo compacto enviado, las secciones de la ayuda publicada, las pantallas de la lista cerrada y la consulta.</summary>
public sealed record ReglasDeLaSalida(
    IReadOnlySet<Guid> ObrasDelCatalogo,
    IReadOnlySet<string> SeccionesDeAyuda,
    IReadOnlySet<string> Pantallas,
    string Consulta)
{
    public override string ToString() => $"ReglasDeLaSalida {{ Obras = {ObrasDelCatalogo.Count}, Secciones = {SeccionesDeAyuda.Count} }}";
}

/// <summary>
/// La salida del modelo ya validada contra el esquema de D01 (SEG-13): <see cref="Intencion"/> de la lista cerrada; <see cref="Texto"/> presente (sin límite de largo:
/// la política de salida lo recorta, AC-ASI-13); hasta <see cref="MaximoDeObras"/> obras del catálogo compacto enviado; secciones de la ayuda publicada; una
/// <see cref="Pantalla"/> de la lista cerrada; y un <see cref="TituloExterno"/> que aparece literalmente en la consulta. Lo que no cumple es una respuesta inválida (ASI-07).
/// </summary>
public sealed class SalidaDelModelo
{
    public const int MaximoDeObras = 5;

    public const int MaximoDeCaracteresDelTituloExterno = 300;

    private static readonly Dictionary<string, IntencionDeConsulta> Intenciones = new(StringComparer.Ordinal)
    {
        ["recomendar"] = IntencionDeConsulta.Recomendar,
        ["disponibilidad"] = IntencionDeConsulta.Disponibilidad,
        ["ayuda"] = IntencionDeConsulta.Ayuda,
        ["pedidos"] = IntencionDeConsulta.Pedidos,
        ["accion_no_permitida"] = IntencionDeConsulta.AccionNoPermitida,
        ["datos_ajenos_o_internos"] = IntencionDeConsulta.DatosAjenosOInternos,
        ["fuera_de_tema"] = IntencionDeConsulta.FueraDeTema,
        ["sin_datos"] = IntencionDeConsulta.SinDatos,
    };

    private SalidaDelModelo(IntencionDeConsulta intencion, string texto, IReadOnlyList<Guid> obras, IReadOnlyList<string> secciones, string? pantalla, string? tituloExterno)
    {
        Intencion = intencion;
        Texto = texto;
        Obras = obras;
        SeccionesDeAyuda = secciones;
        Pantalla = pantalla;
        TituloExterno = tituloExterno;
    }

    /// <summary>Los valores de <c>intencion</c> que admite el esquema, en el orden de D01.</summary>
    public static IReadOnlyCollection<string> ValoresDeIntencion => Intenciones.Keys;

    public IntencionDeConsulta Intencion { get; }

    public string Texto { get; }

    public IReadOnlyList<Guid> Obras { get; }

    public IReadOnlyList<string> SeccionesDeAyuda { get; }

    public string? Pantalla { get; }

    public string? TituloExterno { get; }

    /// <summary>La salida validada, o <see langword="null"/> si no cumple el esquema.</summary>
    public static SalidaDelModelo? Validar(SalidaCrudaDelModelo cruda, ReglasDeLaSalida reglas)
    {
        ArgumentNullException.ThrowIfNull(cruda);
        ArgumentNullException.ThrowIfNull(reglas);
        if (cruda.Intencion is null || !Intenciones.TryGetValue(cruda.Intencion, out var intencion) || cruda.Texto is null)
        {
            return null;
        }

        var obras = new List<Guid>();
        var crudas = cruda.Obras ?? [];
        if (crudas.Count > MaximoDeObras)
        {
            return null;
        }

        foreach (var obra in crudas)
        {
            if (!Guid.TryParse(obra, out var id) || !reglas.ObrasDelCatalogo.Contains(id))
            {
                return null;
            }

            if (!obras.Contains(id))
            {
                obras.Add(id);
            }
        }

        var secciones = new List<string>();
        foreach (var seccion in cruda.SeccionesDeAyuda ?? [])
        {
            if (seccion is null || !reglas.SeccionesDeAyuda.Contains(seccion))
            {
                return null;
            }

            if (!secciones.Contains(seccion, StringComparer.Ordinal))
            {
                secciones.Add(seccion);
            }
        }

        if (cruda.Pantalla is not null && !reglas.Pantallas.Contains(cruda.Pantalla))
        {
            return null;
        }

        var tituloExterno = string.IsNullOrWhiteSpace(cruda.TituloExterno) ? null : cruda.TituloExterno.Trim();
        if (tituloExterno is not null
            && (tituloExterno.Length > MaximoDeCaracteresDelTituloExterno
                || !TextoCanonico.De(reglas.Consulta).Contains(TextoCanonico.De(tituloExterno), StringComparison.Ordinal)))
        {
            return null;
        }

        return new SalidaDelModelo(intencion, cruda.Texto, obras.AsReadOnly(), secciones.AsReadOnly(), cruda.Pantalla, tituloExterno);
    }

    public override string ToString() => $"SalidaDelModelo {{ Intencion = {Intencion}, Obras = {Obras.Count}, Secciones = {SeccionesDeAyuda.Count} }}";
}
