using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Carrito.Interno;
using BabelHub.Ecommerce.Infrastructure.Carrito;

namespace BabelHub.IntegrationTests.Web;

/// <summary>La geografía de la cascada para los anfitriones de pantallas: el catálogo real incrustado, sin base de datos (CAR-51 a CAR-53).</summary>
internal sealed class GeografiaDePrueba : IGeografiaDeEntrega
{
    private readonly CatalogoGeograficoEmbebido _catalogo = new();

    public IReadOnlyList<RegionDeEntregaDeLaLista> Regiones() => [.. _catalogo.Regiones().Select(r => new RegionDeEntregaDeLaLista(r.Codigo, r.Nombre))];

    public IReadOnlyList<string> Provincias(string? region) => _catalogo.Provincias(region);

    public IReadOnlyList<string> Distritos(string? region, string? provincia) => _catalogo.Distritos(region, provincia);

    public IReadOnlyList<string> CodigosPostales(string? region, string? provincia, string? distrito) => _catalogo.CodigosPostales(region, provincia, distrito);
}
