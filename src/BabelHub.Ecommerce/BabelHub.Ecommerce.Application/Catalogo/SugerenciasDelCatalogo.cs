using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Catalogo;

/// <summary>Qué sugerir del catálogo: lo escrito, los tipos que busca la lista (<see cref="TipoDeSugerencia.Titulo"/>, <see cref="TipoDeSugerencia.Autor"/> o <see cref="TipoDeSugerencia.Isbn"/>) y si solo valen las obras publicadas (la tienda).</summary>
public sealed record PeticionDeSugerenciasDelCatalogo(string Texto, IReadOnlyCollection<TipoDeSugerencia> Tipos, bool SoloPublicadas)
{
    public override string ToString() => nameof(PeticionDeSugerenciasDelCatalogo);
}

/// <summary>
/// Los títulos, autores e ISBN del catálogo que coinciden con lo escrito (<c>web-busqueda-en-listas</c> BUS-08), primero los que empiezan así y a lo sumo 8 de cada tipo. Son datos del catálogo: el acceso a la lista que los muestra lo
/// comprueba antes su dueño.
/// </summary>
public interface ISugerenciasDelCatalogo
{
    Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(PeticionDeSugerenciasDelCatalogo peticion, CancellationToken cancelacion = default);
}
