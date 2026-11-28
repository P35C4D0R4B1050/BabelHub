namespace BabelHub.Ecommerce.Domain.Web;

/// <summary>
/// El periodo de los indicadores (<c>ecommerce-indicadores</c> KPI-03): 7, 30 o 90 días de calendario de Lima que terminan hoy. <see cref="Desde"/> y <see cref="Hasta"/> se incluyen; en instantes va desde las 00:00 del primero hasta las 00:00
/// del día siguiente al último, sin incluirlas.
/// </summary>
public sealed record PeriodoDeIndicadores
{
    public const int DiasPorOmision = 30;

    /// <summary>Lima no cambia de hora: UTC−5 todo el año.</summary>
    private static readonly TimeSpan DesfaseDeLima = TimeSpan.FromHours(-5);

    private PeriodoDeIndicadores(int dias, DateOnly hasta)
    {
        Dias = dias;
        Hasta = hasta;
        Desde = hasta.AddDays(1 - dias);
    }

    public int Dias { get; }

    public DateOnly Desde { get; }

    public DateOnly Hasta { get; }

    public DateTimeOffset DesdeElInstante => Medianoche(Desde);

    public DateTimeOffset HastaElInstante => Medianoche(Hasta.AddDays(1));

    /// <summary>El periodo tal como llega en la dirección: sin él, 30 días; cualquier otro texto que no sea uno de los tres no se admite (KPI-22).</summary>
    public static PeriodoDeIndicadores? Crear(string? pedido, DateTimeOffset ahora)
    {
        int? dias = pedido switch
        {
            null or "" => DiasPorOmision,
            "7" => 7,
            "30" => 30,
            "90" => 90,
            _ => null,
        };
        return dias is { } numero ? new PeriodoDeIndicadores(numero, DateOnly.FromDateTime(ahora.ToOffset(DesfaseDeLima).DateTime)) : null;
    }

    public bool Incluye(DateTimeOffset instante) => instante >= DesdeElInstante && instante < HastaElInstante;

    private static DateTimeOffset Medianoche(DateOnly dia) => new(dia.ToDateTime(TimeOnly.MinValue), DesfaseDeLima);
}
