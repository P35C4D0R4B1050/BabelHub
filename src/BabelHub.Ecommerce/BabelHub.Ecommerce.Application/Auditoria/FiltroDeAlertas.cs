using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Auditoria;

/// <summary>Los filtros de la lista de alertas de seguridad (<c>web-busqueda-en-listas</c> spec §5): el estado de revisión y el servicio. Sin búsqueda por texto.</summary>
public sealed record FiltroDeAlertas(EstadoDeAlertaConsultada? Estado = null, ServicioAuditado? Servicio = null);

/// <summary>
/// La lista de alertas de seguridad con sus filtros (BUS-01, BUS-02), solo del E-commerce: es quien tiene la pantalla. Mismo acceso, mismo orden y mismo aviso cuando faltan las del Inventario que <see cref="IConsultaDeAlertas.Listar"/>; el
/// cursor solo vale con los filtros con los que se entregó.
/// </summary>
public interface IListaDeAlertasFiltrada
{
    Task<Resultado<PaginaDeAlertas>> Listar(string? cursor, FiltroDeAlertas filtro, CancellationToken cancelacion = default);
}
