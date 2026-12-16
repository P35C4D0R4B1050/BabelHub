namespace BabelHub.Ecommerce.Application.Asistente.Interno;

/// <summary>
/// El límite de consultas simultáneas al modelo (ASI-20, D04): 5 en todo el proceso y 2 por cliente, de intento inmediato (sin cola: sin cupo, «ocupado» al instante).
/// El turno se toma una vez por consulta antes de llamar y se libera al desecharlo (en <c>finally</c>); desecharlo dos veces no libera dos veces. Es por proceso: hay
/// una instancia de la tienda (riesgo R05).
/// </summary>
internal sealed class LimitadorDeConsultasAlModelo
{
    private readonly SemaphoreSlim _global;
    private readonly int _maximoPorSujeto;
    private readonly Dictionary<Guid, int> _porSujeto = [];
    private readonly Lock _cerrojo = new();

    public LimitadorDeConsultasAlModelo(int maximoGlobal, int maximoPorSujeto)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximoGlobal, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximoPorSujeto, 1);
        _global = new SemaphoreSlim(maximoGlobal, maximoGlobal);
        _maximoPorSujeto = maximoPorSujeto;
    }

    internal int TurnosDisponiblesParaPruebas => _global.CurrentCount;

    /// <summary>Un turno, o <see langword="null"/> si no hay cupo global o el cliente ya tiene sus 2 consultas en curso.</summary>
    public IDisposable? IntentarTomar(Guid sujeto)
    {
        lock (_cerrojo)
        {
            if (_porSujeto.GetValueOrDefault(sujeto) >= _maximoPorSujeto)
            {
                return null;
            }

            if (!_global.Wait(0))
            {
                return null;
            }

            _porSujeto[sujeto] = _porSujeto.GetValueOrDefault(sujeto) + 1;
        }

        return new Turno(this, sujeto);
    }

    private void Liberar(Guid sujeto)
    {
        lock (_cerrojo)
        {
            var restantes = _porSujeto.GetValueOrDefault(sujeto) - 1;
            if (restantes <= 0)
            {
                _porSujeto.Remove(sujeto);
            }
            else
            {
                _porSujeto[sujeto] = restantes;
            }

            _global.Release();
        }
    }

    private sealed class Turno(LimitadorDeConsultasAlModelo limitador, Guid sujeto) : IDisposable
    {
        private int _liberado;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _liberado, 1) == 0)
            {
                limitador.Liberar(sujeto);
            }
        }
    }
}
