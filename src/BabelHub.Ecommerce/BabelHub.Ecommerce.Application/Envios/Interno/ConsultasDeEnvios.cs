using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Envios;

namespace BabelHub.Ecommerce.Application.Envios.Interno;

/// <summary>El listado de logística (T09; ENV-08): solo logística y la administración central, por fecha de creación descendente, con el tamaño de página topado en 50 y <b>sin ningún dato de contacto</b>.</summary>
internal sealed class ListarEnvios(AutorizadorDeEnvios autorizador, LimitesDeEnvios limites, IRepositorioDeEnvios envios, IClienteDelInventario? inventario = null) : ICasoDeUso<ListarEnviosEntrada, PaginaDeEnvios>
{
    public const int TamanoMaximo = 50;

    /// <summary>Un tope de página evita el desborde de <c>(página - 1) × tamaño</c> en el repositorio.</summary>
    public const int PaginaMaxima = 100_000;

    public async Task<Resultado<PaginaDeEnvios>> Ejecutar(ListarEnviosEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        if (await autorizador.ExigirLogisticaOAdministracion(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return FallosDeEnvios.Fallo<PaginaDeEnvios>(rechazo);
        }

        if (await limites.Consulta(cancelacion).ConfigureAwait(false) is { } excedido)
        {
            return FallosDeEnvios.Fallo<PaginaDeEnvios>(excedido);
        }

        if (entrada.Estado is { } pedido && !Enum.IsDefined(pedido))
        {
            return FallosDeEnvios.De<PaginaDeEnvios>(CategoriaDeError.Validacion, ClavesDeEnvios.ValidacionFallida);
        }

        var texto = TextoBuscado.Leer(entrada.Texto);
        if (texto.DemasiadoLargo)
        {
            return Resultado<PaginaDeEnvios>.Fallo(RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoLargo));
        }

        var origen = string.IsNullOrWhiteSpace(entrada.CodigoDeSucursalDeOrigen) ? null : entrada.CodigoDeSucursalDeOrigen.Trim();
        CriterioDeEnvios? criterio = null;
        if (texto.Texto is not null || origen is not null)
        {
            // Buscar por sucursal necesita la lista pública: sin ella no se responde un resultado que parecería completo (BUS-17).
            var red = inventario is null ? null : await inventario.ListarSucursales(cancelacion).ConfigureAwait(false);
            if (red is not { Exitosa: true })
            {
                return Resultado<PaginaDeEnvios>.Fallo(RechazosDeBusqueda.ServicioNoDisponible());
            }

            if (origen is not null && red.Valor.All(s => s.Codigo != origen))
            {
                return Resultado<PaginaDeEnvios>.Fallo(RechazosDeBusqueda.Campo("sucursal", ConstructorDeValidacion.FormatoInvalido));
            }

            var buscado = texto.Texto;
            criterio = new CriterioDeEnvios(
                buscado is not null, buscado?.PrefijoDeNumeroCorto, buscado is null ? null : [.. red.Valor.Where(s => buscado.SeEncuentraEn(s.Nombre)).Select(s => s.Codigo)], origen);
        }

        var pagina = Math.Clamp(entrada.Pagina, 1, PaginaMaxima);
        var tamano = Math.Clamp(entrada.Tamano, 1, TamanoMaximo);
        EstadoDeEnvio? estado = entrada.Estado is { } e ? (EstadoDeEnvio)(int)e : null;
        try
        {
            var listado = await envios.Listar(estado, pagina, tamano, criterio, cancelacion).ConfigureAwait(false);
            var filas = listado.Envios
                .Select(x => new ResumenDeEnvio(x.Id, x.PedidoId, x.CodigoDeFuente, MapeoDeEnvios.Estado(x.Estado), x.NumeroDeGuia?.ToString(), x.Operador, x.Lineas.Count, x.CreadoEn, x.GuiaGeneradaEn, x.EnRepartoEn, x.EntregadoEn))
                .ToList();
            return Resultado<PaginaDeEnvios>.Exito(new PaginaDeEnvios(filas, pagina, tamano, listado.Total));
        }
        catch (EnviosNoDisponiblesException)
        {
            return FallosDeEnvios.NoDisponible<PaginaDeEnvios>();
        }
    }
}

