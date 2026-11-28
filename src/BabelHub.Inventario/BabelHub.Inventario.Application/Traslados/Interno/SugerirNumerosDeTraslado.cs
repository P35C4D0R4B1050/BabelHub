using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Domain.Traslados;

namespace BabelHub.Inventario.Application.Traslados.Interno;

/// <summary>
/// <c>inventario.traslados.sugerir-numeros</c> (<c>web-busqueda-en-listas</c> T01): publicada con su contrato y todavía sin cálculo (llega en T02). <b>Falla cerrado</b>: quien no puede ver la lista de traslados recibe su rechazo, y quien
/// puede, «servicio no disponible»; nunca un número.
/// </summary>
internal sealed class SugerirNumerosDeTraslado(AutorizadorDeTraslados autorizador) : ICasoDeUso<SugerirNumerosDeTrasladoEntrada, NumerosDeTrasladoSugeridos>
{
    public async Task<Resultado<NumerosDeTrasladoSugeridos>> Ejecutar(SugerirNumerosDeTrasladoEntrada entrada, CancellationToken cancelacion = default)
    {
        var error = await autorizador.ExigirRol(OperacionDeTraslado.Consultar, cancelacion).ConfigureAwait(false)
            ?? new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "servicio-no-disponible");
        return Resultado<NumerosDeTrasladoSugeridos>.Fallo(error);
    }
}
