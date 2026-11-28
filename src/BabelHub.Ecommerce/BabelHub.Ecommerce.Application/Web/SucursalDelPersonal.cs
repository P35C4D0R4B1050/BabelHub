namespace BabelHub.Ecommerce.Application.Web;

/// <summary>
/// Contrato público: el código de la sucursal de un encargado a partir del identificador que trae su credencial (D20, DD-143). La gestión lo usa para llevarlo a sus pedidos de recojo y armar su menú. Falla cerrado: sin lista de
/// sucursales o con un identificador que no está en ella devuelve <see langword="null"/>, y nunca se arma una ruta con un código supuesto. No da acceso: cada pantalla de la sucursal compara la sucursal del actor en la Aplicación.
/// </summary>
public interface ISucursalDelPersonal
{
    Task<string?> CodigoDe(Guid? sucursalId, CancellationToken cancelacion = default);
}
