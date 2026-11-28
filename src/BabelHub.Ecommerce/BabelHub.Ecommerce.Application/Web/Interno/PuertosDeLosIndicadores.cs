namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>
/// Corre un cálculo con dependencias propias (<c>ecommerce-indicadores</c> plan §5): los seis grupos van a la vez y no comparten conexiones ni estado. El actor, el origen y la credencial son los de la petición en curso (viajan con el flujo
/// asíncrono): nunca salen de un parámetro ni se calcula como «sistema».
/// </summary>
public interface IAlcanceDeCalculo
{
    Task<T> Calcular<TServicio, T>(Func<TServicio, CancellationToken, Task<T>> calculo, CancellationToken cancelacion = default)
        where TServicio : notnull;
}

/// <summary>El plazo máximo de cálculo de cada grupo (KPI-23, SEG-14).</summary>
public sealed record OpcionesDeIndicadores(TimeSpan PlazoPorGrupo)
{
    public OpcionesDeIndicadores()
        : this(TimeSpan.FromSeconds(10))
    {
    }
}
