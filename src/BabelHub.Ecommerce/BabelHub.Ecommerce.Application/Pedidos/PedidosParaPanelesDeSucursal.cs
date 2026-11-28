using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Pedidos;

/// <summary>
/// Lo que las pantallas de gestión leen de Pedidos (<c>web-paneles-de-gestion</c>): <b>solo el encargado de esa sucursal o la administración central</b>, comprobado en la Aplicación de Pedidos, y sin ningún dato de la cuenta de un cliente.
/// </summary>
public interface IPedidosParaPanelesDeSucursal
{
    public const int MaximoDeNumeros = 20;

    /// <summary>Los pedidos de recojo con al menos una línea de la sucursal confirmada sin traslado pendiente, recibida en la sucursal o en preparación (PNL-04; PED-02, PED-19).</summary>
    Task<Resultado<int>> ContarPorPreparar(string codigoDeSucursal, CancellationToken cancelacion = default);

    /// <summary>
    /// El número de los pedidos de esa lista (hasta 20) que quien mira puede ver. Los demás, y las compras aún sin pedido, <b>se omiten en silencio</b>: es la pantalla filtrando, no un intento de la persona, así que no se registra
    /// ningún acceso denegado (PNL-28, D08).
    /// </summary>
    Task<Resultado<IReadOnlyDictionary<Guid, string>>> NumerosVisibles(string codigoDeSucursal, IReadOnlyCollection<Guid> pedidoIds, CancellationToken cancelacion = default);
}
