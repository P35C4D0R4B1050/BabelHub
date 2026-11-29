using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary><see cref="ICupoDeSugerencias"/> (<c>web-busqueda-en-listas</c> BUS-22; plan §6). El rechazo deja su evento por la política.</summary>
internal sealed class CupoDeSugerencias(IActorActual actores, IControlDeLimites limites) : ICupoDeSugerencias
{
    public async Task<ErrorDeAplicacion?> Reservar(CancellationToken cancelacion = default)
    {
        var resultado = actores.Actual is { Tipo: TipoDeActor.Usuario, UsuarioId: { } usuario }
            ? await limites.Reservar(PoliticasDeLimite.SugerenciasPorUsuario, usuario.ToString("D"), cancelacion: cancelacion).ConfigureAwait(false)
            : await limites.Reservar(PoliticasDeLimite.SugerenciasPorOrigen, cancelacion: cancelacion).ConfigureAwait(false);
        return resultado.Estado switch
        {
            EstadoDeLimite.Permitido => null,
            EstadoDeLimite.Excedido => RechazosDeBusqueda.LimiteExcedido(Math.Max(1, resultado.EsperaEnSegundos ?? 1)),
            _ => RechazosDeBusqueda.ServicioNoDisponible(),
        };
    }
}
