using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary><see cref="IBusquedaEnPedidos"/> (<c>web-busqueda-en-listas</c> T07): exige una persona con sesión (cada lista ya comprobó su propio alcance) y no consume el límite de consultas de Pedidos, como las demás lecturas para otros módulos.</summary>
internal sealed class BusquedaEnPedidosDeLaAplicacion(AutorizadorDePedidos autorizador, IRepositorioDePedidos pedidos) : IBusquedaEnPedidos
{
    public Task<Resultado<IReadOnlyList<Guid>>> LineasPorTitulo(string parte, CancellationToken cancelacion = default) =>
        ParaUnaPersona<IReadOnlyList<Guid>>(
            async () => string.IsNullOrWhiteSpace(parte) ? [] : await pedidos.LineasPorTitulo(parte, cancelacion).ConfigureAwait(false), cancelacion);

    public Task<Resultado<IReadOnlyList<Guid>>> PedidosPorNumero(string comienzo, CancellationToken cancelacion = default) =>
        ParaUnaPersona<IReadOnlyList<Guid>>(
            async () => string.IsNullOrWhiteSpace(comienzo) ? [] : await pedidos.PedidosPorNumero(comienzo, cancelacion).ConfigureAwait(false), cancelacion);

    public Task<Resultado<IReadOnlyList<NumeroDeUnPedido>>> Numeros(IReadOnlyCollection<Guid> pedidoIds, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(pedidoIds);
        return ParaUnaPersona<IReadOnlyList<NumeroDeUnPedido>>(
            async () => pedidoIds.Count == 0
                ? []
                : [.. (await pedidos.NumerosDe(pedidoIds, null, cancelacion).ConfigureAwait(false)).Select(p => new NumeroDeUnPedido(p.Key, p.Value))],
            cancelacion);
    }

    private async Task<Resultado<T>> ParaUnaPersona<T>(Func<Task<T>> lectura, CancellationToken cancelacion) =>
        await autorizador.ExigirPersona(cancelacion).ConfigureAwait(false) is { } rechazo ? Resultado<T>.Fallo(rechazo) : Resultado<T>.Exito(await lectura().ConfigureAwait(false));
}
