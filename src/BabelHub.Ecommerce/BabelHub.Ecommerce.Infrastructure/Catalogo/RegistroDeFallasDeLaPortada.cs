using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BabelHub.Ecommerce.Infrastructure.Catalogo;

/// <summary>
/// Registra las fallas de la portada (D04; MUE-17, AUD-29, AM50): <b>a lo más una vez por motivo y minuto en cada proceso</b> escribe la entrada del registro técnico (que hereda el <c>traceId</c> de la
/// solicitud) y publica la alerta <b>en segundo plano</b>, con su propio alcance de dependencias. La portada no espera a que se escriba y ninguna falla del almacén de alertas le llega. Es un singleton.
/// </summary>
public sealed class RegistroDeFallasDeLaPortada(IServiceScopeFactory alcances, IReloj reloj, ILogger<RegistroDeFallasDeLaPortada> registro) : IRegistroDeFallasDeLaPortada
{
    public static readonly TimeSpan Ventana = TimeSpan.FromMinutes(1);

    private readonly object _candado = new();
    private readonly Dictionary<string, DateTimeOffset> _ultimas = [];

    public void Registrar(string motivo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);
        var ahora = reloj.Ahora;
        lock (_candado)
        {
            if (_ultimas.TryGetValue(motivo, out var ultima) && ahora - ultima is { } edad && edad >= TimeSpan.Zero && edad < Ventana)
            {
                return;
            }

            _ultimas[motivo] = ahora;
        }

        registro.LogWarning("Falla técnica de la portada: {Motivo}", motivo);

        // Sin el contexto de la solicitud: la publicación no puede heredar su transacción, su actor ni su cancelación.
        using (ExecutionContext.SuppressFlow())
        {
            _ = Task.Run(() => Publicar(motivo, ahora));
        }
    }

    private async Task Publicar(string motivo, DateTimeOffset instante)
    {
        try
        {
            var alcance = alcances.CreateAsyncScope();
            await using (alcance.ConfigureAwait(false))
            {
                await alcance.ServiceProvider.GetRequiredService<IPublicadorDeAlertasTecnicas>().Publicar(new AlertaTecnica(motivo, instante)).ConfigureAwait(false);
            }
        }
        catch (Exception excepcion)
        {
            registro.LogWarning("No se pudo publicar la alerta de la portada {Motivo}: {Tipo}", motivo, excepcion.GetType().Name);
        }
    }
}
