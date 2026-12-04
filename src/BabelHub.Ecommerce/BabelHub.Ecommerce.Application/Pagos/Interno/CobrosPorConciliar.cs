using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pagos;

namespace BabelHub.Ecommerce.Application.Pagos.Interno;

internal sealed record EntradaDeListarCobrosPorConciliar(int Pagina, int Tamano);

/// <summary>
/// Los cobros por conciliar de la plataforma para la administración central (T64; PAG-67, PAG-68): <b>solo identificadores</b>, lo que cobró la pasarela y cuándo se detectó. No lleva datos personales ni la orden de la pasarela; el pedido es
/// la intención de pago a la que correspondía el intento (el cobro no se vincula a un pedido, D29). Del más antiguo al más nuevo.
/// </summary>
internal sealed class ListarCobrosPorConciliar(AutorizadorDePagos autorizador, IRepositorioDePagos repositorio, IUnidadDeTrabajo unidad) : ICasoDeUso<EntradaDeListarCobrosPorConciliar, PaginaDeCobrosPorConciliar>
{
    public const int TamanoMaximo = 100;

    public async Task<Resultado<PaginaDeCobrosPorConciliar>> Ejecutar(EntradaDeListarCobrosPorConciliar entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        if (await autorizador.ExigirAdministracionCentral(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<PaginaDeCobrosPorConciliar>.Fallo(rechazo);
        }

        if (entrada.Pagina < 1 || entrada.Tamano < 1 || entrada.Tamano > TamanoMaximo)
        {
            return FallosDePagos.De<PaginaDeCobrosPorConciliar>(CategoriaDeError.Validacion, ClavesDePagos.ValidacionFallida, [new ErrorDeCampo(entrada.Pagina < 1 ? "pagina" : "tamano", "invalido")]);
        }

        var (intentos, total) = await unidad.Ejecutar(token => repositorio.ListarIntentosPorConciliar(entrada.Pagina, entrada.Tamano, token), cancelacion).ConfigureAwait(false);
        return Resultado<PaginaDeCobrosPorConciliar>.Exito(new PaginaDeCobrosPorConciliar([.. intentos.Select(AVista)], entrada.Pagina, entrada.Tamano, total));
    }

    private static CobroPorConciliarVista AVista(IntentoDeCobro intento) =>
        new(intento.Id, intento.IntencionId, (intento.ImporteCobrado ?? intento.Importe).Valor, intento.MonedaCobrada ?? Importe.Moneda, intento.ResueltoEn ?? intento.IniciadoEn);
}

/// <summary>El contrato público <see cref="ICobrosPorConciliar"/> sobre sus casos de uso (T64; PAG-67).</summary>
internal sealed class CobrosPorConciliarDePagos(ListarCobrosPorConciliar listar, CerrarCobroPorConciliar cerrar, ReembolsarCobroPorConciliar reembolsar) : ICobrosPorConciliar
{
    public Task<Resultado<PaginaDeCobrosPorConciliar>> Listar(int pagina, int tamano, CancellationToken cancelacion = default) =>
        listar.Ejecutar(new EntradaDeListarCobrosPorConciliar(pagina, tamano), cancelacion);

    public Task<Resultado<Guid>> Cerrar(EntradaDeCerrarCobroPorConciliar entrada, CancellationToken cancelacion = default) => cerrar.Ejecutar(entrada, cancelacion);

    public Task<Resultado<Guid>> Reembolsar(Guid intentoId, CancellationToken cancelacion = default) => reembolsar.Ejecutar(intentoId, cancelacion);
}
