using System.Text.RegularExpressions;

namespace BabelHub.Inventario.Application.Plataforma;

/// <summary>
/// Clave estable y tipada de una política de límite. Los demás módulos nombran las políticas con ella: los valores
/// (máximo, ventana, bloqueo) son datos de la plataforma (D04) y no salen de su Dominio.
/// </summary>
public readonly partial record struct ClaveDePolitica
{
    public ClaveDePolitica(string valor)
    {
        if (string.IsNullOrEmpty(valor) || !Forma().IsMatch(valor))
        {
            throw new ArgumentException("La clave de política es un identificador estable en minúsculas, con guiones.", nameof(valor));
        }

        Valor = valor;
    }

    public string Valor { get; }

    public override string ToString() => Valor;

    [GeneratedRegex("^[a-z][a-z0-9-]{1,62}$", RegexOptions.CultureInvariant)]
    private static partial Regex Forma();
}

/// <summary>Claves de las políticas del Inventario (los valores están en el Dominio de Plataforma).</summary>
public static class PoliticasDeLimite
{
    public static ClaveDePolitica AjustesDelPersonal { get; } = new("ajustes-del-personal");

    public static ClaveDePolitica TrasladosDelPersonal { get; } = new("traslados-del-personal");

    /// <summary>Reservas iniciadas por un cliente: 5 por hora (SEL-14).</summary>
    public static ClaveDePolitica ReservasPorHoraPorCliente { get; } = new("reservas-por-hora-por-cliente");

    /// <summary>Reservas iniciadas desde un mismo origen: 10 por hora (SEL-19).</summary>
    public static ClaveDePolitica ReservasPorHoraPorOrigen { get; } = new("reservas-por-hora-por-origen");

    public static ClaveDePolitica SolicitudesPorUsuario { get; } = new("solicitudes-por-usuario");

    public static ClaveDePolitica SolicitudesPorHuellaDirecta { get; } = new("solicitudes-por-huella-directa");

    /// <summary>Las sugerencias de búsqueda, con su cupo propio de 20 por minuto y usuario (BUS-22).</summary>
    public static ClaveDePolitica SugerenciasPorUsuario { get; } = new("sugerencias-por-usuario");

    /// <summary>Los límites generales de uso (con respaldo local), aparte de las políticas críticas de <see cref="Todas"/>.</summary>
    public static IReadOnlyList<ClaveDePolitica> Generales { get; } =
        [SolicitudesPorUsuario, SolicitudesPorHuellaDirecta, SugerenciasPorUsuario];

    public static IReadOnlyList<ClaveDePolitica> Todas { get; } = [AjustesDelPersonal, TrasladosDelPersonal, ReservasPorHoraPorCliente, ReservasPorHoraPorOrigen];
}
