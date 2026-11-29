using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>Si lo escrito puede ser el comienzo del número visible de un traslado («TR-0042»): «t», «tr», «tr-» o «tr-» y dígitos.</summary>
internal static class NumeroDeTrasladoBuscado
{
    private const string Prefijo = "tr-";

    public static bool PuedeSerlo(TextoBuscado texto)
    {
        var escrito = texto.Valor;
        return escrito.Length <= Prefijo.Length
            ? Prefijo.StartsWith(escrito, StringComparison.OrdinalIgnoreCase)
            : escrito.StartsWith(Prefijo, StringComparison.OrdinalIgnoreCase) && escrito[Prefijo.Length..].All(char.IsAsciiDigit);
    }
}

/// <summary>
/// Una búsqueda de una lista del Inventario ya resuelta: cómo fue (<see cref="EstadoDeLaBusqueda"/>) y, si hay algo que pedir, las ediciones, el número y las sucursales con los que se pide.
/// </summary>
internal sealed record CriteriosDelInventario(
    EstadoDeLaBusqueda Busqueda, IReadOnlyList<EdicionParaLaGestion> Ediciones, string? Numero = null, IReadOnlyList<string>? Sucursales = null)
{
    /// <summary>Con texto y sin nada que lo pueda cumplir no se llama al Inventario: nunca se pide la lista sin criterio (plan §4).</summary>
    public bool NadaQuePedir => Ediciones.Count == 0 && Numero is null && Sucursales is not { Count: > 0 };

    public IReadOnlyList<Guid>? EdicionIds => Ediciones.Count > 0 ? [.. Ediciones.Select(e => e.EdicionId)] : null;

    public override string ToString() => nameof(CriteriosDelInventario);
}

/// <summary>
/// La resolución de lo escrito en las listas del Inventario (<c>web-busqueda-en-listas</c> BUS-16, BUS-17): el Inventario no guarda títulos ni nombres, así que el catálogo da hasta 50 ediciones (con aviso si quedaron fuera) y la lista pública, las
/// sucursales (hasta 20, con el mismo aviso). Si uno de los dos no responde la búsqueda no está disponible: nunca un resultado parcial.
/// </summary>
internal static class BusquedaDeLaGestion
{
    private const int MaximoDeSucursales = 20;

    private static readonly CriteriosDelInventario Imposible = new(EstadoDeLaBusqueda.NoDisponible, []);

    public static async Task<CriteriosDelInventario> Resolver(
        TextoBuscado texto,
        CamposDeEdicion campos,
        IEdicionesParaLaGestion catalogo,
        CancellationToken cancelacion,
        bool porNumero = false,
        ResultadoDelInventario<IReadOnlyList<SucursalPublica>>? red = null)
    {
        if (red is { Exitosa: false })
        {
            return Imposible;
        }

        BusquedaDeEdicionesParaLaGestion ediciones;
        try
        {
            var resultado = await catalogo.BuscarPorCampos(texto.Valor, campos, IEdicionesParaLaGestion.MaximoDeEdiciones, cancelacion).ConfigureAwait(false);
            if (!resultado.EsExito)
            {
                return Imposible;
            }

            ediciones = resultado.Valor;
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            return Imposible;
        }

        var sucursales = red?.Valor.Where(s => texto.SeEncuentraEn(s.Nombre)).Select(s => s.Codigo).ToList();
        var numero = porNumero && NumeroDeTrasladoBuscado.PuedeSerlo(texto) ? texto.Valor : null;
        var recortada = ediciones.HayMas || sucursales is { Count: > MaximoDeSucursales };
        var criterios = new CriteriosDelInventario(
            recortada ? EstadoDeLaBusqueda.Recortada : EstadoDeLaBusqueda.Completa, ediciones.Ediciones, numero, sucursales is null ? null : [.. sucursales.Take(MaximoDeSucursales)]);
        return criterios.NadaQuePedir ? criterios with { Busqueda = EstadoDeLaBusqueda.SinCoincidencias } : criterios;
    }
}
