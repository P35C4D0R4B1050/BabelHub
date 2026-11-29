using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>Los roles de Pedidos. La Aplicación no referencia <c>Shared</c> (regla 6): una prueba de arquitectura compara estos valores con <c>RolesDeUsuario</c> y falla si divergen.</summary>
internal static class RolesDePedidos
{
    public const string Cliente = "cliente";
    public const string EncargadoDeSucursal = "encargado-de-sucursal";
    public const string PersonalDeLogistica = "personal-de-logistica";
    public const string AdministradorCentral = "administrador-central";
}

/// <summary>Las claves simbólicas de los fallos de Pedidos; la Api las traduce a los códigos <c>ECO-…</c> (plan §4).</summary>
internal static class ClavesDePedidos
{
    public const string NoAutenticado = "no-autenticado";
    public const string Prohibido = "prohibido";

    /// <summary>Uniforme para un pedido ajeno, inexistente, de otra sucursal, a domicilio para un encargado o de recojo para logística (PED-41): el mismo código, cuerpo y tiempo.</summary>
    public const string NoEncontrado = "no-encontrado";

    public const string ValidacionFallida = "validacion-fallida";
    public const string EstadoInvalido = "pedido-estado-invalido";
    public const string NoCancelable = "pedido-no-cancelable";
    public const string OperacionEnCurso = "pedido-operacion-en-curso";
    public const string LineaEsperaTraslado = "linea-espera-traslado";
    public const string SinLineasAnulables = "pedido-sin-lineas-anulables";
    public const string TextosPendientes = "textos-pendientes";
    public const string Conflicto = "conflicto";

    /// <summary>Otra instancia o la reanudación ya resolvió la operación en curso: no se aplica de nuevo (se traduce como <c>conflicto</c>).</summary>
    public const string OperacionYaResuelta = "operacion-ya-resuelta";
    public const string ServicioNoDisponible = "servicio-no-disponible";
    public const string LimiteExcedido = "limite-excedido";
}

/// <summary>Los motivos de las denegaciones de Pedidos (códigos cerrados y sin datos personales, AUD-06).</summary>
internal static class MotivosDeDenegacionDePedidos
{
    public const string SinSesion = "sin-sesion";
    public const string FueraDeRol = "fuera-de-rol";
    public const string FueraDeSucursal = "fuera-de-sucursal";

    /// <summary>Un pedido o una línea que no es de quien pide (o no existe): se registra con este motivo y el mismo «no encontrado» (PED-41).</summary>
    public const string RecursoAjeno = "recurso-ajeno";
}

/// <summary>Lo que pide cada operación a quien la hace (matriz rol × operación, plan §4).</summary>
internal enum OperacionDePedidos
{
    /// <summary>Mis pedidos, su detalle y cancelar: solo el titular.</summary>
    PedidosDelCliente,

    /// <summary>Preparar, marcar listas, entregar y ver los pedidos de recojo: solo el encargado de su sucursal (la administración central no figura en esta capacidad).</summary>
    GestionDeRecojo,

    /// <summary>Preparar y marcar listas pedidos a domicilio y verlos: logística y la administración central.</summary>
    GestionDeDespacho,

    /// <summary>Todos los pedidos, anular, reintentar el reembolso y las operaciones fallidas: la administración central.</summary>
    Administracion,

    /// <summary>Las cifras y los números de pedido de las pantallas de gestión de una sucursal (PNL-04, PNL-28): su encargado o la administración central.</summary>
    PanelesDeSucursal,

    /// <summary>Las cifras de ventas y pedidos de los indicadores (<c>ecommerce-indicadores</c> KPI-02): la administración central o el encargado de la sucursal que pide.</summary>
    Indicadores,
}

internal sealed record SolicitanteDePedidos(string Rol, Guid UsuarioId, Guid? SucursalId)
{
    public bool EsCliente => Rol == RolesDePedidos.Cliente;

    public bool EsEncargado => Rol == RolesDePedidos.EncargadoDeSucursal;

    public bool EsLogistica => Rol == RolesDePedidos.PersonalDeLogistica;

    public bool EsAdministracion => Rol == RolesDePedidos.AdministradorCentral;
}

