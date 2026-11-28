using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web;

/// <summary>La búsqueda en la lista de reembolsos pendientes (<c>web-busqueda-en-listas</c> spec §5): el comienzo del número del pedido y el estado.</summary>
public sealed record ConsultaDeReembolsos(string? Texto = null, EstadoDelReembolso? Estado = null, int Pagina = 1, int Tamano = 20)
{
    public override string ToString() => $"{nameof(ConsultaDeReembolsos)} {{ Estado = {Estado}, Pagina = {Pagina} }}";
}

/// <summary>Un reembolso con el número de su pedido; nulo si el reembolso no tiene pedido.</summary>
public sealed record FilaDeReembolso(ReembolsoPendienteVista Reembolso, string? NumeroDePedido);

public sealed record PaginaDeReembolsosEnPantalla(IReadOnlyList<FilaDeReembolso> Reembolsos, int Pagina, int Tamano, int Total);

/// <summary>
/// Los reembolsos pendientes de la administración central con el número de su pedido: <c>Web</c> resuelve el número buscado por Pedidos, pide a Pagos la página filtrada y le pone los números; antes de paginar y solo con el permiso de la
/// administración. Si un servicio necesario no responde, no hay resultado parcial (BUS-17).
/// </summary>
public interface IReembolsosEnPantalla
{
    Task<Resultado<PaginaDeReembolsosEnPantalla>> Consultar(ConsultaDeReembolsos consulta, CancellationToken cancelacion = default);
}
