namespace BabelHub.Ecommerce.Application.Plataforma;

// El puerto de gestión del Inventario (web-paneles-de-gestion D02): las operaciones del personal, aparte de IClienteDelInventario (que es el de la compra). Modelos propios, sin DTOs de Shared ni tipos del Dominio.
// Las notas, los motivos, las guías y el contacto de notificación son texto de un empleado o dato personal: ningún modelo que los lleve los imprime en su ToString (PNL-26).

/// <summary>Estado de stock de una edición en una sucursal según su vendible (FUE-18): sin stock, bajo o normal.</summary>
public enum EstadoDeStockDeGestion
{
    SinStock,
    Bajo,
    Normal,
}

/// <summary>El ciclo de vida de un traslado (TRA-03).</summary>
public enum EstadoDeTrasladoDeGestion
{
    Solicitado,
    Aprobado,
    EnTransito,
    Recibido,
    Rechazado,
    Cancelado,
}

/// <summary>Los motivos de un ajuste de stock (AJU-02); solo merma, daño y corrección de conteo se registran a mano.</summary>
public enum MotivoDeAjusteDeGestion
{
    Merma,
    Danio,
    CorreccionDeConteo,
    IngresoDeMercaderia,
    Devolucion,
}

/// <summary>Una página de una lista del Inventario y el total que cumple los filtros.</summary>
public sealed record PaginaDeGestion<T>(IReadOnlyList<T> Elementos, int Pagina, int Tamano, int Total);

/// <summary>Una sucursal en el listado de la administración (FUE-11).</summary>
public sealed record FuenteDeGestion(string Codigo, string Nombre, string Region, bool EsFuenteDeRecepcion);

/// <summary>Una sucursal con sus totales de stock (FUE-11, PNL-05): <see cref="ContactoDeNotificacion"/> solo llega a la administración central y nunca se imprime ni se conserva.</summary>
public sealed record FuenteConTotales(string Codigo, string Nombre, string Region, bool EsFuenteDeRecepcion, int Fisico, int Reservado, int Vendible, string? ContactoDeNotificacion = null)
{
    public override string ToString() => $"{nameof(FuenteConTotales)} {{ Codigo = {Codigo} }}";
}

/// <summary>Una sucursal nueva (FUE-06).</summary>
public sealed record FuenteARegistrar(string Codigo, string Nombre, string Region, string? ContactoDeNotificacion)
{
    public override string ToString() => $"{nameof(FuenteARegistrar)} {{ Codigo = {Codigo} }}";
}

/// <summary>Los datos que cambian al editar una sucursal; el código no cambia (FUE-16).</summary>
public sealed record CambiosDeFuente(string Nombre, string Region, string? ContactoDeNotificacion)
{
    public override string ToString() => nameof(CambiosDeFuente);
}

/// <summary>Los filtros de las existencias de una sucursal: hasta 50 ediciones, un estado de stock y «solo las que tienen stock físico».</summary>
public sealed record FiltroDeExistenciasDeGestion(IReadOnlyList<Guid>? EdicionIds = null, EstadoDeStockDeGestion? Estado = null, bool ConFisico = false, int Pagina = 1, int Tamano = 20);

/// <summary>Físico, reservado y vendible de una edición en una sucursal y sus unidades vendidas de los últimos 30 días (<see langword="null"/> si el Inventario no las informa: nunca cero por omisión).</summary>
public sealed record ExistenciaDeGestion(Guid EdicionId, int Fisico, int Reservado, int Vendible, EstadoDeStockDeGestion Estado, int? Vendidas30);

public sealed record VendidasDeFuente(string CodigoDeFuente, int Unidades);

/// <summary>Las unidades vendidas de los últimos <see cref="Dias"/> días: de una sucursal o, para la administración central, de la red con su desglose (FUE-21).</summary>
public sealed record UnidadesVendidasDeGestion(int Dias, int Total, IReadOnlyList<VendidasDeFuente> PorFuente);