/// <summary>
/// La autorización y el alcance de Pedidos (T09; PED-07, PED-08, PED-26, PED-28, PED-40, PED-41), con el <b>orden fijo</b> de plan §4: (1) el <b>rol</b>; (2) el <b>pedido y su alcance</b>: un pedido inexistente, ajeno, de otra sucursal, a domicilio para un encargado o de recojo para logística es el
/// <b>mismo</b> «no encontrado» (cuerpo y tiempo) con un evento de acceso denegado por <b>cada</b> intento (sin el valor del identificador); (3) la <b>pertenencia de los <c>lineaIds</c></b> (uno ajeno al pedido también es «no encontrado»); y (4) el estado, que es de cada caso de uso. «Prohibido» solo por
/// rol o por el parámetro de sucursal de la ruta; una sucursal que no se puede resolver se niega y se registra. Los trabajos de «sistema» no pasan por aquí: sus casos de uso exigen el actor de sistema. Cada evento se registra fuera de la transacción del caso de uso.
/// </summary>
internal sealed class AutorizadorDePedidos(IActorActual actores, IDenegacionDeAcceso denegaciones, IResolucionDeSucursal sucursales)
{
    public ErrorDeAplicacion NoEncontrado() => new(CategoriaDeError.NoEncontrado, ClavesDePedidos.NoEncontrado);

