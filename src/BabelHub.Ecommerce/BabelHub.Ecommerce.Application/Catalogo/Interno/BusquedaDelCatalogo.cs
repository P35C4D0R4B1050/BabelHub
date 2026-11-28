using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Catalogo;

namespace BabelHub.Ecommerce.Application.Catalogo.Interno;

/// <summary>Los comienzos de ISBN con los que se busca (<c>web-busqueda-en-listas</c> BUS-03): lo escrito sin guiones ni espacios y, si además es un ISBN completo (también de 10), su ISBN-13.</summary>
public sealed record ComienzoDeIsbn(string? Escrito, string? Completo)
{
    public bool Vale => Escrito is not null || Completo is not null;

    public static ComienzoDeIsbn De(TextoBuscado texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        return new ComienzoDeIsbn(texto.Isbn.Length > 0 ? texto.Isbn : null, Isbn.TryCrear(texto.Valor, out var isbn) ? isbn.Isbn13 : null);
    }

    public override string ToString() => nameof(ComienzoDeIsbn);
}

/// <summary>Los filtros del catálogo nacional (spec §5): texto sobre título, autor e ISBN, categoría, formato y si entran las dadas de baja.</summary>
public sealed record FiltrosDeAdministracionDeObras(string? Texto, bool IncluirDadasDeBaja, string? Categoria = null, FormatoDeEdicion? Formato = null)
{
    /// <summary>Nunca imprime lo buscado (BUS-23).</summary>
    public override string ToString() => nameof(FiltrosDeAdministracionDeObras);
}

/// <summary>Las lecturas de sugerencias del catálogo: valores distintos de un tipo (título, autor o ISBN), primero los que empiezan por lo escrito.</summary>
public interface ILecturasDeSugerenciasDelCatalogo
{
    Task<IReadOnlyList<string>> Sugerir(TipoDeSugerencia tipo, TextoBuscado texto, bool soloPublicadas, int maximo, CancellationToken cancelacion = default);
}

/// <summary><see cref="ISugerenciasDelCatalogo"/> (BUS-08): solo títulos, autores e ISBN, con el mínimo y el máximo de texto comprobados aquí y a lo sumo 8 de cada tipo. El acceso lo comprueba antes el dueño de la lista.</summary>
internal sealed class SugerenciasDelCatalogoDeLaAplicacion(ILecturasDeSugerenciasDelCatalogo lecturas) : ISugerenciasDelCatalogo
{
    public async Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(PeticionDeSugerenciasDelCatalogo peticion, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(peticion);
        var sugeridas = new List<Sugerencia>();
        if (TextoBuscado.Leer(peticion.Texto).Texto is { AdmiteSugerencias: true } texto)
        {
            foreach (var tipo in peticion.Tipos.Distinct().Where(t => t is TipoDeSugerencia.Titulo or TipoDeSugerencia.Autor or TipoDeSugerencia.Isbn))
            {
                var valores = await lecturas.Sugerir(tipo, texto, peticion.SoloPublicadas, ReglasDeBusqueda.MaximoDeSugerencias, cancelacion).ConfigureAwait(false);
                sugeridas.AddRange(valores.Select(v => new Sugerencia(tipo, v)));
            }
        }

        return Resultado<IReadOnlyList<Sugerencia>>.Exito(sugeridas);
    }
}

/// <summary>
/// El Catálogo como dueño de listas con sugerencias (BUS-19, BUS-21): la de la tienda es pública y la nacional es de la administración central. No aporta datos propios (los títulos, autores e ISBN los agrega la composición): solo comprueba
/// el acceso. Las claves son las de las listas buscables.
/// </summary>
internal sealed class ProveedorDeSugerenciasDelCatalogo(AutorizadorDelCatalogo autorizador) : IProveedorDeSugerencias
{
    private const string CatalogoDeLaTienda = "catalogo-de-la-tienda";

    private const string CatalogoNacional = "catalogo-nacional";

    public IReadOnlyCollection<string> Listas { get; } = [CatalogoDeLaTienda, CatalogoNacional];

    public async Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(PeticionDeSugerencias peticion, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(peticion);
        if (peticion.Lista == CatalogoNacional)
        {
            if (await autorizador.ExigirAdministracionCentral(cancelacion).ConfigureAwait(false) is { } rechazo)
            {
                return FallosDelCatalogo.Fallo<IReadOnlyList<Sugerencia>>(rechazo);
            }
        }
        else if (peticion.Lista != CatalogoDeLaTienda)
        {
            return FallosDelCatalogo.Validacion<IReadOnlyList<Sugerencia>>(ResultadoDeValidacion.Invalido([new ErrorDeCampo("lista", ConstructorDeValidacion.FormatoInvalido)]));
        }

        return Resultado<IReadOnlyList<Sugerencia>>.Exito([]);
    }
}
