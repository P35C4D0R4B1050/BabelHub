using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Carrito;

// Lo que Carrito necesita de la interfaz web, declarado por Carrito e implementado por el módulo Web: así Carrito no depende de Web, que (por las pantallas de gestión) depende de Pedidos, y este, de Pagos y de Carrito
// (docs/03-diseno-de-software/04-modulos-y-contratos.md §1.1).

/// <summary>La versión vigente de cada texto legal que se acepta al comprar (CAR-12, CAR-13, CAR-28).</summary>
public interface IVersionesDeTextosDeCompra
{
    /// <summary>La versión vigente del texto; un fallo si Identidad no la informa (no se inventa una).</summary>
    Task<Resultado<string>> VersionVigente(TextoLegalDeCompra texto, CancellationToken cancelacion = default);
}

/// <summary>Una sucursal registrada: su código estable y su nombre.</summary>
public sealed record SucursalRegistrada(string Codigo, string Nombre);

/// <summary>Las sucursales conocidas; <see cref="ListaDisponible"/> es falso cuando no hay ninguna lista.</summary>
public sealed record SucursalesRegistradas(bool ListaDisponible, IReadOnlyList<SucursalRegistrada> Sucursales);

/// <summary>La lista de sucursales registradas que alimenta la ficha (la última conocida, que no caduca, CAR-43): contra ella se comprueba la sucursal de cada línea (CAR-39) y la de cada tarifa de envío.</summary>
public interface ISucursalesRegistradas
{
    Task<SucursalesRegistradas> Conocidas(CancellationToken cancelacion = default);

    /// <summary>El código si pertenece a la lista de sucursales; <see langword="null"/> si no, o si no hay ninguna lista conocida.</summary>
    Task<string?> Validar(string? codigo, CancellationToken cancelacion = default);
}
