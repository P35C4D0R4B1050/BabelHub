using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web;

// Los traslados en pantalla (PNL-14 a PNL-17, PNL-19, PNL-30). «SucursalDeLaPantalla» es el código de la ruta /sucursal/{codigo}/…; nulo en las pantallas de la red (logística y administración central).

public enum AccionDeTraslado
{
    Aprobar,
    Rechazar,
    Cancelar,
    Despachar,
    Recibir,
    RegistrarGuia,
}

/// <summary>
/// Un traslado en una fila, con los datos de PNL-30 y <b>solo las acciones</b> que su estado, su vínculo con un pedido y los permisos dan a quien mira (PNL-15). Uno vinculado a un pedido sin
/// <see cref="FechaEstimadaDeLlegada"/> se muestra «por confirmar»; los no vinculados no tienen fecha estimada.
/// </summary>
public sealed record FilaDeTraslado(
    Guid TrasladoId,
    long? Numero,
    LibroEnPantalla Libro,
    int Cantidad,
    SucursalEnPantalla Origen,
    SucursalEnPantalla Destino,
    EstadoDeTrasladoDeGestion Estado,
    DateTimeOffset SolicitadoEn,
    string? Motivo,
    string? MotivoDeCierre,
    string? Guia,
    bool VinculadoAUnPedido,
    bool PedidoAnulado,
    DateOnly? FechaEstimadaDeLlegada,
    IReadOnlyList<AccionDeTraslado> Acciones)
{
    public override string ToString() => $"{nameof(FilaDeTraslado)} {{ TrasladoId = {TrasladoId}, Estado = {Estado} }}";
}

/// <summary>Los traslados que llegan a la sucursal o los que salen de ella.</summary>
public enum SentidoDeTraslado
{
    Entrante,
    Saliente,
}

/// <summary>
/// Los traslados pedidos por el encargado. <see cref="Texto"/> busca por el número, el título o el ISBN del libro o el nombre de una sucursal y <see cref="Sentido"/> deja solo una de las dos listas (<c>web-busqueda-en-listas</c> spec §5).
/// </summary>
public sealed record ConsultaDeTrasladosDeSucursal(
    string CodigoDeSucursal, EstadoDeTrasladoDeGestion? Estado = null, int PaginaDeEntrantes = 1, int PaginaDeSalientes = 1, string? Texto = null, SentidoDeTraslado? Sentido = null)
{
    public override string ToString() => $"{nameof(ConsultaDeTrasladosDeSucursal)} {{ CodigoDeSucursal = {CodigoDeSucursal}, Sentido = {Sentido} }}";
}

/// <summary>
/// Los traslados de una sucursal, entrantes y salientes, del más reciente al más antiguo y en páginas de 20. <see cref="Busqueda"/> dice cómo fue la búsqueda: con <see cref="EstadoDeLaBusqueda.Recortada"/> se pide afinarla (BUS-16).
/// </summary>
public sealed record TrasladosDeSucursalEnPantalla(
    SucursalEnPantalla Sucursal,
    BloqueDePantalla<PaginaEnPantalla<FilaDeTraslado>> Entrantes,
    BloqueDePantalla<PaginaEnPantalla<FilaDeTraslado>> Salientes,
    EstadoDeLaBusqueda Busqueda = EstadoDeLaBusqueda.SinTexto);

/// <summary>Los filtros de la red; <see cref="SoloDemorados"/> son los vinculados a un pedido que llevan más de 48 horas sin aprobarse (PNL-19). <see cref="Texto"/> busca como en la sucursal.</summary>
public sealed record ConsultaDeTrasladosDeLaRed(
    EstadoDeTrasladoDeGestion? Estado = null, string? Origen = null, string? Destino = null, bool SoloDemorados = false, int Pagina = 1, string? Texto = null)
{
    public override string ToString() => $"{nameof(ConsultaDeTrasladosDeLaRed)} {{ Estado = {Estado}, Pagina = {Pagina} }}";
}