/// <summary>El plazo de una ruta entre dos sucursales; <see langword="null"/> si no está definida (FUE-13).</summary>
public sealed record RutaDeGestion(string CodigoDeOrigen, string CodigoDeDestino, int? Dias);

/// <summary>Un ajuste manual (AJU-01): <see cref="Cantidad"/> en merma o daño y <see cref="ConteoReal"/> en la corrección de conteo.</summary>
public sealed record AjusteARegistrar(string CodigoDeFuente, Guid EdicionId, MotivoDeAjusteDeGestion Motivo, int? Cantidad, int? ConteoReal, string? Nota)
{
    public override string ToString() => nameof(AjusteARegistrar);
}

/// <summary>Un ajuste aplicado o del historial (AJU-17): <see cref="UsuarioId"/> es nulo tras la depuración y <see cref="Nota"/> solo llega a la administración central.</summary>
public sealed record AjusteDeGestion(
    Guid AjusteId, string CodigoDeFuente, Guid EdicionId, MotivoDeAjusteDeGestion Motivo, Guid? UsuarioId, DateTimeOffset Instante, int FisicoAnterior, int FisicoPosterior, string? Nota = null)
{
    public override string ToString() => $"{nameof(AjusteDeGestion)} {{ AjusteId = {AjusteId} }}";
}

/// <summary>El rechazo de un conteo menor que lo reservado (AJU-06, PNL-28): los primeros pedidos que reservan las unidades (identificadores opacos) y cuántos son en total (<see langword="null"/> si no se informa).</summary>
public sealed record RechazoDeConteoDelInventario(IReadOnlyList<Guid> PedidoIds, int? TotalDePedidos);

/// <summary>
/// Los filtros de la lista de traslados. <see cref="CodigoDeFuente"/> es origen o destino; <see cref="DemoraMinimaEnHoras"/>, los solicitados desde hace al menos esas horas; <see cref="MasAntiguosPrimero"/> invierte el orden (las alertas del resumen).
/// </summary>
public sealed record FiltroDeTrasladosDeGestion(
    EstadoDeTrasladoDeGestion? Estado = null,
    string? CodigoDeFuente = null,
    string? CodigoDeOrigen = null,
    string? CodigoDeDestino = null,
    bool? Vinculado = null,
    int? DemoraMinimaEnHoras = null,
    bool MasAntiguosPrimero = false,
    int Pagina = 1,
    int Tamano = 20,
    IReadOnlyList<Guid>? EdicionIds = null,
    string? Numero = null,
    IReadOnlyList<string>? SucursalesCoincidentes = null)
{
    /// <summary>
    /// Los criterios de una búsqueda (<c>web-busqueda-en-listas</c> BUS-02): hasta 50 ediciones, el comienzo del número visible y hasta 20 sucursales (origen o destino). Se combinan como «cualquiera de ellos» y se intersecan con el alcance y con los demás
    /// filtros.
    /// </summary>
    public bool TieneBusqueda => EdicionIds is { Count: > 0 } || !string.IsNullOrEmpty(Numero) || SucursalesCoincidentes is { Count: > 0 };

    public override string ToString() => nameof(FiltroDeTrasladosDeGestion);
}

/// <summary>Un traslado (TRA-01 a TRA-21): el vinculado a un pedido es el que trae <see cref="PedidoId"/>.</summary>
public sealed record TrasladoDeGestion(
    Guid TrasladoId,
    long? Numero,
    Guid EdicionId,
    int Cantidad,
    string CodigoDeOrigen,
    string CodigoDeDestino,
    EstadoDeTrasladoDeGestion Estado,
    string? Motivo,
    string? MotivoDeCierre,
    Guid? PedidoId,
    bool PedidoAnulado,
    string? Guia,
    DateTimeOffset SolicitadoEn,
    DateOnly? FechaEstimadaDeLlegada)
{
    public override string ToString() => $"{nameof(TrasladoDeGestion)} {{ TrasladoId = {TrasladoId}, Estado = {Estado} }}";
}

