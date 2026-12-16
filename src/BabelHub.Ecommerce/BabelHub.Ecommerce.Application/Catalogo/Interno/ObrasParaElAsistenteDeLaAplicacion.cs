using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Catalogo.Interno;

/// <summary>La lectura de la base del catálogo compacto del asistente: las obras que se ofrecen en <paramref name="hoyEnLima"/>, a lo más <paramref name="tope"/>.</summary>
public interface ILecturasParaElAsistente
{
    Task<IReadOnlyList<ObraParaElAsistente>> ObrasOfrecidas(DateOnly hoyEnLima, int tope, CancellationToken cancelacion = default);
}

/// <summary>
/// <see cref="IObrasParaElAsistente"/> (<c>asistente-compra-ia</c> D03): las obras que el catálogo ofrece hoy en Lima, con el tope del contrato. No recibe nada que consulte al Inventario (lo comprueba una prueba de
/// arquitectura): el catálogo compacto no lleva disponibilidad.
/// </summary>
internal sealed class ObrasParaElAsistenteDeLaAplicacion(ILecturasParaElAsistente lecturas, IReloj reloj) : IObrasParaElAsistente
{
    public async Task<Resultado<IReadOnlyList<ObraParaElAsistente>>> ListarOfrecidas(CancellationToken cancelacion = default) =>
        Resultado<IReadOnlyList<ObraParaElAsistente>>.Exito(
            await lecturas.ObrasOfrecidas(reloj.HoyEnLima, IObrasParaElAsistente.TopeDeObras, cancelacion).ConfigureAwait(false));
}
