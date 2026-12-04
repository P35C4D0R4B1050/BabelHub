using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;
using ContactoDeEntregaPublico = BabelHub.Ecommerce.Application.Pedidos.ContactoDeEntrega;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>
/// Las consultas de pedidos por rol (T12; PED-04, PED-07, PED-08, PED-14, PED-26, PED-40, PED-41): el listado del cliente, el de recojo del encargado, el de domicilio de logística y el de la administración, y el detalle de cada uno, con el orden fijo de plan §4 (rol → límite → pedido y alcance). <b>Los listados
/// nunca llevan contacto</b>; el detalle lo lleva solo para el titular, logística y la administración central, y para el personal la lectura se <b>audita y falla cerrada</b>: si no se puede auditar o se agotó el presupuesto de lecturas, se oculta solo el contacto y el resto del detalle se muestra (D09). El encargado
/// recibe un tipo sin contacto. Un pedido ajeno o inexistente es el mismo «no encontrado» con su evento (PED-41).
/// </summary>
internal sealed class ConsultasDePedidos(
    AutorizadorDePedidos autorizador,
    ControlesDeGestionDePedidos controles,
    IRepositorioDePedidos pedidos,
    IReembolsos reembolsos,
    IAuditoriaDeContacto auditoriaDeContacto,
    IClienteDelInventario? inventario = null)
{
    // ---------- Listados ----------

    public Task<Resultado<PaginaDePedidos>> ListarDelCliente(FiltroDePedidos filtro, CancellationToken cancelacion) =>
        Listar(OperacionDePedidos.PedidosDelCliente, filtro, s => new CriterioDeListado(s.UsuarioId, null, false, null, 1, 1), codigoDeSucursal: null, cancelacion);

    public Task<Resultado<PaginaDePedidos>> ListarDeRecojo(string codigoDeSucursal, FiltroDePedidos filtro, CancellationToken cancelacion) =>
        Listar(OperacionDePedidos.GestionDeRecojo, filtro, _ => new CriterioDeListado(null, codigoDeSucursal?.Trim(), false, null, 1, 1), codigoDeSucursal ?? string.Empty, cancelacion);

    public Task<Resultado<PaginaDePedidos>> ListarADomicilio(FiltroDePedidos filtro, CancellationToken cancelacion) =>
        Listar(OperacionDePedidos.GestionDeDespacho, filtro, _ => new CriterioDeListado(null, null, true, null, 1, 1), codigoDeSucursal: null, cancelacion);

    public Task<Resultado<PaginaDePedidos>> ListarDeLaAdministracion(FiltroDePedidos filtro, CancellationToken cancelacion) =>
        Listar(OperacionDePedidos.Administracion, filtro, _ => new CriterioDeListado(null, null, false, null, 1, 1), codigoDeSucursal: null, cancelacion);

    private async Task<Resultado<PaginaDePedidos>> Listar(OperacionDePedidos operacion, FiltroDePedidos filtro, Func<SolicitanteDePedidos, CriterioDeListado> alcance, string? codigoDeSucursal, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var quien = await autorizador.ExigirRol(operacion, cancelacion).ConfigureAwait(false);
        if (!quien.EsExito)
        {
            return Resultado<PaginaDePedidos>.Fallo(quien.Error!);
        }

        if (codigoDeSucursal is not null && await autorizador.ExigirSucursalDeLaRuta(quien.Valor, codigoDeSucursal, cancelacion).ConfigureAwait(false) is { } fueraDeSucursal)
        {
            return Resultado<PaginaDePedidos>.Fallo(fueraDeSucursal);
        }

        // Una sucursal en el filtro vale solo en las listas que buscan por sucursal; en las demás, nombrar otra es forzar el alcance (BUS-24).
        var porSucursal = operacion is OperacionDePedidos.GestionDeDespacho or OperacionDePedidos.Administracion;
        var sucursalPedida = string.IsNullOrWhiteSpace(filtro.CodigoDeSucursal) ? null : filtro.CodigoDeSucursal.Trim();
        if (sucursalPedida is not null && !porSucursal)
        {
            var forzada = operacion == OperacionDePedidos.GestionDeRecojo
                ? await autorizador.ExigirSucursalDeLaRuta(quien.Valor, sucursalPedida, cancelacion).ConfigureAwait(false)
                : await autorizador.ProhibirElFiltroDeSucursal(cancelacion).ConfigureAwait(false);
            if (forzada is not null)
            {
                return Resultado<PaginaDePedidos>.Fallo(forzada);
            }

            sucursalPedida = null;
        }

        if (await controles.LimiteDeConsultas(quien.Valor, cancelacion).ConfigureAwait(false) is { } limite)
        {
            return Resultado<PaginaDePedidos>.Fallo(limite);
        }

        var busqueda = await LeerLaBusqueda(filtro, sucursalPedida, porSucursal, cancelacion).ConfigureAwait(false);
        if (!busqueda.EsExito)
        {
            return Resultado<PaginaDePedidos>.Fallo(busqueda.Error!);
        }

        var pagina = Math.Clamp(filtro.Pagina, 1, FiltroDePedidos.PaginaMaxima);
        var tamano = Math.Clamp(filtro.Tamano, 1, FiltroDePedidos.TamanoMaximo);
        var criterio = alcance(quien.Valor) with
        {
            Estado = filtro.Estado is { } e ? ProyeccionesDePedidos.AEstadoDeDominio(e) : null,
            Pagina = pagina,
            Tamano = tamano,
            Busqueda = busqueda.Valor,
            CodigoDeSucursalFiltrada = sucursalPedida,
        };
        var resultado = await pedidos.Listar(criterio, cancelacion).ConfigureAwait(false);
        var filas = resultado.Pedidos.Select(p => criterio.CodigoDeSucursalDelEncargado is { } suya
            ? ProyeccionesDePedidos.ResumenDeLaSucursal(p, suya, [.. p.Lineas.Where(l => p.SucursalDeLaLinea(l) == suya)])
            : ProyeccionesDePedidos.Resumen(p));
        return Resultado<PaginaDePedidos>.Exito(new PaginaDePedidos([.. filas], pagina, tamano, resultado.Total));
    }

    /// <summary>
    /// El texto y los filtros leídos (BUS-15), antes de leer los pedidos. Las listas que buscan por sucursal necesitan la lista pública: sin ella no se busca (BUS-17), porque un resultado sin las sucursales parecería completo.
    /// </summary>
    private async Task<Resultado<BusquedaDePedidos?>> LeerLaBusqueda(FiltroDePedidos filtro, string? sucursalPedida, bool porSucursal, CancellationToken cancelacion)
    {
        if (filtro.Estado is { } estado && !Enum.IsDefined(estado))
        {
            return Rechazo(RechazosDeBusqueda.Campo("estado", ConstructorDeValidacion.FormatoInvalido));
        }

        var lectura = TextoBuscado.Leer(filtro.Texto);
        if (lectura.DemasiadoLargo)
        {
            return Rechazo(RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoLargo));
        }

        var texto = lectura.Texto;
        IReadOnlyList<SucursalPublica> red = [];
        if (porSucursal && (texto is not null || sucursalPedida is not null))
        {
            var lista = inventario is null ? null : await inventario.ListarSucursales(cancelacion).ConfigureAwait(false);
            if (lista is not { Exitosa: true })
            {
                return Rechazo(RechazosDeBusqueda.ServicioNoDisponible());
            }

            red = lista.Valor;
        }

        if (sucursalPedida is not null && red.All(s => s.Codigo != sucursalPedida))
        {
            return Rechazo(RechazosDeBusqueda.Campo("sucursal", ConstructorDeValidacion.FormatoInvalido));
        }

        return Resultado<BusquedaDePedidos?>.Exito(texto is null
            ? null
            : new BusquedaDePedidos(
                texto.Valor,
                texto.Comparable.Length > 0 ? texto.Valor : null,
                texto.Isbn.Length > 0 ? texto.Isbn : null,
                porSucursal ? [.. red.Where(s => texto.SeEncuentraEn(s.Nombre)).Select(s => s.Codigo)] : null));

        static Resultado<BusquedaDePedidos?> Rechazo(ErrorDeAplicacion error) => Resultado<BusquedaDePedidos?>.Fallo(error);
    }

    // ---------- Detalles ----------

    public async Task<Resultado<DetalleDelPedidoDelCliente>> ObtenerParaElCliente(Guid pedidoId, CancellationToken cancelacion)
    {
        var (pedido, error) = await Cargar(OperacionDePedidos.PedidosDelCliente, pedidoId, codigoDeSucursal: null, cancelacion).ConfigureAwait(false);
        if (pedido is null)
        {
            return Resultado<DetalleDelPedidoDelCliente>.Fallo(error!);
        }

        var plan = pedido.PlanearCancelacionDelCliente();
        var alternativa = plan.Rechazo switch
        {
            RechazoDeAnulacion.IncluyeDigital => AlternativaDeCancelacion.PoliticaDeReembolsoDigital,
            RechazoDeAnulacion.ImpresoYaEnCamino => AlternativaDeCancelacion.Devolucion,
            _ => AlternativaDeCancelacion.Ninguna,
        };
        return Resultado<DetalleDelPedidoDelCliente>.Exito(new DetalleDelPedidoDelCliente(
            ProyeccionesDePedidos.Resumen(pedido),
            pedido.CostoDeEnvio,
            pedido.RegionDeEntrega,
            ProyeccionesDePedidos.Lineas(pedido, pedido.Lineas),
            ProyeccionesDePedidos.Contacto(pedido),
            plan.EsValido,
            alternativa,
            await ReembolsoPendiente(pedido, cancelacion).ConfigureAwait(false)));
    }

    /// <summary>El detalle para el encargado (PED-08): solo las líneas de su sucursal, con el estado y el importe derivados de ellas y sin el envío.</summary>
    public async Task<Resultado<DetalleDelPedidoDeSucursal>> ObtenerParaLaSucursal(string codigoDeSucursal, Guid pedidoId, CancellationToken cancelacion)
    {
        var (pedido, error, solicitante) = await CargarConSolicitante(OperacionDePedidos.GestionDeRecojo, pedidoId, codigoDeSucursal ?? string.Empty, cancelacion).ConfigureAwait(false);
        if (pedido is null)
        {
            return Resultado<DetalleDelPedidoDeSucursal>.Fallo(error!);
        }

        var suyas = await autorizador.LineasDelAlcance(pedido, solicitante!, cancelacion).ConfigureAwait(false);
        return Resultado<DetalleDelPedidoDeSucursal>.Exito(new DetalleDelPedidoDeSucursal(
            ProyeccionesDePedidos.ResumenDeLaSucursal(pedido, codigoDeSucursal!.Trim(), suyas),
            ProyeccionesDePedidos.Lineas(pedido, suyas)));
    }

    /// <summary>El detalle de logística o de la administración central: con el contacto auditado, que falla cerrado (D09).</summary>
    public async Task<Resultado<DetalleDelPedidoDePersonal>> ObtenerParaElPersonal(OperacionDePedidos operacion, Guid pedidoId, CancellationToken cancelacion)
    {
        if (operacion is not (OperacionDePedidos.GestionDeDespacho or OperacionDePedidos.Administracion))
        {
            throw new ArgumentOutOfRangeException(nameof(operacion), "El detalle con contacto es solo de logística y la administración central.");
        }

        var (pedido, error, solicitante) = await CargarConSolicitante(operacion, pedidoId, null, cancelacion).ConfigureAwait(false);
        if (pedido is null)
        {
            return Resultado<DetalleDelPedidoDePersonal>.Fallo(error!);
        }

        ContactoDeEntregaPublico? contacto = null;
        var oculto = false;
        if (pedido.Contacto is not null)
        {
            contacto = await LeerElContactoAuditado(pedido, solicitante!, cancelacion).ConfigureAwait(false);
            oculto = contacto is null;
        }

        return Resultado<DetalleDelPedidoDePersonal>.Exito(new DetalleDelPedidoDePersonal(
            ProyeccionesDePedidos.Resumen(pedido),
            pedido.CostoDeEnvio,
            pedido.RegionDeEntrega,
            ProyeccionesDePedidos.Lineas(pedido, pedido.Lineas),
            contacto,
            oculto,
            await ReembolsoPendiente(pedido, cancelacion).ConfigureAwait(false),
            pedido.ContactoEstaAnonimizado,
            pedido.PlanearAnulacionDeLaAdministracion(MotivoDeAnulacion.Otro).EsValido));
    }

    private async Task<ContactoDeEntregaPublico?> LeerElContactoAuditado(Pedido pedido, SolicitanteDePedidos solicitante, CancellationToken cancelacion)
    {
        if (!await controles.PuedeLeerElContacto(solicitante, cancelacion).ConfigureAwait(false))
        {
            return null;
        }

        try
        {
            await auditoriaDeContacto.ContactoConsultado(pedido.Id, solicitante.Rol, cancelacion).ConfigureAwait(false);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            // No se puede auditar: se oculta solo el contacto y el resto del detalle se muestra.
            return null;
        }

        return ProyeccionesDePedidos.Contacto(pedido);
    }

    private async Task<(Pedido? Pedido, ErrorDeAplicacion? Error)> Cargar(OperacionDePedidos operacion, Guid pedidoId, string? codigoDeSucursal, CancellationToken cancelacion)
    {
        var (pedido, error, _) = await CargarConSolicitante(operacion, pedidoId, codigoDeSucursal, cancelacion).ConfigureAwait(false);
        return (pedido, error);
    }

    private async Task<(Pedido? Pedido, ErrorDeAplicacion? Error, SolicitanteDePedidos? Solicitante)> CargarConSolicitante(OperacionDePedidos operacion, Guid pedidoId, string? codigoDeSucursal, CancellationToken cancelacion)
    {
        var quien = await autorizador.ExigirRol(operacion, cancelacion).ConfigureAwait(false);
        if (!quien.EsExito)
        {
            return (null, quien.Error, null);
        }

        if (codigoDeSucursal is not null && await autorizador.ExigirSucursalDeLaRuta(quien.Valor, codigoDeSucursal, cancelacion).ConfigureAwait(false) is { } fueraDeSucursal)
        {
            return (null, fueraDeSucursal, null);
        }

        if (await controles.LimiteDeConsultas(quien.Valor, cancelacion).ConfigureAwait(false) is { } limite)
        {
            return (null, limite, null);
        }

        var pedido = await pedidos.Obtener(pedidoId, conBloqueo: false, cancelacion).ConfigureAwait(false);
        if (await autorizador.ComprobarAlcance(pedido, quien.Valor, cancelacion).ConfigureAwait(false) is { } ajeno)
        {
            return (null, ajeno, null);
        }

        return (pedido, null, quien.Valor);
    }

    /// <summary>El reembolso de una anulación que quedó pendiente (la pasarela falló, PED-24): se consulta solo en un pedido anulado y, si Pagos no responde, simplemente no se muestra.</summary>
    private async Task<ReembolsoPendienteDelPedido?> ReembolsoPendiente(Pedido pedido, CancellationToken cancelacion)
    {
        if (pedido.Estado != EstadoDePedido.Anulado)
        {
            return null;
        }

        foreach (var (origen, clave) in new[] { (OrigenDelReembolso.Anulacion, OrquestadorDeAnulaciones.ClaveDelReembolso(OrigenDeLaAnulacion.Administracion, pedido.Id)), (OrigenDelReembolso.CancelacionDelCliente, OrquestadorDeAnulaciones.ClaveDelReembolso(OrigenDeLaAnulacion.Cliente, pedido.Id)) })
        {
            Resultado<ReembolsoPendienteVista?> respuesta;
            try
            {
                respuesta = await reembolsos.ConsultarPorOrigen(origen, clave, cancelacion).ConfigureAwait(false);
            }
            catch (Exception excepcion) when (excepcion is not OperationCanceledException)
            {
                return null;
            }

            if (respuesta.EsExito && respuesta.Valor is { Estado: EstadoDelReembolso.Pendiente or EstadoDelReembolso.Solicitado } pendiente)
            {
                return new ReembolsoPendienteDelPedido(pendiente.Monto);
            }
        }

        return null;
    }
}

