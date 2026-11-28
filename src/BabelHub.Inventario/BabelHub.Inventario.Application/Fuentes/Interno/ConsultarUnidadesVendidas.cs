using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Domain.Fuentes;

namespace BabelHub.Inventario.Application.Fuentes.Interno;

/// <summary>
/// Las unidades vendidas de los últimos 30 días (FUE-21, FUE-22): de una fuente (el encargado, la suya) o de toda la red (solo la administración central). No se guardan
/// como un contador: salen de las ventas que entrega <see cref="IOrigenDeUnidadesVendidas"/> (las de pedidos pagados, sin anulados, atribuidas a una sola fuente: la que
/// despacha el pedido a domicilio o la sucursal que lo entrega en recojo, aunque el libro llegue por traslado) menos lo que volvió por devolución
/// (<see cref="IReingresosPorDevolucion"/>). Cada pedido, edición y fuente cuenta <b>una sola vez</b> (en la venta por sucursal un pedido lleva la misma edición en varias, SEL-46); lo devuelto de un pedido y
/// edición se resta una sola vez, repartido entre sus fuentes por identificador ascendente sin pasar de lo vendido en cada una, de modo que nunca queda un valor negativo. Las ventas se piden siempre de toda la red
/// y se filtra después: así la cifra de una sucursal es la misma que la de la red.
/// </summary>
internal sealed class ConsultarUnidadesVendidas(
    AutorizadorDeFuentes autorizador,
    IValidador<ConsultarUnidadesVendidasEntrada> validador,
    IRepositorioDeFuentes fuentes,
    IOrigenDeUnidadesVendidas origen,
    IReingresosPorDevolucion reingresos,
    IReloj reloj) : ICasoDeUso<ConsultarUnidadesVendidasEntrada, UnidadesVendidasConsultadas>
{
    public async Task<Resultado<UnidadesVendidasConsultadas>> Ejecutar(ConsultarUnidadesVendidasEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);

        Fuente? pedida = null;
        ErrorDeAplicacion? rechazo;
        if (entrada.CodigoDeFuente is null)
        {
            rechazo = await autorizador.ExigirRedCompleta(cancelacion).ConfigureAwait(false);
        }
        else
        {
            // Primero el rol, sin leer nada; la fuente se resuelve solo para comparar el alcance fino.
            rechazo = await autorizador.ExigirAdministracionOEncargado(cancelacion).ConfigureAwait(false);
            if (rechazo is null)
            {
                pedida = Fuente.EsCodigoValido(entrada.CodigoDeFuente)
                    ? await fuentes.PorCodigo(entrada.CodigoDeFuente, cancelacion).ConfigureAwait(false)
                    : null;
                rechazo = await autorizador.ExigirFuente(pedida?.Id, cancelacion).ConfigureAwait(false);
            }
        }

        if (rechazo is not null)
        {
            return FallosDeFuentes.Fallo<UnidadesVendidasConsultadas>(rechazo);
        }

        var validacion = validador.Validar(entrada);
        if (!validacion.EsValido)
        {
            return FallosDeFuentes.Validacion<UnidadesVendidasConsultadas>(validacion);
        }

        if (entrada.CodigoDeFuente is not null && pedida is null)
        {
            return FallosDeFuentes.NoEncontrada<UnidadesVendidasConsultadas>();
        }

        var vendidas = await VentasDeLaVentana.Calcular(origen, reingresos, reloj, cancelacion).ConfigureAwait(false);

        var fuentesDeLaConsulta = pedida is not null
            ? [pedida]
            : (await fuentes.Listar(cancelacion).ConfigureAwait(false)).OrderBy(f => f.Codigo, StringComparer.Ordinal).ToList();

        var detalle = fuentesDeLaConsulta
            .Select(f => new UnidadesVendidasDeFuente(f.Codigo, vendidas.DeLaSucursal(f.Id)))
            .ToList();

        return Resultado<UnidadesVendidasConsultadas>.Exito(new UnidadesVendidasConsultadas(VentasDeLaVentana.Dias, Tope(detalle.Sum(d => (long)d.Unidades)), detalle));
    }

    private static int Tope(long valor) => (int)Math.Min(int.MaxValue, valor);
}
