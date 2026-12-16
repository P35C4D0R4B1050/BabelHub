using System.Globalization;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Asistente.Interno;

/// <summary>Una ficha y los campos que valen como fuente para el verificador (D06): el precio y las unidades, como texto.</summary>
internal sealed record FichaArmada(FichaDelAsistente Ficha, IReadOnlyList<string> DatosVerificables);

/// <summary>
/// Arma las fichas de las obras elegidas por el modelo leyendo el catálogo <b>en ese momento</b> (ASI-01, ASI-02, ASI-10, regla 12): una obra dada de baja o que ya no
/// existe se excluye; una edición que el catálogo no ofrece (licencia vencida, retirada) se excluye y una obra sin ediciones ofrecidas también; un impreso agotado
/// se señala como tal; la disponibilidad por sucursal y el aviso de frescura son los del catálogo (que no consulta al Inventario por una digital). Si el catálogo no
/// responde por una obra, esa obra no se muestra (nunca se inventa su disponibilidad).
/// </summary>
internal sealed class ArmarLasFichas(IConsultaDeCatalogo catalogo)
{
    public async Task<IReadOnlyList<FichaArmada>> Armar(IReadOnlyList<Guid> obras, CancellationToken cancelacion)
    {
        var fichas = new List<FichaArmada>(obras.Count);

        // Una a la vez: el catálogo usa la conexión de la solicitud.
        foreach (var obraId in obras.Distinct())
        {
            Resultado<ResumenDeObra> leida;
            try
            {
                leida = await catalogo.ObtenerObra(obraId, cancelacion).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                continue;
            }

            if (leida.EsExito && Armar(leida.Valor) is { } ficha)
            {
                fichas.Add(ficha);
            }
        }

        return fichas;
    }

    private static FichaArmada? Armar(ResumenDeObra obra)
    {
        var ediciones = new List<EdicionEnLaFicha>();
        var datos = new List<string>();
        foreach (var edicion in obra.Ediciones)
        {
            if (Disponibilidad(edicion.Disponibilidad.Estado) is not { } disponibilidad)
            {
                continue;
            }

            var porSucursal = edicion.Disponibilidad.PorFuente
                .Where(f => f.Vendible > 0)
                .Select(f => new UnidadesEnSucursal(f.NombreDeFuente, f.Vendible))
                .ToList();
            ediciones.Add(new EdicionEnLaFicha(
                edicion.Formato == FormatoDeEdicion.Impresa ? FormatoEnLaFicha.Impreso : FormatoEnLaFicha.Digital,
                edicion.Precio,
                disponibilidad,
                Frescura(edicion.Disponibilidad.Frescura),
                porSucursal));
            datos.Add(edicion.Precio.ToString("0.00", CultureInfo.InvariantCulture));
            datos.AddRange(porSucursal.Select(s => s.Unidades.ToString(CultureInfo.InvariantCulture)));
            if (edicion.Disponibilidad.VendibleEnLaRed is { } total)
            {
                datos.Add(total.ToString(CultureInfo.InvariantCulture));
            }
        }

        return ediciones.Count == 0
            ? null
            : new FichaArmada(new FichaDelAsistente(obra.ObraId, obra.Titulo, obra.Autor, EnlacesDelAsistente.RutaDeLaFicha(obra.ObraId), obra.PortadaHuella, ediciones), datos);
    }

    private static DisponibilidadEnLaFicha? Disponibilidad(EstadoDeDisponibilidad estado) => estado switch
    {
        EstadoDeDisponibilidad.Disponible => DisponibilidadEnLaFicha.Disponible,
        EstadoDeDisponibilidad.Agotada => DisponibilidadEnLaFicha.Agotado,
        EstadoDeDisponibilidad.NoSePuedeConfirmar => DisponibilidadEnLaFicha.NoSePuedeConfirmar,
        EstadoDeDisponibilidad.DisponibleAlInstante => DisponibilidadEnLaFicha.DisponibleAlInstante,
        _ => null,
    };

    private static FrescuraEnLaFicha Frescura(FrescuraDeLaDisponibilidad frescura) => frescura switch
    {
        FrescuraDeLaDisponibilidad.Reciente => FrescuraEnLaFicha.Reciente,
        FrescuraDeLaDisponibilidad.PuedeEstarDesactualizada => FrescuraEnLaFicha.PuedeEstarDesactualizada,
        _ => FrescuraEnLaFicha.NoSePuedeConfirmar,
    };
}