/// <summary>Un envío para logística (T09; ENV-08): en el orden rol → envío. Para logística y la administración central un identificador inexistente solo es «no encontrado», sin evento (alcance global).</summary>
internal sealed class ObtenerEnvio(AutorizadorDeEnvios autorizador, LimitesDeEnvios limites, IRepositorioDeEnvios envios) : ICasoDeUso<Guid, DetalleDeEnvio>
{
    public async Task<Resultado<DetalleDeEnvio>> Ejecutar(Guid envioId, CancellationToken cancelacion = default)
    {
        if (await autorizador.ExigirLogisticaOAdministracion(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return FallosDeEnvios.Fallo<DetalleDeEnvio>(rechazo);
        }

        if (await limites.Consulta(cancelacion).ConfigureAwait(false) is { } excedido)
        {
            return FallosDeEnvios.Fallo<DetalleDeEnvio>(excedido);
        }

        try
        {
            var envio = await envios.Obtener(envioId, paraActualizar: false, cancelacion).ConfigureAwait(false);
            return envio is null
                ? FallosDeEnvios.De<DetalleDeEnvio>(CategoriaDeError.NoEncontrado, ClavesDeEnvios.EnvioNoEncontrado)
                : Resultado<DetalleDeEnvio>.Exito(MapeoDeEnvios.Detalle(envio));
        }
        catch (EnviosNoDisponiblesException)
        {
            return FallosDeEnvios.NoDisponible<DetalleDeEnvio>();
        }
    }
}

/// <summary>
/// Los envíos de un pedido a domicilio del titular (T09; ENV-05): estado y guía de cada uno, o ninguno si todavía no se creó (la Web muestra «pendiente de guía»). La propiedad se comprueba con el contrato de lectura
/// de Pedidos; un pedido <b>ajeno o inexistente responde igual</b> (<c>ECO-NO-ENCONTRADO</c>, PED-41) con un acceso denegado por cada intento. Logística y la administración central también pueden consultarlo (alcance
/// global: un pedido inexistente solo es «no encontrado»); cualquier otro rol recibe «prohibido» con un acceso denegado.
/// </summary>
internal sealed class ObtenerEnviosDeUnPedido(IActorActual actores, IDenegacionDeAcceso denegaciones, LimitesDeEnvios limites, IPedidosParaEnvios pedidos, IRepositorioDeEnvios envios) : ICasoDeUso<Guid, EnviosDeMiPedido>
{
    public async Task<Resultado<EnviosDeMiPedido>> Ejecutar(Guid pedidoId, CancellationToken cancelacion = default)
    {
        var actor = actores.Actual is { Tipo: not TipoDeActor.Anonimo } a ? a : null;
        if (actor is null)
        {
            await Denegar(MotivosDeDenegacionDeEnvios.SinSesion, "ECO-NO-AUTENTICADO", cancelacion).ConfigureAwait(false);
            return FallosDeEnvios.De<EnviosDeMiPedido>(CategoriaDeError.NoAutenticado, ClavesDeEnvios.NoAutenticado);
        }

        var esPersonal = RolesDeEnvios.PuedeOperarEnvios(actor);
        var esCliente = actor is { Tipo: TipoDeActor.Usuario, UsuarioId: not null, Rol: RolesDeEnvios.Cliente };
        if (!esPersonal && !esCliente)
        {
            await Denegar(MotivosDeDenegacionDeEnvios.FueraDeRol, "ECO-PROHIBIDO", cancelacion).ConfigureAwait(false);
            return FallosDeEnvios.De<EnviosDeMiPedido>(CategoriaDeError.Prohibido, ClavesDeEnvios.Prohibido);
        }

        if (await limites.Consulta(cancelacion).ConfigureAwait(false) is { } excedido)
        {
            return FallosDeEnvios.Fallo<EnviosDeMiPedido>(excedido);
        }

        var lectura = await pedidos.Obtener(pedidoId, cancelacion).ConfigureAwait(false);
        if (!lectura.EsExito)
        {
            if (lectura.Error!.Categoria != CategoriaDeError.NoEncontrado)
            {
                return FallosDeEnvios.NoDisponible<EnviosDeMiPedido>();
            }

            return await NoEncontrado(esCliente, cancelacion).ConfigureAwait(false);
        }

        // La cuenta opaca del pedido es el identificador del titular. Un pedido ajeno responde como uno inexistente.
        if (esCliente && lectura.Valor.CuentaId != actor.UsuarioId)
        {
            return await NoEncontrado(true, cancelacion).ConfigureAwait(false);
        }

        try
        {
            var delPedido = await envios.ObtenerDelPedido(pedidoId, paraActualizar: false, cancelacion).ConfigureAwait(false);
            var filas = delPedido
                .Select(e => new EnvioDeMiPedido(e.Id, e.CodigoDeFuente, MapeoDeEnvios.Estado(e.Estado), e.NumeroDeGuia?.ToString(), e.Operador, e.EntregadoEn))
                .ToList();
            return Resultado<EnviosDeMiPedido>.Exito(new EnviosDeMiPedido(pedidoId, filas));
        }
        catch (EnviosNoDisponiblesException)
        {
            return FallosDeEnvios.NoDisponible<EnviosDeMiPedido>();
        }
    }

