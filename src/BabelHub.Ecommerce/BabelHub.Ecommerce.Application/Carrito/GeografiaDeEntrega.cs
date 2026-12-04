namespace BabelHub.Ecommerce.Application.Carrito;

/// <summary>Una región de entrega para la lista del checkout.</summary>
public sealed record RegionDeEntregaDeLaLista(string Codigo, string Nombre);

/// <summary>
/// El contrato público de solo lectura con el que la presentación arma la cascada de la dirección de entrega (CAR-51, CAR-53, CAR-57): regiones, provincias, distritos y códigos postales del catálogo. No devuelve datos de
/// sucursal, stock ni cuenta, y un valor inexistente da una lista vacía sin repetirlo.
/// </summary>
public interface IGeografiaDeEntrega
{
    IReadOnlyList<RegionDeEntregaDeLaLista> Regiones();

    IReadOnlyList<string> Provincias(string? region);

    IReadOnlyList<string> Distritos(string? region, string? provincia);

    IReadOnlyList<string> CodigosPostales(string? region, string? provincia, string? distrito);
}