/// <summary>Las proyecciones del Dominio a los DTO públicos: solo presentación, ninguna regla. El contacto solo sale por <see cref="Contacto"/> y los listados nunca lo llaman.</summary>
internal static class ProyeccionesDePedidos
{
    public static EstadoDePedido AEstadoDeDominio(EstadoVisibleDelPedido estado) => Enum.Parse<EstadoDePedido>(estado.ToString());

    public static EstadoVisibleDelPedido AEstadoVisible(EstadoDePedido estado) => Enum.Parse<EstadoVisibleDelPedido>(estado.ToString());

    public static TipoDeEntregaVisible Tipo(TipoDeEntregaDelPedido tipo) => Enum.Parse<TipoDeEntregaVisible>(tipo.ToString());

    public static ResumenDePedido Resumen(Pedido pedido) => new(
        pedido.Id,
        pedido.Numero.Valor,
        pedido.CreadoEn,
        AEstadoVisible(pedido.Estado),
        Tipo(pedido.Tipo),
        pedido.CodigoDeSucursalDeRecojo,
        pedido.Total,
        pedido.Lineas.Count,
        Sucursales(pedido, pedido.Lineas));

    /// <summary>Las sucursales que atienden las líneas pedidas, en el orden en que aparecen; ninguna para las digitales.</summary>
    private static IReadOnlyList<string> Sucursales(Pedido pedido, IReadOnlyList<LineaDePedido> lineas) =>
        [.. lineas.Select(pedido.SucursalDeLaLinea).OfType<string>().Distinct(StringComparer.Ordinal)];

