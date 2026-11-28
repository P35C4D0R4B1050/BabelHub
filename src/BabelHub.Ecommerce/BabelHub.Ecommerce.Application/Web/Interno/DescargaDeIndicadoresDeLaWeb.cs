using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

internal sealed partial class IndicadoresDeLaWeb
{
    /// <summary>La descarga llega con <c>ecommerce-indicadores</c> T12: hasta entonces no entrega ningún archivo.</summary>
    public Task<Resultado<ArchivoDeIndicadores>> Descargar(DescargaDeIndicadores descarga, CancellationToken cancelacion = default) =>
        Task.FromResult(Resultado<ArchivoDeIndicadores>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, ClavesDeLaGestion.ServicioNoDisponible)));
}
