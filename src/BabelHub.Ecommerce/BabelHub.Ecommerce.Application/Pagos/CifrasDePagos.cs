using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Pagos;

// Las cifras de Pagos para los indicadores (ecommerce-indicadores, plan §4). Solo la administración central o un encargado, comprobado en la Aplicación de Pagos. Entregan datos de toda la red también ante un encargado (Pagos no conoce
// sucursales): su único consumidor es IIndicadores, que descarta en su Aplicación lo que Pedidos no le reconozca. Nada de esto llega a la presentación sin ese filtro, y nunca viajan datos de pago ni de la persona.

/// <summary>Un cobro aprobado: el pedido y cuándo se aprobó; sin importes ni datos de pago.</summary>
public sealed record CobroAprobado(Guid PedidoId, DateTimeOffset AprobadoEn);

public interface ICifrasDeCobros
{
    /// <summary>Los cobros aprobados desde <paramref name="desde"/> (incluido) hasta <paramref name="hasta"/> (excluido).</summary>
    Task<Resultado<IReadOnlyList<CobroAprobado>>> Aprobados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default);
}

/// <summary>
/// Un reembolso completado: su importe, la parte de envío y el importe por línea. Una <b>compensación</b> devuelve un pago que no originó un pedido (también un cobro sobrante de una compra que sí lo tiene) y no lleva líneas.
/// </summary>
public sealed record ReembolsoCompletado(Guid PedidoId, bool EsCompensacion, decimal Importe, decimal Envio, IReadOnlyList<LineaAReembolsar> Lineas);

public interface ICifrasDeReembolsos
{
    /// <summary>Los reembolsos completados desde <paramref name="desde"/> (incluido) hasta <paramref name="hasta"/> (excluido), por el instante en que se completaron.</summary>
    Task<Resultado<IReadOnlyList<ReembolsoCompletado>>> Completados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default);
}