/// <summary>Una sucursal que puede ser el origen de un traslado: sin cantidades (TRA-02).</summary>
public sealed record OrigenDeTraslado(string Codigo, string Nombre);

/// <summary>Una solicitud de traslado de reposición (TRA-01).</summary>
public sealed record SolicitudDeTraslado(Guid EdicionId, int Cantidad, string CodigoDeOrigen, string CodigoDeDestino, string Motivo)
{
    public override string ToString() => nameof(SolicitudDeTraslado);
}

/// <summary>Una sucursal y un estado en el resumen de traslados de un periodo: cuántos la tienen como origen y como destino (<c>ecommerce-indicadores</c> KPI-10).</summary>
public sealed record FilaDeResumenDeTraslados(string CodigoDeFuente, EstadoDeTrasladoDeGestion Estado, int ComoOrigen, int ComoDestino);

/// <summary>
/// El puerto con el que las pantallas de gestión llaman al Inventario (contratos v1), <b>una operación por llamada</b> y siempre con el token del usuario de la sesión (D10): el permiso lo decide el Inventario. Los nombres de las sucursales
/// para filtros y selectores salen de <see cref="IClienteDelInventario.ListarSucursales"/>. <b>Una falla nunca es una excepción</b> y el resultado distingue:
/// <list type="bullet">
/// <item><see cref="EstadoDeLlamadaAlInventario.Rechazada"/>: respondió que no (400, 401, 403, 404, 409 o 422), con su <c>INV-…</c> estable: nada se aplicó; en un dato inválido trae
/// <see cref="ResultadoDelInventario.CamposInvalidos"/> y en un conteo menor que lo reservado, <see cref="ResultadoDelInventario.Conteo"/>.</item>
/// <item><see cref="EstadoDeLlamadaAlInventario.LimiteExcedido"/>: 429, con <see cref="ResultadoDelInventario.Limite"/>.</item>
/// <item><see cref="EstadoDeLlamadaAlInventario.NoDisponible"/>: sin respuesta o cualquier 5xx, <b>también un 503 <c>INV-SERVICIO-NO-DISPONIBLE</c></b>: el Inventario lo devuelve igual si la conexión cae al confirmar la transacción, así que en
/// una escritura <b>no se sabe si se aplicó</b> (PNL-24).</item>
/// </list>
/// <b>Única excepción:</b> en <see cref="RegistrarAjuste"/>, que lleva clave de idempotencia y por eso se puede reenviar sin riesgo, un 503 <c>INV-SERVICIO-NO-DISPONIBLE</c> propio del Inventario es
/// <see cref="EstadoDeLlamadaAlInventario.Rechazada"/> con su código: la pantalla dice «servicio no disponible» y conserva la clave (PNL-18).
/// Solo se reintentan las lecturas y la escritura con clave de idempotencia (el ajuste).
/// </summary>
public interface IClienteDeGestionDelInventario
{
    Task<ResultadoDelInventario<IReadOnlyList<FuenteDeGestion>>> ListarFuentes(CancellationToken cancelacion = default);

