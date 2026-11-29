using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Pagos;

/// <summary>Una línea del pedido con lo que se reembolsó de ella.</summary>
public sealed record LineaReembolsada(Guid LineaId, decimal Importe);

/// <summary>
/// Un reembolso completado de lo comprado: el pedido, sus líneas con importe, el envío (0 si no se reembolsó), el importe total y cuándo terminó. <b>Sin datos de pago</b>. No son reembolsos de lo comprado las compensaciones ni los cobros
/// sobrantes (<c>ecommerce-comprobantes</c> §6).
/// </summary>
public sealed record ReembolsoDeLoComprado(Guid ReembolsoId, Guid PedidoId, IReadOnlyList<LineaReembolsada> Lineas, decimal Envio, decimal Importe, DateTimeOffset CompletadoEn);

/// <summary>Una página ordenada por identificador; <see cref="Siguiente"/> es el identificador desde el que pedir la que sigue, o nulo si no hay más.</summary>
public sealed record PaginaDeReembolsosCompletados(IReadOnlyList<ReembolsoDeLoComprado> Reembolsos, Guid? Siguiente);

/// <summary>
/// Lo que <c>Pagos</c> declara e implementa para que <c>Pedidos</c> emita las notas de anulación (<c>ecommerce-comprobantes</c> D03): <b>todos</b> los reembolsos completados de lo comprado, por páginas de identificador y sin filtro por
/// fecha, de modo que uno confirmado tarde aparece en la pasada siguiente. Lo usa un trabajo del sistema.
/// </summary>
public interface IReembolsosCompletados
{
    public const int TamanoMaximoDePagina = 100;

    Task<Resultado<PaginaDeReembolsosCompletados>> Listar(Guid? despuesDe, int tamano = TamanoMaximoDePagina, CancellationToken cancelacion = default);
}
