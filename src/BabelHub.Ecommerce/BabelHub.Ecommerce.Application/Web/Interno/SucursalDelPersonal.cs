using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>Implementa <see cref="ISucursalDelPersonal"/> comparando el identificador con el que <see cref="IdentificadorDeSucursal"/> deriva de cada código de la lista conocida (la equivalencia canónica D20).</summary>
public sealed class SucursalDelPersonal(IListaDeSucursales lista) : ISucursalDelPersonal
{
    public async Task<string?> CodigoDe(Guid? sucursalId, CancellationToken cancelacion = default)
    {
        if (sucursalId is not { } id || id == Guid.Empty || await lista.ObtenerParaAutorizar(cancelacion).ConfigureAwait(false) is not { } conocidas)
        {
            return null;
        }

        return conocidas.Sucursales.FirstOrDefault(s => IdentificadorDeSucursal.DesdeCodigo(s.Codigo) == id)?.Codigo;
    }
}
