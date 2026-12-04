using System.Text;
using System.Text.Json;
using BabelHub.Ecommerce.Application.Carrito.Interno;

namespace BabelHub.Ecommerce.Infrastructure.Carrito;

/// <summary>
/// <see cref="ICatalogoGeografico"/> sobre el catálogo estático incrustado (<c>geografia-peru.json</c>, generado por <c>tools/GeografiaPeru</c> a partir de los ubigeos CC0 y de los códigos postales de codigopostal.pe, el MTC y GeoNames,
/// CC BY 4.0): 25 regiones, 196 provincias y 1 892 distritos, cargados una vez en memoria e inmutables, sin base de datos ni descargas. El JSON no contiene ubigeos (CAR-52, CAR-60).
/// </summary>
internal sealed class CatalogoGeograficoEmbebido : ICatalogoGeografico
{
    public const string NombreDelRecurso = "BabelHub.Ecommerce.Carrito.geografia-peru.json";

    private sealed record Distrito(string Nombre, string[] Codigos);

    private sealed record Provincia(string Nombre, Distrito[] Distritos);

    private sealed record Region(string Codigo, string Nombre, Provincia[] Provincias);

    private readonly Region[] _regiones;
    private readonly Dictionary<string, Region> _porCodigo;

    public CatalogoGeograficoEmbebido()
    {
        using var flujo = typeof(CatalogoGeograficoEmbebido).Assembly.GetManifestResourceStream(NombreDelRecurso)
            ?? throw new InvalidOperationException("Falta el recurso incrustado del catálogo geográfico.");
        using var documento = JsonDocument.Parse(flujo);
        _regiones = [.. documento.RootElement.GetProperty("regiones").EnumerateArray().Select(LeerRegion).OrderBy(r => r.Nombre, StringComparer.Ordinal)];
        _porCodigo = _regiones.ToDictionary(r => r.Codigo, StringComparer.Ordinal);
    }

    public IReadOnlyList<RegionDelCatalogo> Regiones() => [.. _regiones.Select(r => new RegionDelCatalogo(r.Codigo, r.Nombre))];

    public IReadOnlyList<string> Provincias(string? region) => Buscar(region) is { } r ? [.. r.Provincias.Select(p => p.Nombre)] : [];

    public IReadOnlyList<string> Distritos(string? region, string? provincia) => Buscar(region, provincia)?.Distritos.Select(d => d.Nombre).ToArray() ?? [];

    public IReadOnlyList<string> CodigosPostales(string? region, string? provincia, string? distrito) =>
        Buscar(region, provincia)?.Distritos.FirstOrDefault(d => Iguales(d.Nombre, distrito))?.Codigos ?? [];

    public UbicacionResuelta Resolver(string? region, string? provincia, string? distrito)
    {
        var r = Buscar(region);
        if (r is null)
        {
            return new UbicacionResuelta(null, null, null);
        }

        var p = r.Provincias.FirstOrDefault(x => Iguales(x.Nombre, provincia));
        var d = p?.Distritos.FirstOrDefault(x => Iguales(x.Nombre, distrito));
        return new UbicacionResuelta(r.Codigo, p?.Nombre, d?.Nombre);
    }

    private Region? Buscar(string? region) => region is not null && _porCodigo.TryGetValue(region, out var r) ? r : null;

    private Provincia? Buscar(string? region, string? provincia) => Buscar(region)?.Provincias.FirstOrDefault(p => Iguales(p.Nombre, provincia));

    /// <summary>Compara tras componer (NFC) y recortar, sin distinguir mayúsculas: el catálogo manda el nombre canónico.</summary>
    private static bool Iguales(string canonico, string? enviado)
    {
        if (enviado is null)
        {
            return false;
        }

        try
        {
            return string.Equals(canonico, enviado.Trim(' ').Normalize(NormalizationForm.FormC), StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static Region LeerRegion(JsonElement e) => new(
        e.GetProperty("codigo").GetString()!,
        e.GetProperty("nombre").GetString()!,
        [.. e.GetProperty("provincias").EnumerateArray().Select(LeerProvincia)]);

    private static Provincia LeerProvincia(JsonElement e) => new(
        e.GetProperty("nombre").GetString()!,
        [.. e.GetProperty("distritos").EnumerateArray().Select(d => new Distrito(d.GetProperty("nombre").GetString()!, [.. d.GetProperty("codigos").EnumerateArray().Select(c => c.GetString()!)]))]);
}