    public static EstadoVisibleDeLaLinea EstadoVisible(LineaDePedido linea) =>
        linea.EsDigital
            ? linea.EstadoDigital == EstadoDeLineaDigital.Disponible ? EstadoVisibleDeLaLinea.DisponibleEnLaBiblioteca : EstadoVisibleDeLaLinea.Anulado
            : Enum.Parse<EstadoVisibleDeLaLinea>(linea.EstadoImpreso!.Value.ToString());

    /// <summary>La fila y la cabecera que ve el encargado (PED-08): el estado, el importe y la cantidad de las líneas de su sucursal, sin envío.</summary>
    public static ResumenDePedido ResumenDeLaSucursal(Pedido pedido, string codigoDeSucursal, IReadOnlyList<LineaDePedido> suyas) => Resumen(pedido) with
    {
        Estado = AEstadoVisible(pedido.EstadoDeLasLineas(suyas)),
        CodigoDeSucursalDeRecojo = codigoDeSucursal,
        Total = suyas.Sum(l => l.Importe),
        CantidadDeLineas = suyas.Count,
        CodigosDeSucursales = Sucursales(pedido, suyas),
    };

    public static IReadOnlyList<LineaVisibleDelPedido> Lineas(Pedido pedido, IReadOnlyList<LineaDePedido> lineas) => [.. lineas.Select(l => Linea(pedido, l))];

