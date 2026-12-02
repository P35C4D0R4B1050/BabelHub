namespace BabelHub.Ecommerce.Application.Carrito.Interno;

/// <summary>Una región de entrega: su código (el mismo que usa el Inventario: minúsculas, sin tildes y con guiones) y su nombre para mostrar.</summary>
public sealed record RegionDelCatalogo(string Codigo, string Nombre);

/// <summary>
/// Lo que el catálogo reconoce de una ubicación enviada: cada nivel trae su valor <b>canónico</b> del catálogo o <see langword="null"/> si ese nivel, o uno de sus ancestros, no existe (CAR-52, CAR-60). Nunca se
/// guarda el texto enviado.
/// </summary>
public sealed record UbicacionResuelta(string? Region, string? Provincia, string? Distrito)
{
    public bool EsCompleta => Region is not null && Provincia is not null && Distrito is not null;
}

/// <summary>
/// El catálogo geográfico del Perú (departamentos, provincias y distritos con los códigos postales de cada distrito) que valida la cascada de la dirección de entrega (CAR-51 a CAR-53). Es un conjunto estático, en memoria
/// e inmutable, sin base de datos; el ubigeo es solo la llave con que se construye y nunca sale de él.
/// </summary>
public interface ICatalogoGeografico
{
    /// <summary>Las 25 regiones (24 departamentos y el Callao) ordenadas por nombre.</summary>
    IReadOnlyList<RegionDelCatalogo> Regiones();

    /// <summary>Las provincias de la región (vacío si la región no existe), por nombre canónico y ordenadas.</summary>
    IReadOnlyList<string> Provincias(string? region);

    /// <summary>Los distritos de la provincia de la región (vacío si no existen), por nombre canónico y ordenados.</summary>
    IReadOnlyList<string> Distritos(string? region, string? provincia);

    /// <summary>Los códigos postales del distrito (vacío si no tiene ninguno o no existe), ordenados.</summary>
    IReadOnlyList<string> CodigosPostales(string? region, string? provincia, string? distrito);

    /// <summary>Resuelve una ubicación enviada a sus valores canónicos (región por código exacto; provincia y distrito sin distinguir mayúsculas ni tildes de composición).</summary>
    UbicacionResuelta Resolver(string? region, string? provincia, string? distrito);
}