    /// <summary>El paso 1: el rol. Sin contexto o sin sesión es «no autenticado» y un rol que no es de la operación, «prohibido»; ambos dejan su evento.</summary>
    public async Task<Resultado<SolicitanteDePedidos>> ExigirRol(OperacionDePedidos operacion, CancellationToken cancelacion)
    {
        var actor = actores.Actual;
        if (actor is null or { Tipo: TipoDeActor.Anonimo })
        {
            await Denegar(MotivosDeDenegacionDePedidos.SinSesion, "ECO-NO-AUTENTICADO", cancelacion).ConfigureAwait(false);
            return Resultado<SolicitanteDePedidos>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoAutenticado, ClavesDePedidos.NoAutenticado));
        }

        if (actor is { Tipo: TipoDeActor.Usuario, UsuarioId: { } usuario, Rol: { } rol } && RolPermitido(operacion, rol))
        {
            return Resultado<SolicitanteDePedidos>.Exito(new SolicitanteDePedidos(rol, usuario, actor.SucursalId));
        }

        await Denegar(MotivosDeDenegacionDePedidos.FueraDeRol, "ECO-PROHIBIDO", cancelacion).ConfigureAwait(false);
        return Resultado<SolicitanteDePedidos>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Prohibido, ClavesDePedidos.Prohibido));
    }

    /// <summary>Solo el sistema (un trabajo de fondo): cualquier otro actor, también el personal, se rechaza con su evento.</summary>
    public async Task<ErrorDeAplicacion?> ExigirSistema(CancellationToken cancelacion)
    {
        if (actores.Actual is { Tipo: TipoDeActor.Sistema })
        {
            return null;
        }

        var sinContexto = actores.Actual is null;
        await Denegar(sinContexto ? MotivosDeDenegacionDePedidos.SinSesion : MotivosDeDenegacionDePedidos.FueraDeRol, sinContexto ? "ECO-NO-AUTENTICADO" : "ECO-PROHIBIDO", cancelacion).ConfigureAwait(false);
        return sinContexto ? new ErrorDeAplicacion(CategoriaDeError.NoAutenticado, ClavesDePedidos.NoAutenticado) : new ErrorDeAplicacion(CategoriaDeError.Prohibido, ClavesDePedidos.Prohibido);
    }

    /// <summary>
    /// El parámetro de sucursal de la ruta de la gestión de recojo: el encargado solo opera en <b>su</b> sucursal. Una sucursal que no se puede resolver o que no es la suya es «prohibido» (el parámetro de la ruta) y deja el evento de fuera de sucursal.
    /// </summary>
    public async Task<ErrorDeAplicacion?> ExigirSucursalDeLaRuta(SolicitanteDePedidos solicitante, string codigoDeSucursal, CancellationToken cancelacion)
    {
        var resuelta = string.IsNullOrWhiteSpace(codigoDeSucursal) ? null : await sucursales.IdentificadorDe(codigoDeSucursal, cancelacion).ConfigureAwait(false);
        if (resuelta is { } id && solicitante.SucursalId == id)
        {
            return null;
        }

        await Denegar(MotivosDeDenegacionDePedidos.FueraDeSucursal, "ECO-PROHIBIDO", cancelacion).ConfigureAwait(false);
        return new ErrorDeAplicacion(CategoriaDeError.Prohibido, ClavesDePedidos.Prohibido);
    }

    /// <summary>Cualquier persona con sesión y un rol de la plataforma: para las lecturas que solo devuelven identificadores y números a otra lista, que comprueba su propio alcance. Si no, «no autenticado» o «prohibido», con su evento.</summary>
    public async Task<ErrorDeAplicacion?> ExigirPersona(CancellationToken cancelacion)
    {
        var actor = actores.Actual;
        if (actor is { Tipo: TipoDeActor.Usuario, UsuarioId: not null, Rol: { } rol } && Enum.GetValues<OperacionDePedidos>().Any(o => RolPermitido(o, rol)))
        {
            return null;
        }

        var sinSesion = actor is null or { Tipo: TipoDeActor.Anonimo };
        await Denegar(sinSesion ? MotivosDeDenegacionDePedidos.SinSesion : MotivosDeDenegacionDePedidos.FueraDeRol, sinSesion ? "ECO-NO-AUTENTICADO" : "ECO-PROHIBIDO", cancelacion).ConfigureAwait(false);
        return sinSesion ? new ErrorDeAplicacion(CategoriaDeError.NoAutenticado, ClavesDePedidos.NoAutenticado) : new ErrorDeAplicacion(CategoriaDeError.Prohibido, ClavesDePedidos.Prohibido);
    }

    /// <summary>Una sucursal en el filtro de una lista que no filtra por sucursal (<c>web-busqueda-en-listas</c> BUS-24): «prohibido», con un evento.</summary>
    public async Task<ErrorDeAplicacion?> ProhibirElFiltroDeSucursal(CancellationToken cancelacion)
    {
        await Denegar(MotivosDeDenegacionDePedidos.FueraDeSucursal, "ECO-PROHIBIDO", cancelacion).ConfigureAwait(false);
        return new ErrorDeAplicacion(CategoriaDeError.Prohibido, ClavesDePedidos.Prohibido);
    }

    /// <summary>
    /// El paso 2: el pedido y su alcance. Devuelve <see langword="null"/> si <paramref name="pedido"/> es del alcance de quien pide; si no, el «no encontrado» uniforme, con un evento por cada intento.
    /// </summary>
    public async Task<ErrorDeAplicacion?> ComprobarAlcance(Pedido? pedido, SolicitanteDePedidos solicitante, CancellationToken cancelacion)
    {
        if (pedido is not null && await EsDelAlcance(pedido, solicitante, cancelacion).ConfigureAwait(false))
        {
            return null;
        }

        await Denegar(MotivosDeDenegacionDePedidos.RecursoAjeno, "ECO-NO-ENCONTRADO", cancelacion).ConfigureAwait(false);
        return NoEncontrado();
    }

    /// <summary>
    /// Quién puede ver los documentos de un pedido (<c>ecommerce-comprobantes</c> CPB-12): su cuenta titular, la administración central y el encargado si <b>todo</b> el pedido es recojo en su sucursal. Cualquier otro —también sin sesión— recibe el mismo
    /// «no encontrado» que ante un pedido inexistente, con un evento por cada intento.
    /// </summary>
    public async Task<(SolicitanteDePedidos? Solicitante, ErrorDeAplicacion? Error)> ComprobarAccesoALosDocumentos(Pedido? pedido, CancellationToken cancelacion)
    {
        var actor = actores.Actual;
        if (actor is { Tipo: TipoDeActor.Usuario, UsuarioId: { } usuario, Rol: { } rol })
        {
            var solicitante = new SolicitanteDePedidos(rol, usuario, actor.SucursalId);
            if (pedido is not null && await PuedeVerLosDocumentos(pedido, solicitante, cancelacion).ConfigureAwait(false))
            {
                return (solicitante, null);
            }

            var deUnRolConAcceso = solicitante.EsAdministracion || solicitante.EsCliente || solicitante.EsEncargado;
            await Denegar(deUnRolConAcceso ? MotivosDeDenegacionDePedidos.RecursoAjeno : MotivosDeDenegacionDePedidos.FueraDeRol, "ECO-NO-ENCONTRADO", cancelacion).ConfigureAwait(false);
            return (null, NoEncontrado());
        }

        await Denegar(actor is null or { Tipo: TipoDeActor.Anonimo } ? MotivosDeDenegacionDePedidos.SinSesion : MotivosDeDenegacionDePedidos.FueraDeRol, "ECO-NO-ENCONTRADO", cancelacion).ConfigureAwait(false);
        return (null, NoEncontrado());
    }

    /// <summary>
    /// Las líneas del pedido que quien pide puede ver y operar: todas, salvo al encargado de sucursal, que solo ve las impresas que atiende su sucursal en un pedido de recojo (PED-08, PED-42, PED-43). Una sucursal que no se puede resolver no es suya.
    /// </summary>
    public async Task<IReadOnlyList<LineaDePedido>> LineasDelAlcance(Pedido pedido, SolicitanteDePedidos solicitante, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(solicitante);
        if (!solicitante.EsEncargado)
        {
            return pedido.Lineas;
        }

        if (pedido.Tipo != TipoDeEntregaDelPedido.Recojo)
        {
            return [];
        }

        var esSuya = new Dictionary<string, bool>(StringComparer.Ordinal);
        var lineas = new List<LineaDePedido>();
        foreach (var linea in pedido.Lineas)
        {
            if (pedido.SucursalDeLaLinea(linea) is not { } codigo)
            {
                continue;
            }

            if (!esSuya.TryGetValue(codigo, out var suya))
            {
                suya = await sucursales.IdentificadorDe(codigo, cancelacion).ConfigureAwait(false) is { } id && solicitante.SucursalId == id;
                esSuya[codigo] = suya;
            }

            if (suya)
            {
                lineas.Add(linea);
            }
        }

        return lineas;
    }

    /// <summary>
    /// El paso 3: cada <c>lineaId</c> debe ser del pedido y, para el encargado, de su sucursal (PED-42); uno ajeno (o repetido) rechaza la operación entera con el mismo «no encontrado» y su evento.
    /// </summary>
    public async Task<ErrorDeAplicacion?> ComprobarLineas(Pedido pedido, SolicitanteDePedidos solicitante, IReadOnlyCollection<Guid> lineaIds, CancellationToken cancelacion)
    {
        var suyas = (await LineasDelAlcance(pedido, solicitante, cancelacion).ConfigureAwait(false)).Select(l => l.Id).ToHashSet();
        if (lineaIds.Count > 0 && lineaIds.Distinct().Count() == lineaIds.Count && lineaIds.All(suyas.Contains))
        {
            return null;
        }

        await Denegar(MotivosDeDenegacionDePedidos.RecursoAjeno, "ECO-NO-ENCONTRADO", cancelacion).ConfigureAwait(false);
        return NoEncontrado();
    }

    /// <summary>La regla de los documentos sin registrar nada: para decidir qué pinta una pantalla que la persona ya ve (<c>ecommerce-comprobantes</c> CPB-12).</summary>
    public async Task<bool> PuedeVerLosDocumentos(Pedido pedido, SolicitanteDePedidos solicitante, CancellationToken cancelacion) =>
        solicitante.EsAdministracion
        || (solicitante.EsCliente && pedido.CuentaId == solicitante.UsuarioId)
        || (solicitante.EsEncargado && pedido.SucursalQueRecogeTodo() is { } codigo
            && await sucursales.IdentificadorDe(codigo, cancelacion).ConfigureAwait(false) is { } id && solicitante.SucursalId == id);

    private async Task<bool> EsDelAlcance(Pedido pedido, SolicitanteDePedidos solicitante, CancellationToken cancelacion)
    {
        if (solicitante.EsCliente)
        {
            return pedido.CuentaId == solicitante.UsuarioId;
        }

        if (solicitante.EsAdministracion)
        {
            return true;
        }

        if (solicitante.EsLogistica)
        {
            return pedido.Tipo == TipoDeEntregaDelPedido.Domicilio;
        }

        return solicitante.EsEncargado && (await LineasDelAlcance(pedido, solicitante, cancelacion).ConfigureAwait(false)).Count > 0;
    }

    private static bool RolPermitido(OperacionDePedidos operacion, string rol) => operacion switch
    {
        OperacionDePedidos.PedidosDelCliente => rol == RolesDePedidos.Cliente,
        OperacionDePedidos.GestionDeRecojo => rol == RolesDePedidos.EncargadoDeSucursal,
        OperacionDePedidos.GestionDeDespacho => rol is RolesDePedidos.PersonalDeLogistica or RolesDePedidos.AdministradorCentral,
        OperacionDePedidos.Administracion => rol == RolesDePedidos.AdministradorCentral,
        OperacionDePedidos.PanelesDeSucursal => rol is RolesDePedidos.EncargadoDeSucursal or RolesDePedidos.AdministradorCentral,
        OperacionDePedidos.Indicadores => rol is RolesDePedidos.EncargadoDeSucursal or RolesDePedidos.AdministradorCentral,
        _ => false,
    };

    private Task Denegar(string motivo, string codigoDeError, CancellationToken cancelacion) =>
        denegaciones.Registrar(new DenegacionDeAcceso(motivo, ruta: null) { CodigoDeError = codigoDeError }, cancelacion);
}
