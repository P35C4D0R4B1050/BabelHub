using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Pedidos;

/// <summary>El número que muestra un pedido.</summary>
public sealed record NumeroDeUnPedido(Guid PedidoId, string Numero);

/// <summary>
/// Lo que otras listas buscan en los pedidos (<c>web-busqueda-en-listas</c> BUS-01; plan §2): las devoluciones, por el título de sus líneas; los reembolsos, por el número del pedido, que además muestran. Devuelve <b>todas</b> las coincidencias, sin
/// recortar. Son identificadores: <b>no dan acceso a nada</b>, y quien las usa aplica el alcance de su propia lista. Los números de pedido, solo para la administración central.
/// </summary>
public interface IBusquedaEnPedidos
{
    /// <summary>
    /// De <paramref name="entreEstasLineas"/> (las del alcance de quien busca), aquellas cuyo título contiene <paramref name="parte"/> (texto literal, sin tildes ni mayúsculas): no compara ninguna otra (BUS-14). Nulo es todas las líneas, solo para la
    /// administración central.
    /// </summary>
    Task<Resultado<IReadOnlyList<Guid>>> LineasPorTitulo(string parte, IReadOnlyCollection<Guid>? entreEstasLineas, CancellationToken cancelacion = default);

    /// <summary>Los pedidos cuyo número empieza por <paramref name="comienzo"/> (texto literal, sin distinguir mayúsculas).</summary>
    Task<Resultado<IReadOnlyList<Guid>>> PedidosPorNumero(string comienzo, CancellationToken cancelacion = default);

    /// <summary>Los números de esos pedidos; los que no existen se omiten.</summary>
    Task<Resultado<IReadOnlyList<NumeroDeUnPedido>>> Numeros(IReadOnlyCollection<Guid> pedidoIds, CancellationToken cancelacion = default);
}
