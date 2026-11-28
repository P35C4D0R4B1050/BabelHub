using BabelHub.Inventario.Application.Fuentes;
using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Domain.Traslados;

namespace BabelHub.Inventario.Application.Traslados.Interno;

/// <summary>
/// El resumen de traslados de un periodo (<c>ecommerce-indicadores</c> KPI-02, KPI-10). Orden fijo: el rol (la administración central o un encargado; logística no), la sucursal del encargado —que tiene que nombrar la suya: otra, ninguna o no
/// tener sucursal es un único acceso denegado— y solo entonces la forma de la entrada. La agrupación es del Dominio.
/// </summary>
internal sealed class ConsultarResumenDeTraslados(
    AutorizadorDeTraslados autorizador,
    IValidador<ConsultarResumenDeTrasladosEntrada> validador,
    IDirectorioDeFuentes fuentes,
    IRepositorioDeTraslados traslados) : ICasoDeUso<ConsultarResumenDeTrasladosEntrada, ResumenDeTrasladosConsultado>
{
    public async Task<Resultado<ResumenDeTrasladosConsultado>> Ejecutar(ConsultarResumenDeTrasladosEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);

        if (await autorizador.ExigirRol(OperacionDeTraslado.Resumir, cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return FallosDeTraslados.Fallo<ResumenDeTrasladosConsultado>(rechazo);
        }

        IReadOnlyDictionary<Guid, FuenteDeStock>? todas = null;
        if (autorizador.Rol == RolDeTraslado.EncargadoDeSucursal)
        {
            todas = await CodigosDeFuentes.Cargar(fuentes, cancelacion).ConfigureAwait(false);
            // Un código ausente o que no existe no es la sucursal de nadie.
            var pedida = todas.Values.FirstOrDefault(f => f.Codigo == entrada.CodigoDeFuente)?.Id ?? Guid.Empty;
            if (await autorizador.Exigir(OperacionDeTraslado.Resumir, pedida, pedida, cancelacion).ConfigureAwait(false) is { } fueraDeAlcance)
            {
                return FallosDeTraslados.Fallo<ResumenDeTrasladosConsultado>(fueraDeAlcance);
            }
        }

        var validacion = validador.Validar(entrada);
        if (!validacion.EsValido)
        {
            return FallosDeTraslados.Validacion<ResumenDeTrasladosConsultado>(validacion);
        }

        todas ??= await CodigosDeFuentes.Cargar(fuentes, cancelacion).ConfigureAwait(false);
        Guid? fuenteId = null;
        if (entrada.CodigoDeFuente is not null)
        {
            fuenteId = todas.Values.FirstOrDefault(f => f.Codigo == entrada.CodigoDeFuente)?.Id;
            if (fuenteId is null)
            {
                // Un código que no existe no tiene traslados.
                return Resultado<ResumenDeTrasladosConsultado>.Exito(new ResumenDeTrasladosConsultado([]));
            }
        }

        var conteos = await traslados.ContarSolicitados(entrada.Desde!.Value, entrada.Hasta!.Value, fuenteId, cancelacion).ConfigureAwait(false);
        var filas = ResumenDeTraslados.Agrupar(conteos, fuenteId)
            .Select(f => new FilaDelResumenPorSucursal(
                todas.TryGetValue(f.FuenteId, out var fuente) ? fuente.Codigo : throw new InvalidOperationException("Un traslado apunta a una fuente que no existe."),
                f.Estado.Identificador(),
                f.ComoOrigen,
                f.ComoDestino))
            // La ordenación es estable: dentro de cada sucursal los estados siguen en el orden del ciclo de vida.
            .OrderBy(f => f.CodigoDeFuente, StringComparer.Ordinal)
            .ToList();
        return Resultado<ResumenDeTrasladosConsultado>.Exito(new ResumenDeTrasladosConsultado(filas));
    }
}
