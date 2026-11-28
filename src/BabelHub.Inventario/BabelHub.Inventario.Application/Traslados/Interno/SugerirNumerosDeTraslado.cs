using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Domain.Traslados;

namespace BabelHub.Inventario.Application.Traslados.Interno;

/// <summary>
/// <c>inventario.traslados.sugerir-numeros</c> (<c>web-busqueda-en-listas</c> BUS-21, BUS-22). Orden fijo: el cupo propio de las sugerencias (20 por minuto y usuario), el acceso a la lista de traslados (un único acceso denegado), la forma de lo
/// escrito (de 3 a 100 caracteres) y los números: el encargado, solo los de su sucursal como origen o destino; administración y logística, los de la red. Nunca más de 8, los más nuevos primero.
/// </summary>
internal sealed class SugerirNumerosDeTraslado(
    AutorizadorDeTraslados autorizador,
    LimiteDeSugerencias limite,
    IValidador<SugerirNumerosDeTrasladoEntrada> validador,
    IRepositorioDeTraslados traslados) : ICasoDeUso<SugerirNumerosDeTrasladoEntrada, NumerosDeTrasladoSugeridos>
{
    public async Task<Resultado<NumerosDeTrasladoSugeridos>> Ejecutar(SugerirNumerosDeTrasladoEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);

        if (autorizador.UsuarioId is { } usuario && await limite.Consumir(usuario, cancelacion).ConfigureAwait(false) is { } excedido)
        {
            return FallosDeTraslados.Fallo<NumerosDeTrasladoSugeridos>(excedido);
        }

        if (await autorizador.ExigirRol(OperacionDeTraslado.Consultar, cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return FallosDeTraslados.Fallo<NumerosDeTrasladoSugeridos>(rechazo);
        }

        Guid? fuente = null;
        if (autorizador.Rol == RolDeTraslado.EncargadoDeSucursal)
        {
            if (autorizador.Sucursal is not { } propia)
            {
                return FallosDeTraslados.Fallo<NumerosDeTrasladoSugeridos>(await autorizador.DenegadoPorAlcance(cancelacion).ConfigureAwait(false));
            }

            fuente = propia;
        }

        var validacion = validador.Validar(entrada);
        if (!validacion.EsValido)
        {
            return FallosDeTraslados.Validacion<NumerosDeTrasladoSugeridos>(validacion);
        }

        var numeros = await traslados.NumerosQueEmpiezan(entrada.Numero!.Trim(), fuente, NumeroVisibleDeTraslado.MaximoDeSugerencias, cancelacion).ConfigureAwait(false);
        return Resultado<NumerosDeTrasladoSugeridos>.Exito(new NumerosDeTrasladoSugeridos([.. numeros.Select(NumeroVisibleDeTraslado.De)]));
    }
}