    private async Task<Resultado<EnviosDeMiPedido>> NoEncontrado(bool conDenegacion, CancellationToken cancelacion)
    {
        if (conDenegacion)
        {
            await Denegar(MotivosDeDenegacionDeEnvios.RecursoAjeno, "ECO-NO-ENCONTRADO", cancelacion).ConfigureAwait(false);
        }

        return FallosDeEnvios.De<EnviosDeMiPedido>(CategoriaDeError.NoEncontrado, ClavesDeEnvios.PedidoNoEncontrado);
    }

    private Task Denegar(string motivo, string codigoDeError, CancellationToken cancelacion) =>
        denegaciones.Registrar(new DenegacionDeAcceso(motivo, ruta: null) { CodigoDeError = codigoDeError }, cancelacion);
}

/// <summary>La implementación de <see cref="IEnviosDeLogistica"/> por los casos de uso de Envíos.</summary>
internal sealed class EnviosDeLogisticaDeLaAplicacion(ListarEnvios listar, ObtenerEnvio obtener, SolicitarGuia solicitarGuia, PasarAEnReparto pasarAEnReparto, MarcarEntregado marcarEntregado) : IEnviosDeLogistica
{
    public Task<Resultado<PaginaDeEnvios>> Listar(ListarEnviosEntrada entrada, CancellationToken cancelacion = default) => listar.Ejecutar(entrada, cancelacion);

    public Task<Resultado<DetalleDeEnvio>> Obtener(Guid envioId, CancellationToken cancelacion = default) => obtener.Ejecutar(envioId, cancelacion);

    public Task<Resultado<DetalleDeEnvio>> SolicitarGuia(Guid envioId, CancellationToken cancelacion = default) => solicitarGuia.Ejecutar(envioId, cancelacion);

    public Task<Resultado<DetalleDeEnvio>> PasarAEnReparto(Guid envioId, CancellationToken cancelacion = default) => pasarAEnReparto.Ejecutar(envioId, cancelacion);

    public Task<Resultado<DetalleDeEnvio>> MarcarEntregado(Guid envioId, CancellationToken cancelacion = default) => marcarEntregado.Ejecutar(envioId, cancelacion);
}

/// <summary>La implementación de <see cref="IEnviosDelCliente"/>.</summary>
internal sealed class EnviosDelClienteDeLaAplicacion(ObtenerEnviosDeUnPedido obtener) : IEnviosDelCliente
{
    public Task<Resultado<EnviosDeMiPedido>> ObtenerDeUnPedido(Guid pedidoId, CancellationToken cancelacion = default) => obtener.Ejecutar(pedidoId, cancelacion);
}
