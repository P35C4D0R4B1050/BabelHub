using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Catalogo;

/// <summary>
/// Una obra del catálogo compacto del asistente de compra (<c>asistente-compra-ia</c> D03): su identificador, título, autor, categoría y descripción. <b>Sin precio ni disponibilidad</b>: esos datos nunca van al proveedor del
/// modelo y el asistente los lee al responder con <see cref="IConsultaDeCatalogo.ObtenerObra"/> (ASI-02, ASI-10).
/// </summary>
public sealed record ObraParaElAsistente(Guid ObraId, string Titulo, string Autor, string Categoria, string? Descripcion);

/// <summary>
/// Contrato público aditivo de solo lectura del Catálogo para el asistente de compra (<c>asistente-compra-ia</c> D03, regla 13). Es una lectura como <see cref="IConsultaDeCatalogo"/>, no un caso de uso: no exige sesión y nunca
/// consulta al Inventario.
/// </summary>
public interface IObrasParaElAsistente
{
    /// <summary>Cuántas obras devuelve a lo más.</summary>
    public const int TopeDeObras = 2000;

    /// <summary>
    /// Las obras activas con al menos una edición que el catálogo ofrece hoy en Lima (no dada de baja ni retirada de la venta, y si es digital, con una licencia vigente que incluye Perú), ordenadas por título y con el tope de
    /// <see cref="TopeDeObras"/>.
    /// </summary>
    Task<Resultado<IReadOnlyList<ObraParaElAsistente>>> ListarOfrecidas(CancellationToken cancelacion = default);
}