/// <summary>La lista de toda la red. Con <paramref name="FiltroDesconocido"/>, el origen o el destino pedidos no están en la red: no se buscó nada (<c>web-busqueda-en-listas</c> BUS-15).</summary>
public sealed record TrasladosDeLaRedEnPantalla(
    BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>> Sucursales,
    BloqueDePantalla<PaginaEnPantalla<FilaDeTraslado>> Traslados,
    EstadoDeLaBusqueda Busqueda = EstadoDeLaBusqueda.SinTexto,
    bool FiltroDesconocido = false);

/// <summary>Lo elegido hasta ahora al preparar una solicitud en dos pasos: el texto de búsqueda, el libro y, para la administración central, el destino.</summary>
public sealed record PreparacionDeSolicitud(string? SucursalDeLaPantalla, string? Texto = null, Guid? EdicionId = null, string? Destino = null);

/// <summary>
/// El formulario de una solicitud (PNL-17): el encargado tiene <see cref="DestinoFijo"/> (su sucursal); la administración elige entre <see cref="DestinosElegibles"/>. Los <see cref="Origenes"/> existen cuando ya hay libro y destino:
/// las sucursales distintas del destino con stock vendible, sin cantidades; vacíos, la pantalla dice que no hay origen posible.
/// </summary>
public sealed record SolicitudDeTrasladoEnPantalla(
    SucursalEnPantalla? DestinoFijo,
    BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>>? DestinosElegibles,
    EstadoDeLaBusqueda Busqueda,
    IReadOnlyList<LibroEnPantalla> Coincidencias,
    LibroEnPantalla? Libro,
    string? Destino,
    BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>>? Origenes);

/// <summary>Una solicitud enviada. El <see cref="Destino"/> viaja también para el encargado y el caso de uso lo compara: uno forjado es un acceso denegado, no un dato inválido (plan §6).</summary>
public sealed record SolicitarTrasladoEnPantallaEntrada(string? SucursalDeLaPantalla, Guid EdicionId, string? Origen, string? Destino, int? Cantidad, string? Motivo)
{
    public override string ToString() => nameof(SolicitarTrasladoEnPantallaEntrada);
}

public sealed record TrasladoSolicitado(Guid TrasladoId, long? Numero);

/// <summary>Una acción sobre un traslado: <see cref="Motivo"/> al rechazar o cancelar y <see cref="Guia"/> al registrar la guía.</summary>
public sealed record AccionSobreTrasladoEntrada(string? SucursalDeLaPantalla, Guid TrasladoId, AccionDeTraslado Accion, string? Motivo = null, string? Guia = null)
{
    public override string ToString() => $"{nameof(AccionSobreTrasladoEntrada)} {{ TrasladoId = {TrasladoId}, Accion = {Accion} }}";
}

/// <summary>El resultado de una acción y, si no se aplicó o no se sabe, el estado actual del traslado (PNL-16); <see langword="null"/> si no hace falta consultarlo.</summary>
public sealed record ResultadoDeAccionDeTraslado(EscrituraEnPantalla<FilaDeTraslado> Escritura, BloqueDePantalla<FilaDeTraslado>? EstadoActual = null);

/// <summary>Los traslados en pantalla, según la tabla de permisos de la spec (§5).</summary>
public interface ITrasladosEnPantalla
{
    Task<Resultado<TrasladosDeSucursalEnPantalla>> ConsultarDeSucursal(ConsultaDeTrasladosDeSucursal consulta, CancellationToken cancelacion = default);

    Task<Resultado<TrasladosDeLaRedEnPantalla>> ConsultarDeLaRed(ConsultaDeTrasladosDeLaRed consulta, CancellationToken cancelacion = default);

    Task<Resultado<SolicitudDeTrasladoEnPantalla>> PrepararSolicitud(PreparacionDeSolicitud preparacion, CancellationToken cancelacion = default);

    Task<Resultado<EscrituraEnPantalla<TrasladoSolicitado>>> Solicitar(SolicitarTrasladoEnPantallaEntrada entrada, CancellationToken cancelacion = default);

    Task<Resultado<ResultadoDeAccionDeTraslado>> Actuar(AccionSobreTrasladoEntrada entrada, CancellationToken cancelacion = default);
}
