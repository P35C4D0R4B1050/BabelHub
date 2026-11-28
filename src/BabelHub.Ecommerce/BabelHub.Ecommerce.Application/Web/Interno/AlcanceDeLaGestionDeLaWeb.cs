using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>La tabla de permisos de la spec (§5) para las pantallas de sucursal y de logística, con la misma autorización que usan sus casos de uso.</summary>
internal sealed class AlcanceDeLaGestionDeLaWeb(AutorizadorDeLaGestion autorizador) : IAlcanceDeGestion
{
    public async Task<ErrorDeAplicacion?> Comprobar(PantallaDeGestion pantalla, string? codigoDeSucursal = null, string? destino = null, CancellationToken cancelacion = default)
    {
        var acceso = pantalla switch
        {
            PantallaDeGestion.TrasladosDeLaRed => await autorizador.Exigir(cancelacion, RolesDeLaGestion.PersonalDeLogistica, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false),
            PantallaDeGestion.InventarioYAjustes => await autorizador
                .ExigirSobreLaSucursal(codigoDeSucursal, cancelacion, RolesDeLaGestion.EncargadoDeSucursal, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false),
            _ => await autorizador.ExigirSobreLaSucursal(codigoDeSucursal, cancelacion, RolesDeLaGestion.EncargadoDeSucursal).ConfigureAwait(false),
        };
        if (!acceso.EsExito)
        {
            return acceso.Error;
        }

        // Un destino que no es la sucursal del encargado es un envío forjado (plan §6), aunque además venga mal escrito.
        return pantalla == PantallaDeGestion.TrasladosDeSucursal && acceso.Valor.EsEncargado && !string.IsNullOrWhiteSpace(destino) && !acceso.Valor.EsSuSucursal(destino)
            ? await autorizador.ProhibirLaSucursal(cancelacion).ConfigureAwait(false)
            : null;
    }
}
