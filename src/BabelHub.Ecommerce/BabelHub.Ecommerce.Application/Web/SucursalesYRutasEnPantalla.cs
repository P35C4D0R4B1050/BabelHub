using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web;

// Sucursales y rutas (PNL-20 a PNL-22): solo la administración central.

/// <summary>El encargado activo de una sucursal; <see cref="NombreDelEncargado"/> nulo es «sin encargado». Si Identidad no responde, el bloque no está disponible (nunca «sin encargado»).</summary>
public sealed record EncargadoEnPantalla(string? NombreDelEncargado)
{
    public override string ToString() => nameof(EncargadoEnPantalla);
}

/// <summary>Una sucursal con su encargado, sus totales y sus unidades vendidas; cada parte falla por separado.</summary>
public sealed record FilaDeSucursal(
    string Codigo,
    string Nombre,
    string Region,
    bool EsFuenteDeRecepcion,
    BloqueDePantalla<EncargadoEnPantalla> Encargado,
    BloqueDePantalla<TotalesDeStock> Totales,
    BloqueDePantalla<int> UnidadesVendidas30);

/// <summary>El total de la red: la suma de las sucursales; si falta alguna, no disponible.</summary>
public sealed record TotalDeLaRed(BloqueDePantalla<TotalesDeStock> Totales, BloqueDePantalla<int> UnidadesVendidas30);

public sealed record ListadoDeSucursales(BloqueDePantalla<IReadOnlyList<FilaDeSucursal>> Sucursales, TotalDeLaRed Total);

/// <summary>Los datos de una sucursal para editarla, con su contacto de notificación: solo la administración central, nunca se imprime ni se conserva (PNL-21, PNL-26).</summary>
public sealed record SucursalParaEditar(string Codigo, string Nombre, string Region, string? ContactoDeNotificacion)
{
    public override string ToString() => $"{nameof(SucursalParaEditar)} {{ Codigo = {Codigo} }}";
}

public sealed record RegistrarSucursalEnPantallaEntrada(string? Codigo, string? Nombre, string? Region, string? ContactoDeNotificacion)
{
    public override string ToString() => $"{nameof(RegistrarSucursalEnPantallaEntrada)} {{ Codigo = {Codigo} }}";
}

public sealed record EditarSucursalEnPantallaEntrada(string? Codigo, string? Nombre, string? Region, string? ContactoDeNotificacion)
{
    public override string ToString() => $"{nameof(EditarSucursalEnPantallaEntrada)} {{ Codigo = {Codigo} }}";
}

public sealed record SucursalGuardada(string Codigo);

/// <summary>Las sucursales entre las que se elige la fuente de recepción y la actual (<see langword="null"/> si no hay).</summary>
public sealed record RecepcionEnPantalla(IReadOnlyList<OpcionDeSucursal> Sucursales, string? CodigoActual);

public interface ISucursalesEnPantalla
{
    Task<Resultado<ListadoDeSucursales>> Consultar(CancellationToken cancelacion = default);

    Task<Resultado<BloqueDePantalla<SucursalParaEditar>>> ConsultarParaEditar(string codigoDeSucursal, CancellationToken cancelacion = default);

    Task<Resultado<BloqueDePantalla<RecepcionEnPantalla>>> ConsultarRecepcion(CancellationToken cancelacion = default);

    Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> Registrar(RegistrarSucursalEnPantallaEntrada entrada, CancellationToken cancelacion = default);

    Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> Editar(EditarSucursalEnPantallaEntrada entrada, CancellationToken cancelacion = default);

    Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> DesignarRecepcion(string codigoDeSucursal, CancellationToken cancelacion = default);
}

public sealed record FilaDeRuta(SucursalEnPantalla Origen, SucursalEnPantalla Destino, int Dias);

/// <summary>Las rutas definidas y las sucursales para elegir origen y destino.</summary>
public sealed record ListadoDeRutas(BloqueDePantalla<IReadOnlyList<FilaDeRuta>> Rutas, BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>> Sucursales);

public sealed record DefinirRutaEnPantallaEntrada(string? Origen, string? Destino, int? Dias);

public sealed record RutaDefinida(string Origen, string Destino, int Dias);

public interface IRutasEnPantalla
{
    Task<Resultado<ListadoDeRutas>> Consultar(CancellationToken cancelacion = default);

    Task<Resultado<EscrituraEnPantalla<RutaDefinida>>> Definir(DefinirRutaEnPantallaEntrada entrada, CancellationToken cancelacion = default);
}
