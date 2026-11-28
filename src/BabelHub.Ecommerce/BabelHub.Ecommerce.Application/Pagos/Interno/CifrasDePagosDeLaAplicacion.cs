using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Pagos.Interno;

/// <summary>Las lecturas de solo lectura de las cifras sobre el esquema de Pagos.</summary>
internal interface ILecturasDeCifrasDePagos
{
    Task<IReadOnlyList<CobroAprobado>> CobrosAprobados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default);

    Task<IReadOnlyList<ReembolsoCompletado>> ReembolsosCompletados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default);
}

/// <summary>
/// <see cref="ICifrasDeCobros"/> e <see cref="ICifrasDeReembolsos"/> (<c>ecommerce-indicadores</c> KPI-02, plan §4): solo la administración central o un encargado con sucursal, comprobado antes de leer, con un acceso denegado por intento.
/// Pagos no conoce sucursales: quien limita por sucursal es Pedidos al clasificar las líneas.
/// </summary>
internal sealed class CifrasDePagosDeLaAplicacion(AutorizadorDePagos autorizador, ILecturasDeCifrasDePagos lecturas, IUnidadDeTrabajo unidad) : ICifrasDeCobros, ICifrasDeReembolsos
{
    /// <summary>El periodo más largo de los indicadores son 90 días; uno más cubre los extremos.</summary>
    private const int MaximoDeDias = 91;

    public Task<Resultado<IReadOnlyList<CobroAprobado>>> Aprobados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default) =>
        Leer(desde, hasta, lecturas.CobrosAprobados, cancelacion);

    public Task<Resultado<IReadOnlyList<ReembolsoCompletado>>> Completados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default) =>
        Leer(desde, hasta, lecturas.ReembolsosCompletados, cancelacion);

    private async Task<Resultado<IReadOnlyList<T>>> Leer<T>(
        DateTimeOffset desde, DateTimeOffset hasta, Func<DateTimeOffset, DateTimeOffset, CancellationToken, Task<IReadOnlyList<T>>> leer, CancellationToken cancelacion)
    {
        if (await autorizador.ExigirCifras(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<IReadOnlyList<T>>.Fallo(rechazo);
        }

        if (hasta <= desde || hasta - desde > TimeSpan.FromDays(MaximoDeDias))
        {
            return Resultado<IReadOnlyList<T>>.Fallo(new ErrorDeAplicacion(
                CategoriaDeError.Validacion, ClavesDePagos.ValidacionFallida, [new ErrorDeCampo("hasta", ConstructorDeValidacion.FueraDeRango)]));
        }

        return Resultado<IReadOnlyList<T>>.Exito(await unidad.Ejecutar(token => leer(desde, hasta, token), cancelacion).ConfigureAwait(false));
    }
}
