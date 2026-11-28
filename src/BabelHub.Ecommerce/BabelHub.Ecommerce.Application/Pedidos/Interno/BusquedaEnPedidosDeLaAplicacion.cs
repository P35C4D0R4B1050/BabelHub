using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary><see cref="IBusquedaEnPedidos"/> (<c>web-busqueda-en-listas</c> T07): exige una persona con sesión (los números, de la administración central; el título, además, de cualquier persona con sus propias líneas) y no consume el límite de consultas de Pedidos, como las demás lecturas para otros módulos.</summary>
internal sealed class BusquedaEnPedidosDeLaAplicacion(AutorizadorDePedidos autorizador, IRepositorioDePedidos pedidos) : IBusquedaEnPedidos
{
    public async Task<Resultado<IReadOnlyList<Guid>>> LineasPorTitulo(string parte, IReadOnlyCollection<Guid>? entreEstasLineas, CancellationToken cancelacion = default)
    {
        // Comparar contra todas las líneas es solo de la administración central (BUS-14).
        var rechazo = entreEstasLineas is null ? await SoloLaAdministracion(cancelacion).ConfigureAwait(false) : await autorizador.ExigirPersona(cancelacion).ConfigureAwait(false);
        if (rechazo is not null)
        {
            return Resultado<IReadOnlyList<Guid>>.Fallo(rechazo);
        }

        return Resultado<IReadOnlyList<Guid>>.Exito(
            string.IsNullOrWhiteSpace(parte) || entreEstasLineas is { Count: 0 } ? [] : await pedidos.LineasPorTitulo(parte, entreEstasLineas, cancelacion).ConfigureAwait(false));
    }

    public Task<Resultado<IReadOnlyList<Guid>>> PedidosPorNumero(string comienzo, CancellationToken cancelacion = default) =>
        DeLaAdministracion<IReadOnlyList<Guid>>(
            async () => string.IsNullOrWhiteSpace(comienzo) ? [] : await pedidos.PedidosPorNumero(comienzo, cancelacion).ConfigureAwait(false), cancelacion);

    public Task<Resultado<IReadOnlyList<NumeroDeUnPedido>>> Numeros(IReadOnlyCollection<Guid> pedidoIds, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(pedidoIds);
        return DeLaAdministracion<IReadOnlyList<NumeroDeUnPedido>>(
            async () => pedidoIds.Count == 0
                ? []
                : [.. (await pedidos.NumerosDe(pedidoIds, null, cancelacion).ConfigureAwait(false)).Select(p => new NumeroDeUnPedido(p.Key, p.Value))],
            cancelacion);
    }

    private async Task<ErrorDeAplicacion?> SoloLaAdministracion(CancellationToken cancelacion) =>
        (await autorizador.ExigirRol(OperacionDePedidos.Administracion, cancelacion).ConfigureAwait(false)).Error;

    private async Task<Resultado<T>> DeLaAdministracion<T>(Func<Task<T>> lectura, CancellationToken cancelacion) =>
        await SoloLaAdministracion(cancelacion).ConfigureAwait(false) is { } rechazo ? Resultado<T>.Fallo(rechazo) : Resultado<T>.Exito(await lectura().ConfigureAwait(false));
}
