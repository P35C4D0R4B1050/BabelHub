using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BabelHub.Ecommerce.Infrastructure.Composicion;

/// <summary>
/// El respaldo de los contratos entre módulos de <c>ecommerce-comprobantes</c> (T02) mientras sus implementaciones se construyen: se llama <b>después</b> de las composiciones reales (nunca pisa una implementación ya registrada) y todos
/// fallan cerrado. <b>En producción no se compone ninguno</b>: quien dependiera de uno sin implementación no se podría construir.
/// </summary>
public static class ComposicionDeLosComprobantes
{
    public static IServiceCollection AgregarContratosPendientesDeLosComprobantes(this IServiceCollection servicios, bool esProduccion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        if (esProduccion)
        {
            return servicios;
        }

        servicios.TryAddSingleton<IReglasDelComprobante, ReglasDelComprobantePendientes>();
        servicios.TryAddSingleton<IReembolsosCompletados, ReembolsosCompletadosPendientes>();
        servicios.TryAddSingleton<IComprobantesDelPedido, ComprobantesDelPedidoPendientes>();
        servicios.TryAddSingleton<ILecturaDeSolicitudesDeDatos, LecturaDeSolicitudesPendiente>();
        servicios.TryAddSingleton<IAplicadorDeAnonimizacionDeComprobante, AnonimizacionDeComprobantePendiente>();
        return servicios;
    }

    private static Resultado<T> Pendiente<T>() => Resultado<T>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "contrato-pendiente"));

    private static Task<Resultado<T>> PendienteAsync<T>() => Task.FromResult(Pendiente<T>());

    private sealed class ReglasDelComprobantePendientes : IReglasDelComprobante
    {
        public Resultado<ValidacionDeComprobante> Validar(DatosDeComprobante datos) => Pendiente<ValidacionDeComprobante>();
    }

    private sealed class ReembolsosCompletadosPendientes : IReembolsosCompletados
    {
        public Task<Resultado<PaginaDeReembolsosCompletados>> Listar(Guid? despuesDe, int tamano = IReembolsosCompletados.TamanoMaximoDePagina, CancellationToken cancelacion = default) => PendienteAsync<PaginaDeReembolsosCompletados>();
    }

    private sealed class ComprobantesDelPedidoPendientes : IComprobantesDelPedido
    {
        public Task<Resultado<DocumentosDelPedido>> Listar(Guid pedidoId, CancellationToken cancelacion = default) => PendienteAsync<DocumentosDelPedido>();

        public Task<Resultado<DocumentosDelPedido?>> ListarParaElDetalle(Guid pedidoId, CancellationToken cancelacion = default) => PendienteAsync<DocumentosDelPedido?>();

        public Task<Resultado<DocumentoCompleto>> Abrir(Guid pedidoId, Guid documentoId, CancellationToken cancelacion = default) => PendienteAsync<DocumentoCompleto>();

        public Task<Resultado<VerificacionDeDocumento>> Verificar(string? codigo, CancellationToken cancelacion = default) => PendienteAsync<VerificacionDeDocumento>();

        public Task<Resultado<IReadOnlyList<NotaPendiente>>> NotasPendientes(CancellationToken cancelacion = default) => PendienteAsync<IReadOnlyList<NotaPendiente>>();

        public Task<Resultado<ResumenDeDocumento>> Anonimizar(Guid solicitudId, string numero, CancellationToken cancelacion = default) => PendienteAsync<ResumenDeDocumento>();
    }

    private sealed class LecturaDeSolicitudesPendiente : ILecturaDeSolicitudesDeDatos
    {
        public Task<Resultado<SolicitudDeDatosDeUnaCuenta>> Leer(Guid solicitudId, CancellationToken cancelacion = default) => PendienteAsync<SolicitudDeDatosDeUnaCuenta>();
    }

    private sealed class AnonimizacionDeComprobantePendiente : IAplicadorDeAnonimizacionDeComprobante
    {
        public Task<ResultadoDeAplicacionDeSupresion> Aplicar(string identificadorOpaco, CancellationToken cancelacion = default) => Task.FromResult(ResultadoDeAplicacionDeSupresion.Fallida);
    }
}