    private static LineaVisibleDelPedido Linea(Pedido pedido, LineaDePedido linea) => new(
        linea.Id,
        linea.Titulo,
        linea.Isbn,
        linea.EsDigital,
        linea.Cantidad,
        linea.PrecioUnitario,
        linea.Importe,
        EstadoVisible(linea),
        linea.CodigoDeFuente,
        TrasladoEnCurso(linea),
        linea.ListoEn,
        linea.EntregadaEn,
        linea.AnuladaEn,
        Operable: !linea.EsDigital && linea.EstadoImpreso is EstadoDeLineaImpresa.Confirmado or EstadoDeLineaImpresa.EnTransito or EstadoDeLineaImpresa.Recibido or EstadoDeLineaImpresa.EnPreparacion or EstadoDeLineaImpresa.ListoParaRecojo,
        CodigoDeSucursal: pedido.SucursalDeLaLinea(linea));

    /// <summary>El traslado mientras la línea lo espera: confirmada o en tránsito, con su fecha estimada («a confirmar» si no hay).</summary>
    private static TrasladoVisible? TrasladoEnCurso(LineaDePedido linea) =>
        linea.RequiereTraslado && linea.EstadoImpreso is EstadoDeLineaImpresa.Confirmado or EstadoDeLineaImpresa.EnTransito
            ? new TrasladoVisible(linea.FechaEstimadaDeLlegada, linea.EstadoImpreso == EstadoDeLineaImpresa.EnTransito)
            : null;

    public static ContactoDeEntregaPublico? Contacto(Pedido pedido) =>
        pedido.Contacto is { } c ? new ContactoDeEntregaPublico(c.Nombre, c.Telefono, c.Direccion, pedido.RegionDeEntrega ?? "-", c.Provincia, c.Distrito, c.CodigoPostal) : null;
}
