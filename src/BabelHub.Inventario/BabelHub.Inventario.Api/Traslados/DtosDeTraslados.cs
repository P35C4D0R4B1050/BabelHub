using System.Text.Json.Serialization;
using BabelHub.Shared.Contratos.Inventario;

namespace BabelHub.Inventario.Api.Traslados;

/// <summary>
/// Los traslados vinculados a un pedido (TRA-11), del más reciente al más antiguo. Operación que <c>inventario-traslados</c> pide a ECO-0 (<c>GET /pedidos/{pedidoId}/traslados</c>, nombre <c>inventario.traslados.de-un-pedido</c>): el
/// DTO vive en la Api del Inventario como supuesto de contrato mientras tanto.
/// </summary>
public sealed record TrasladosDeUnPedidoDto(
    [property: JsonPropertyName("traslados")] IReadOnlyList<TrasladoDto> Traslados);
