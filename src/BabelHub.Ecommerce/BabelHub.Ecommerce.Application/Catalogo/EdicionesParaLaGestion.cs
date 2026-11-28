using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Catalogo;

/// <summary>Una edición como la nombran las pantallas de gestión: título, autor, ISBN, formato y si está dada de baja. Sin precio, licencia ni archivo.</summary>
public sealed record EdicionParaLaGestion(Guid EdicionId, string Titulo, string Autor, string Isbn, FormatoDeEdicion Formato, bool DadaDeBaja);

/// <summary>Las coincidencias de una búsqueda del personal, ordenadas por título; <see cref="HayMas"/> es que quedaron fuera y hay que afinarla (PNL-08).</summary>
public sealed record BusquedaDeEdicionesParaLaGestion(IReadOnlyList<EdicionParaLaGestion> Ediciones, bool HayMas);

/// <summary>
/// Las ediciones para las pantallas de gestión (<c>web-paneles-de-gestion</c>): <b>solo para el personal</b>, comprobado en la Aplicación del Catálogo. El Inventario no guarda títulos, autores ni ISBN (D16 de los contratos v1), así que la
/// web busca aquí y luego pide las existencias de esas ediciones.
/// </summary>
public interface IEdicionesParaLaGestion
{
    public const int MaximoDeEdiciones = 50;

    /// <summary>Las ediciones <b>impresas</b> que coinciden por título, autor o ISBN, también las dadas de baja, ordenadas por título: hasta <paramref name="maximo"/> (1 a 50).</summary>
    Task<Resultado<BusquedaDeEdicionesParaLaGestion>> Buscar(string texto, int maximo = MaximoDeEdiciones, CancellationToken cancelacion = default);

    /// <summary>Las ediciones de esos identificadores (hasta 50; quien llama pide por lotes). Las que no existen se omiten: la pantalla dice «título no disponible».</summary>
    Task<Resultado<IReadOnlyList<EdicionParaLaGestion>>> Describir(IReadOnlyCollection<Guid> edicionIds, CancellationToken cancelacion = default);
}
