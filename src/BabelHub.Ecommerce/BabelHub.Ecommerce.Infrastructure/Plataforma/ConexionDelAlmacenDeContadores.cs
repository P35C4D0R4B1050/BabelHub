using StackExchange.Redis;

namespace BabelHub.Ecommerce.Infrastructure.Plataforma;

/// <summary>
/// La conexión al almacén de contadores de límites (el Redis con el usuario ACL <c>limites</c>), compartida por el motor de límites y el contador del gasto del asistente
/// (<c>asistente-compra-ia</c> D08). Es un singleton perezoso con su propio tipo para que no se confunda con otro Redis: la abre el primero que la pide.
/// </summary>
public sealed class ConexionDelAlmacenDeContadores(Func<IConnectionMultiplexer> abrir)
{
    private readonly Lazy<IConnectionMultiplexer> _conexion = new(abrir, LazyThreadSafetyMode.ExecutionAndPublication);

    public IConnectionMultiplexer Conexion => _conexion.Value;
}