    /// <summary><c>inventario.fuentes.consultar</c>: la administración central, cualquiera con su contacto; el encargado, la suya sin contacto.</summary>
    Task<ResultadoDelInventario<FuenteConTotales>> ConsultarFuente(string codigoDeFuente, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<FuenteConTotales>> RegistrarFuente(FuenteARegistrar fuente, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<FuenteConTotales>> EditarFuente(string codigoDeFuente, CambiosDeFuente cambios, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario> DesignarFuenteDeRecepcion(string codigoDeFuente, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<PaginaDeGestion<ExistenciaDeGestion>>> ListarExistencias(string codigoDeFuente, FiltroDeExistenciasDeGestion filtro, CancellationToken cancelacion = default);

    /// <summary><c>inventario.unidades-vendidas.consultar</c>: sin código, la red (solo la administración central).</summary>
    Task<ResultadoDelInventario<UnidadesVendidasDeGestion>> ConsultarUnidadesVendidas(string? codigoDeFuente, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<IReadOnlyList<RutaDeGestion>>> ListarRutas(CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<RutaDeGestion>> DefinirRuta(string codigoDeOrigen, string codigoDeDestino, int dias, CancellationToken cancelacion = default);

    /// <summary><c>inventario.ajustes.registrar</c>: repetir la <paramref name="claveDeIdempotencia"/> con la misma carga devuelve el ajuste original (AJU-22).</summary>
    Task<ResultadoDelInventario<AjusteDeGestion>> RegistrarAjuste(AjusteARegistrar ajuste, string claveDeIdempotencia, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<PaginaDeGestion<AjusteDeGestion>>> ListarAjustes(string codigoDeFuente, MotivoDeAjusteDeGestion? motivo, int pagina, int tamano, CancellationToken cancelacion = default);

    /// <summary><c>inventario.ajustes.historial</c> de hasta 50 ediciones (BUS-16): la búsqueda por título o ISBN ya resuelta. Sin implementación, falla cerrado.</summary>
    Task<ResultadoDelInventario<PaginaDeGestion<AjusteDeGestion>>> ListarAjustesDeEdiciones(
        string codigoDeFuente, IReadOnlyList<Guid> edicionIds, MotivoDeAjusteDeGestion? motivo, int pagina, int tamano, CancellationToken cancelacion = default) =>
        Task.FromResult(ResultadoDelInventario<PaginaDeGestion<AjusteDeGestion>>.SinRespuesta);

    /// <summary><c>inventario.traslados.sugerir-numeros</c>: hasta 8 números de la lista de traslados de quien pregunta que empiezan por <paramref name="numero"/> (BUS-21). Sin implementación, falla cerrado.</summary>
    Task<ResultadoDelInventario<IReadOnlyList<string>>> SugerirNumerosDeTraslado(string numero, CancellationToken cancelacion = default) =>
        Task.FromResult(ResultadoDelInventario<IReadOnlyList<string>>.SinRespuesta);

    Task<ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>> ListarTraslados(FiltroDeTrasladosDeGestion filtro, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<TrasladoDeGestion>> ConsultarTraslado(Guid trasladoId, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<IReadOnlyList<OrigenDeTraslado>>> ConsultarOrigenesPosibles(Guid edicionId, string codigoDeDestino, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<TrasladoDeGestion>> SolicitarTraslado(SolicitudDeTraslado solicitud, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<TrasladoDeGestion>> AprobarTraslado(Guid trasladoId, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<TrasladoDeGestion>> RechazarTraslado(Guid trasladoId, string motivo, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<TrasladoDeGestion>> CancelarTraslado(Guid trasladoId, string motivo, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<TrasladoDeGestion>> DespacharTraslado(Guid trasladoId, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<TrasladoDeGestion>> RecibirTraslado(Guid trasladoId, CancellationToken cancelacion = default);

    Task<ResultadoDelInventario<TrasladoDeGestion>> RegistrarGuiaDeTraslado(Guid trasladoId, string guia, CancellationToken cancelacion = default);

    /// <summary>
    /// <c>inventario.traslados.resumen</c>: los traslados solicitados desde <paramref name="desde"/> (incluido) hasta <paramref name="hasta"/> (excluido), a lo sumo 91 días; sin código, la red (solo la administración central). Solo trae las
    /// filas con algún traslado (<c>ecommerce-indicadores</c> T10).
    /// </summary>
    Task<ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>> ConsultarResumenDeTraslados(DateTimeOffset desde, DateTimeOffset hasta, string? codigoDeFuente, CancellationToken cancelacion = default);
}
