using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Infrastructure.Plataforma;

/// <summary>
/// <see cref="IClienteDeGestionDelInventario"/> mientras no exista su adaptador (<c>web-paneles-de-gestion</c> T13): <b>falla cerrado</b>, toda operación responde «sin respuesta» (nunca una cifra ni un «hecho»). No se compone en producción.
/// </summary>
internal sealed class GestionDelInventarioPendiente : IClienteDeGestionDelInventario
{
    private static Task<ResultadoDelInventario<T>> Sin<T>() => Task.FromResult(ResultadoDelInventario<T>.SinRespuesta);

    public Task<ResultadoDelInventario<IReadOnlyList<FuenteDeGestion>>> ListarFuentes(CancellationToken cancelacion = default) => Sin<IReadOnlyList<FuenteDeGestion>>();

    public Task<ResultadoDelInventario<FuenteConTotales>> ConsultarFuente(string codigoDeFuente, CancellationToken cancelacion = default) => Sin<FuenteConTotales>();

    public Task<ResultadoDelInventario<FuenteConTotales>> RegistrarFuente(FuenteARegistrar fuente, CancellationToken cancelacion = default) => Sin<FuenteConTotales>();

    public Task<ResultadoDelInventario<FuenteConTotales>> EditarFuente(string codigoDeFuente, CambiosDeFuente cambios, CancellationToken cancelacion = default) => Sin<FuenteConTotales>();

    public Task<ResultadoDelInventario> DesignarFuenteDeRecepcion(string codigoDeFuente, CancellationToken cancelacion = default) => Task.FromResult(ResultadoDelInventario.SinRespuesta);

    public Task<ResultadoDelInventario<PaginaDeGestion<ExistenciaDeGestion>>> ListarExistencias(string codigoDeFuente, FiltroDeExistenciasDeGestion filtro, CancellationToken cancelacion = default) => Sin<PaginaDeGestion<ExistenciaDeGestion>>();

    public Task<ResultadoDelInventario<UnidadesVendidasDeGestion>> ConsultarUnidadesVendidas(string? codigoDeFuente, CancellationToken cancelacion = default) => Sin<UnidadesVendidasDeGestion>();

    public Task<ResultadoDelInventario<IReadOnlyList<RutaDeGestion>>> ListarRutas(CancellationToken cancelacion = default) => Sin<IReadOnlyList<RutaDeGestion>>();

    public Task<ResultadoDelInventario<RutaDeGestion>> DefinirRuta(string codigoDeOrigen, string codigoDeDestino, int dias, CancellationToken cancelacion = default) => Sin<RutaDeGestion>();

    public Task<ResultadoDelInventario<AjusteDeGestion>> RegistrarAjuste(AjusteARegistrar ajuste, string claveDeIdempotencia, CancellationToken cancelacion = default) => Sin<AjusteDeGestion>();

    public Task<ResultadoDelInventario<PaginaDeGestion<AjusteDeGestion>>> ListarAjustes(string codigoDeFuente, MotivoDeAjusteDeGestion? motivo, int pagina, int tamano, CancellationToken cancelacion = default) => Sin<PaginaDeGestion<AjusteDeGestion>>();

    public Task<ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>> ListarTraslados(FiltroDeTrasladosDeGestion filtro, CancellationToken cancelacion = default) => Sin<PaginaDeGestion<TrasladoDeGestion>>();

    public Task<ResultadoDelInventario<TrasladoDeGestion>> ConsultarTraslado(Guid trasladoId, CancellationToken cancelacion = default) => Sin<TrasladoDeGestion>();

    public Task<ResultadoDelInventario<IReadOnlyList<OrigenDeTraslado>>> ConsultarOrigenesPosibles(Guid edicionId, string codigoDeDestino, CancellationToken cancelacion = default) => Sin<IReadOnlyList<OrigenDeTraslado>>();

    public Task<ResultadoDelInventario<TrasladoDeGestion>> SolicitarTraslado(SolicitudDeTraslado solicitud, CancellationToken cancelacion = default) => Sin<TrasladoDeGestion>();

    public Task<ResultadoDelInventario<TrasladoDeGestion>> AprobarTraslado(Guid trasladoId, CancellationToken cancelacion = default) => Sin<TrasladoDeGestion>();

    public Task<ResultadoDelInventario<TrasladoDeGestion>> RechazarTraslado(Guid trasladoId, string motivo, CancellationToken cancelacion = default) => Sin<TrasladoDeGestion>();

    public Task<ResultadoDelInventario<TrasladoDeGestion>> CancelarTraslado(Guid trasladoId, string motivo, CancellationToken cancelacion = default) => Sin<TrasladoDeGestion>();

    public Task<ResultadoDelInventario<TrasladoDeGestion>> DespacharTraslado(Guid trasladoId, CancellationToken cancelacion = default) => Sin<TrasladoDeGestion>();

    public Task<ResultadoDelInventario<TrasladoDeGestion>> RecibirTraslado(Guid trasladoId, CancellationToken cancelacion = default) => Sin<TrasladoDeGestion>();

    public Task<ResultadoDelInventario<TrasladoDeGestion>> RegistrarGuiaDeTraslado(Guid trasladoId, string guia, CancellationToken cancelacion = default) => Sin<TrasladoDeGestion>();

    public Task<ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>> ConsultarResumenDeTraslados(DateTimeOffset desde, DateTimeOffset hasta, string? codigoDeFuente, CancellationToken cancelacion = default) =>
        Task.FromResult(ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>.SinRespuesta);
}
