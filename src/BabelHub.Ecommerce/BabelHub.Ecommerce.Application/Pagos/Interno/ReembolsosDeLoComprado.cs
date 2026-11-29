using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pagos;

namespace BabelHub.Ecommerce.Application.Pagos.Interno;

/// <summary>La lectura de los reembolsos completados para las notas de anulación; la implementa la Infraestructura.</summary>
internal interface ILecturasDeReembolsosCompletados
{
    /// <summary>
    /// Hasta <paramref name="maximo"/> reembolsos <b>reembolsados</b> que <b>no</b> son compensaciones (ni, por tanto, devoluciones de un cobro sobrante), con sus líneas, ordenados por identificador y posteriores a <paramref name="despuesDe"/>.
    /// Sin filtro por fecha (D03).
    /// </summary>
    Task<IReadOnlyList<Reembolso>> CompletadosDeLoComprado(Guid? despuesDe, int maximo, CancellationToken cancelacion = default);
}

/// <summary>
/// <see cref="IReembolsosCompletados"/> (<c>ecommerce-comprobantes</c> plan §4, D03): páginas por identificador de los reembolsos completados de lo comprado, sin datos de pago. Es de un trabajo del sistema: otro actor recibe «prohibido» con el
/// acceso denegado registrado.
/// </summary>
internal sealed class ReembolsosDeLoCompradoDeLaAplicacion(IActorActual actores, IDenegacionDeAcceso denegaciones, ILecturasDeReembolsosCompletados lecturas, IUnidadDeTrabajo unidad) : IReembolsosCompletados
{
    public async Task<Resultado<PaginaDeReembolsosCompletados>> Listar(Guid? despuesDe, int tamano = IReembolsosCompletados.TamanoMaximoDePagina, CancellationToken cancelacion = default)
    {
        if (actores.Actual is not { Tipo: TipoDeActor.Sistema })
        {
            await denegaciones.Registrar(new DenegacionDeAcceso("fuera-de-rol", null), cancelacion).ConfigureAwait(false);
            return Resultado<PaginaDeReembolsosCompletados>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Prohibido, ClavesDePagos.Prohibido));
        }

        if (tamano is < 1 or > IReembolsosCompletados.TamanoMaximoDePagina)
        {
            return Resultado<PaginaDeReembolsosCompletados>.Fallo(new ErrorDeAplicacion(
                CategoriaDeError.Validacion, ClavesDePagos.ValidacionFallida, [new ErrorDeCampo("tamano", ConstructorDeValidacion.FueraDeRango)]));
        }

        // Uno de más para saber si queda otra página.
        var leidos = await unidad.Ejecutar(token => lecturas.CompletadosDeLoComprado(despuesDe, tamano + 1, token), cancelacion).ConfigureAwait(false);
        var pagina = leidos.Take(tamano).Select(Describir).ToList();
        return Resultado<PaginaDeReembolsosCompletados>.Exito(new PaginaDeReembolsosCompletados(pagina, leidos.Count > tamano ? pagina[^1].ReembolsoId : null));
    }

    private static ReembolsoDeLoComprado Describir(Reembolso r) =>
        new(
            r.Id,
            r.IntencionId,
            [.. r.Lineas.Select(l => new LineaReembolsada(l.LineaId, l.Monto.Valor))],
            r.Envio.Valor,
            r.Monto.Valor,
            r.ResueltoEn ?? throw new InvalidOperationException("Un reembolso completado tiene su fecha de término."));
}
