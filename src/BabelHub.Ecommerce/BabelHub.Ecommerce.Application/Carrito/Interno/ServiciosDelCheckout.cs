using System.Globalization;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Carrito;
using CarritoDeDominio = BabelHub.Ecommerce.Domain.Carrito.Carrito;
using TextoLegal = BabelHub.Ecommerce.Domain.Carrito.TextoLegal;
using Tipo = BabelHub.Ecommerce.Domain.Carrito.TipoDeEntrega;

namespace BabelHub.Ecommerce.Application.Carrito.Interno;

/// <summary>Lo que se informó de una línea impresa en esta solicitud: dónde está y, si viene por traslado, en cuántos días (<see langword="null"/> es «a confirmar», FUE-13).</summary>
internal sealed record InformacionDeLinea(DisponibilidadDeLineaDeCheckout Disponibilidad, int? PlazoDias, bool PlazoAConfirmar, string? CodigoDeFuente, bool? RequiereTraslado);

/// <summary>Los nombres de las sucursales por código, a domicilio el envío de cada sucursal con las tarifas vigentes y, en edición con impresos, las regiones de despacho.</summary>
internal sealed record DatosDeEnvio(IReadOnlyDictionary<string, string> Nombres, IReadOnlyList<EnvioDeSucursal>? Desglose, IReadOnlyList<string>? Regiones = null);

/// <summary>
/// Lo que comparten los casos de uso del checkout: los del carrito, el Inventario (disponibilidad real, consulta previa, reservar y liberar) y las tarifas de envío por sucursal, más las funciones que arman las
/// líneas del checkout desde el carrito y el Catálogo y la <see cref="VistaDelCheckout"/>. El Inventario se consulta siempre <b>antes</b> de abrir una transacción y sin memoria (CAR-05); sin respuesta no se avanza (CAR-06).
/// </summary>
internal sealed partial class ServiciosDelCheckout(
    ServiciosDelCarrito carrito,
    IInventarioDelCarrito inventario,
    ICostoDeEnvioConfigurado costoDeEnvio,
    IVersionesDeTextosDeCompra textosLegales,
    IConsentimientoDeAvisos consentimiento,
    IMarcaDeCancelacion marcaDeCancelacion,
    ICalculadorDeHuella calculadorDeHuella,
    IAlertasDelCarrito alertas,
    IRepositorioDeTarifasDeEnvio tarifas)
{
    public IAlertasDelCarrito Alertas => alertas;

    public IMarcaDeCancelacion Marca => marcaDeCancelacion;

    /// <summary>La huella de instantánea (D19): un digest <b>con clave</b> y propósito propio, de modo que el teléfono que lleva su texto canónico no se pueda recuperar por fuerza bruta. Se guarda con la versión de la clave.</summary>
    public string HuellaDeLaInstantanea(string textoCanonico) => calculadorDeHuella.DeSujeto(textoCanonico, "instantanea-de-compra").ToString();

    public ICalculadorDeHuella Huellas => calculadorDeHuella;

    public IVersionesDeTextosDeCompra Textos => textosLegales;

    public IConsentimientoDeAvisos Consentimiento => consentimiento;

    public ServiciosDelCarrito Carrito => carrito;

    public IInventarioDelCarrito Inventario => inventario;

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,39}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex FormaDelCodigoDeSucursal();

    public static bool EsCodigoDeSucursalValido(string? codigo) => codigo is not null && FormaDelCodigoDeSucursal().IsMatch(codigo);

    public static ErrorDeAplicacion StockNoValidable() => new(CategoriaDeError.NoDisponible, ClavesDelCarrito.StockNoValidable);

    public static ErrorDeAplicacion CheckoutVacio() => new(CategoriaDeError.ReglaDeNegocio, ClavesDelCarrito.CheckoutVacio);

    /// <summary>Sin stock en una sucursal (CAR-04, CAR-27): el máximo disponible, la sucursal y la edición.</summary>
    public static ErrorDeAplicacion SinStock(int maximo, string? codigoDeSucursal, Guid edicionId) =>
        new(CategoriaDeError.Conflicto, ClavesDelCarrito.SinStock, [new ErrorDeCampo("maximo", maximo.ToString(CultureInfo.InvariantCulture)), new ErrorDeCampo("sucursal", codigoDeSucursal ?? string.Empty), new ErrorDeCampo("edicionId", edicionId.ToString("D"))]);

    // ---------- Las líneas del checkout ----------

    /// <summary>
    /// Las líneas que entran al checkout: las del carrito que no tienen retiro pendiente y cuya edición el Catálogo ofrece (activa y sin motivo de no disponible), con el precio vigente, la línea del carrito de la que salen y, de un
    /// impreso, su sucursal. Una edición que no se conoce no entra (se ve retirada en el carrito).
    /// </summary>
    public static IReadOnlyList<LineaParaCheckout> LineasParaElCheckout(CarritoDeDominio carrito, IReadOnlyDictionary<Guid, EdicionConsultada> ediciones)
    {
        var lineas = new List<LineaParaCheckout>();
        foreach (var linea in carrito.Lineas)
        {
            if (linea.RetiroPendiente || !ediciones.TryGetValue(linea.EdicionId, out var edicion) || edicion.Estado != EstadoDeEdicionConsultado.Activa || edicion.MotivoDeNoDisponible is not null)
            {
                continue;
            }

            lineas.Add(new LineaParaCheckout(linea.EdicionId, linea.EsDigital, edicion.Titulo, edicion.Isbn, linea.Cantidad.Valor, edicion.Precio, linea.LineaId, linea.CodigoDeSucursal));
        }

        return lineas;
    }

    // ---------- Compras anteriores a la venta por sucursal ----------

    /// <summary>El carrito tiene un impreso sin sucursal que aún cuenta (no retirado del catálogo).</summary>
    public static bool TieneImpresosSinSucursal(CarritoDeDominio? delCarrito) => delCarrito?.Lineas.Any(l => l.EsImpresoSinSucursal && !l.RetiroPendiente) == true;

    public static ErrorDeAplicacion LineaSinSucursal() => new(CategoriaDeError.Validacion, ClavesDelCarrito.LineaSinSucursal);

    /// <summary>
    /// Lo que hace con una compra anterior la primera solicitud autenticada que la toca (CAR-45, CAR-50): en edición, con un impreso sin sucursal en el carrito, no avanza; <c>reservando</c> o <c>en_pago</c> se aborta (D21: desde
    /// <c>en_pago</c> solo si Pagos cancela la intención) y su reserva se libera; con el pago pendiente no cambia nada. <see langword="null"/> si no es anterior.
    /// </summary>
    public async Task<ErrorDeAplicacion?> ResolverCompraAnterior(Guid cuenta, Checkout vivo, CarritoDeDominio? delCarrito, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(vivo);
        switch (vivo.Estado)
        {
            case EstadoDelCheckout.EnEdicion:
                return TieneImpresosSinSucursal(delCarrito) ? LineaSinSucursal() : null;
            case EstadoDelCheckout.Reservando or EstadoDelCheckout.EnPago when vivo.TieneImpresosSinSucursal && vivo.PedidoId is { } pedido:
                var desenlace = await new AbortarElPasoAlPago(this)
                    .Ejecutar(new SolicitudDeAborto(cuenta, vivo.Estado, pedido, vivo.GeneracionDeReserva, IntencionCreada: true, "linea-sin-sucursal", null), cancelacion)
                    .ConfigureAwait(false);
                return desenlace switch
                {
                    DesenlaceDelAborto.NoCancelable => new ErrorDeAplicacion(CategoriaDeError.Conflicto, ClavesDelCarrito.PagoPendiente),
                    DesenlaceDelAborto.PagosNoRespondio => new ErrorDeAplicacion(CategoriaDeError.NoDisponible, ClavesDelCarrito.ServicioNoDisponible),
                    _ => LineaSinSucursal(),
                };
            default:
                return null;
        }
    }

    // ---------- El Inventario (siempre fuera de una transacción) ----------

    /// <summary>
    /// La disponibilidad real de los impresos (sin memoria, por lotes de a lo más 50): devuelve lo vendible por edición en la red y en cada sucursal, con las <c>noRegistradas</c> en cero. Sin respuesta, con un límite o con algo inválido, el
    /// error es «no se puede validar el stock» y no se avanza (CAR-06).
    /// </summary>
    public async Task<(ErrorDeAplicacion? Error, IReadOnlyDictionary<Guid, StockDeEdicion> Stock)> DisponibilidadReal(IReadOnlyCollection<Guid> edicionIds, CancellationToken cancelacion)
    {
        var stock = new Dictionary<Guid, StockDeEdicion>();
        foreach (var lote in edicionIds.Distinct().Chunk(50))
        {
            var respuesta = await inventario.ConsultarDisponibilidad(lote, cancelacion).ConfigureAwait(false);
            if (!respuesta.Exitosa)
            {
                return (StockNoValidable(), stock);
            }

            foreach (var e in respuesta.Valor.Ediciones)
            {
                stock[e.EdicionId] = e;
            }

            foreach (var noRegistrada in respuesta.Valor.NoRegistradas)
            {
                stock[noRegistrada] = new StockDeEdicion(noRegistrada, 0, new Dictionary<string, int>());
            }
        }

        return (null, stock);
    }

    /// <summary>
    /// El primer libro cuyas líneas en una sucursal suman más que lo vendible en ella (CAR-04, CAR-05; la edición o la sucursal que no está en la respuesta cuentan como cero), con el máximo. Una línea sin sucursal no se mide aquí.
    /// </summary>
    public static ErrorDeAplicacion? PrimerExcesoDeStock(IEnumerable<LineaParaCheckout> lineas, IReadOnlyDictionary<Guid, StockDeEdicion> stock)
    {
        foreach (var pareja in lineas.Where(l => !l.EsDigital && l.CodigoDeSucursal is not null).GroupBy(l => (l.EdicionId, Sucursal: l.CodigoDeSucursal!)))
        {
            var hay = stock.TryGetValue(pareja.Key.EdicionId, out var e) ? Math.Max(0, e.VendiblePorSucursal.GetValueOrDefault(pareja.Key.Sucursal)) : 0;
            if (pareja.Sum(l => l.Cantidad) > hay)
            {
                return SinStock(hay, pareja.Key.Sucursal, pareja.Key.EdicionId);
            }
        }

        return null;
    }

    /// <summary>La consulta previa de los impresos para una entrega, declarando la sucursal de cada línea (fuente y disponibilidad por línea, sin reservar); sin respuesta no se avanza (CAR-06).</summary>
    public async Task<(ErrorDeAplicacion? Error, IReadOnlyDictionary<Guid, InformacionDeLinea> Informacion, IReadOnlyList<SeleccionDeLinea> Selecciones)> ConsultaPrevia(EntregaParaElInventario entrega, IReadOnlyList<LineaParaElInventario> lineas, CancellationToken cancelacion)
    {
        var informacion = new Dictionary<Guid, InformacionDeLinea>();
        if (lineas.Count == 0)
        {
            return (null, informacion, []);
        }

        var respuesta = await inventario.ConsultarPrevia(entrega, lineas, cancelacion).ConfigureAwait(false);
        if (!respuesta.Exitosa)
        {
            return (StockNoValidable(), informacion, []);
        }

        foreach (var s in respuesta.Valor.Lineas)
        {
            informacion[s.LineaId] = DeSeleccion(s);
        }

        return (null, informacion, respuesta.Valor.Lineas);
    }

    /// <summary>La primera línea que la consulta previa dice que su sucursal no cubre (CAR-05), con lo vendible en ella.</summary>
    public static ErrorDeAplicacion? PrimeraSinStock(IReadOnlyList<LineaParaElInventario> lineas, IReadOnlyList<SeleccionDeLinea> selecciones)
    {
        if (selecciones.FirstOrDefault(s => !s.HayStock) is not { } sin)
        {
            return null;
        }

        var linea = lineas.FirstOrDefault(l => l.LineaId == sin.LineaId);
        return SinStock(sin.DisponibleEnLaSucursal ?? sin.DisponibleEnLaRed, linea?.CodigoDeSucursal, sin.EdicionId);
    }

    // ---------- El envío ----------

    /// <summary>El envío de cada sucursal que atiende alguna línea, con las tarifas vigentes leídas de una sola vez (CAR-09, CAR-23, CAR-47).</summary>
    public async Task<IReadOnlyList<EnvioDeSucursal>> DesgloseDelEnvio(Checkout checkout, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(checkout);
        var sucursales = checkout.SucursalesQueAtienden;
        var propias = sucursales.Count == 0 ? new Dictionary<string, CostoDeEnvio>() : await tarifas.Leer(cancelacion).ConfigureAwait(false);
        return EnvioPorSucursales.Desglose(sucursales, propias, costoDeEnvio.Valor);
    }

    /// <summary>Las regiones a las que se puede despachar: las de las sucursales del Inventario, contra las que <c>ElegirEntrega</c> valida (R05), sin repetir y ordenadas; <see langword="null"/> sin lista.</summary>
    private async Task<IReadOnlyList<string>?> RegionesDeDespacho(CancellationToken cancelacion)
    {
        var lista = await inventario.ListarSucursales(cancelacion).ConfigureAwait(false);
        return lista is null || lista.Sucursales.Count == 0 ? null : [.. lista.Sucursales.Select(s => s.Region).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    /// <summary>Lo que la vista necesita además del checkout: los nombres de sus sucursales, a domicilio y en edición el desglose con las tarifas vigentes y, en edición con impresos, las regiones de despacho. <b>Fuera de una transacción</b>: los nombres y las regiones pueden consultar la lista del Inventario.</summary>
    public async Task<DatosDeEnvio> LeerDatosDeEnvio(Checkout checkout, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(checkout);
        var nombres = checkout.SucursalesQueAtienden.Count > 0 ? await carrito.NombresDeSucursales(cancelacion).ConfigureAwait(false) : new Dictionary<string, string>();
        var desglose = checkout.TipoDeEntrega == Tipo.Domicilio && checkout.Estado == EstadoDelCheckout.EnEdicion ? await DesgloseDelEnvio(checkout, cancelacion).ConfigureAwait(false) : null;
        var regiones = checkout.Estado == EstadoDelCheckout.EnEdicion && !checkout.EsSoloDigital ? await RegionesDeDespacho(cancelacion).ConfigureAwait(false) : null;
        return new DatosDeEnvio(nombres, desglose, regiones);
    }

    /// <summary>La vista del checkout con sus nombres y su desglose leídos ahora (fuera de una transacción).</summary>
    public async Task<VistaDelCheckout> VistaActual(Checkout checkout, CarritoDeDominio? delCarrito, IReadOnlyDictionary<Guid, InformacionDeLinea>? informacion, CancellationToken cancelacion) =>
        Vista(checkout, delCarrito, informacion, await LeerDatosDeEnvio(checkout, cancelacion).ConfigureAwait(false));

    /// <summary>
    /// El estado del checkout frente a una edición de la entrega, el contacto o las aceptaciones: con el pago pendiente se rechaza (CAR-26) y con <c>reservando</c> responde «en curso»; con <c>en_pago</c> la decide la edición
    /// común (<see cref="EdicionConCheckoutVivo"/>, que reabre la intención). Sin error con <c>en_edicion</c> y <c>en_pago</c>.
    /// </summary>
    public static ErrorDeAplicacion? ErrorDeEstado(EstadoDelCheckout estado) => estado switch
    {
        EstadoDelCheckout.PagoPendiente => new ErrorDeAplicacion(CategoriaDeError.Conflicto, ClavesDelCarrito.PagoPendiente),
        EstadoDelCheckout.Reservando => new ErrorDeAplicacion(CategoriaDeError.Conflicto, ClavesDelCarrito.EnCurso),
        _ => null,
    };

    /// <summary>
    /// Lo primero de todo caso de uso del checkout: solo un cliente con sesión y cuenta activa (falla cerrado si Identidad no responde), el límite de revisión, el <c>pedidoId</c> oculto si lo trae (uno ajeno o inexistente es «no
    /// encontrado» uniforme con su evento; el propio ya terminado o descartado, un error amable sin evento) y el checkout vivo de la cuenta leído sin bloqueo (sin checkout, «no encontrado»).
    /// </summary>
    public async Task<Resultado<CheckoutDeQuienPide>> EntrarAlCheckout(Guid? pedidoOculto, CancellationToken cancelacion)
    {
        var entro = await EntrarSinExigirCheckout(pedidoOculto, cancelacion).ConfigureAwait(false);
        if (!entro.EsExito)
        {
            return Resultado<CheckoutDeQuienPide>.Fallo(entro.Error!);
        }

        return entro.Valor.Checkout is { } vivo
            ? Resultado<CheckoutDeQuienPide>.Exito(new CheckoutDeQuienPide(entro.Valor.Cuenta, vivo, entro.Valor.Carrito))
            : Resultado<CheckoutDeQuienPide>.Fallo(carrito.Autorizador.NoEncontrado());
    }

    /// <summary>Igual que <see cref="EntrarAlCheckout"/> pero sin checkout vivo no es un error (volver y reiniciar son idempotentes).</summary>
    public async Task<Resultado<CheckoutOpcionalDeQuienPide>> EntrarSinExigirCheckout(Guid? pedidoOculto, CancellationToken cancelacion)
    {
        var cuenta = await carrito.Autorizador.ExigirCuenta(cancelacion).ConfigureAwait(false);
        if (!cuenta.EsExito)
        {
            return Resultado<CheckoutOpcionalDeQuienPide>.Fallo(cuenta.Error!);
        }

        if (await carrito.ExigirCuentaActiva(cuenta.Valor, cancelacion).ConfigureAwait(false) is { } cuentaRechazada)
        {
            return Resultado<CheckoutOpcionalDeQuienPide>.Fallo(cuentaRechazada);
        }

        if (ServiciosDelCarrito.ErrorDeLimite(await carrito.Limites.RevisarCheckout(cuenta.Valor, cancelacion).ConfigureAwait(false)) is { } limite)
        {
            return Resultado<CheckoutOpcionalDeQuienPide>.Fallo(limite);
        }

        if (pedidoOculto is { } pedido)
        {
            var dueno = await carrito.Checkouts.ObtenerPorPedido(pedido, conBloqueo: false, cancelacion).ConfigureAwait(false);
            var visto = dueno is null ? null : new PedidoVisto(dueno.CuentaId, dueno.EsVivo && dueno.PedidoId == pedido);
            if (await carrito.Autorizador.ComprobarPedidoOculto(pedido, cuenta.Valor, visto, cancelacion).ConfigureAwait(false) is { } rechazo)
            {
                return Resultado<CheckoutOpcionalDeQuienPide>.Fallo(rechazo);
            }
        }

        var vivo = await carrito.Checkouts.ObtenerVivoDeCuenta(cuenta.Valor, conBloqueo: false, cancelacion).ConfigureAwait(false);
        var delCarrito = await carrito.Carritos.ObtenerDeCuenta(cuenta.Valor, conBloqueo: false, cancelacion).ConfigureAwait(false);
        return Resultado<CheckoutOpcionalDeQuienPide>.Exito(new CheckoutOpcionalDeQuienPide(cuenta.Valor, vivo, delCarrito));
    }

    public static InformacionDeLinea DeSeleccion(SeleccionDeLinea s) =>
        !s.HayStock
            ? new InformacionDeLinea(DisponibilidadDeLineaDeCheckout.Agotada, null, false, null, null)
            : new InformacionDeLinea(
                s.RequiereTraslado ? DisponibilidadDeLineaDeCheckout.PorTraslado : DisponibilidadDeLineaDeCheckout.EnSuSucursal,
                s.PlazoEstimadoDias,
                s.RequiereTraslado && s.PlazoEstimadoDias is null,
                s.CodigoDeFuente,
                s.RequiereTraslado);

    // ---------- La vista ----------

    /// <summary>
    /// La vista del checkout. Reservando, en pago o con el pago pendiente se muestran el envío y el desglose congelados (uno anterior sin desglose muestra solo la suma); si no, las tarifas de <paramref name="datos"/> (CAR-09, CAR-23).
    /// </summary>
    public VistaDelCheckout Vista(Checkout checkout, CarritoDeDominio? delCarrito, IReadOnlyDictionary<Guid, InformacionDeLinea>? informacion, DatosDeEnvio datos)
    {
        ArgumentNullException.ThrowIfNull(checkout);
        ArgumentNullException.ThrowIfNull(datos);
        var retiradas = delCarrito?.Lineas.Where(l => l.RetiroPendiente).Select(l => l.EdicionId).ToHashSet() ?? [];
        var lineas = checkout.Lineas.Select(l => new LineaDeRevision(
            l.LineaId,
            l.EdicionId,
            l.Titulo,
            l.EsDigital ? FormatoDeEdicion.Digital : FormatoDeEdicion.Impresa,
            l.Cantidad.Valor,
            l.PrecioUnitario,
            l.Importe,
            DisponibilidadDe(l, informacion),
            PlazoDe(l, informacion),
            PlazoAConfirmarDe(l, informacion),
            retiradas.Contains(l.EdicionId),
            l.CodigoDeSucursal,
            l.CodigoDeSucursal is null ? null : datos.Nombres.GetValueOrDefault(l.CodigoDeSucursal, l.CodigoDeSucursal))).ToList();

        var subtotal = Soles.Redondear(lineas.Where(l => !l.Retirada).Sum(l => l.Importe));
        // Lo congelado solo se muestra y se usa fuera de la edición: allí rigen las tarifas vigentes.
        var congelada = checkout.Estado is EstadoDelCheckout.Reservando or EstadoDelCheckout.EnPago or EstadoDelCheckout.PagoPendiente;
        var porSucursal = congelada ? checkout.EnviosCongelados : datos.Desglose;
        var vigente = EnvioPorSucursales.Suma(datos.Desglose ?? []);
        var envio = checkout.TipoDeEntrega == Tipo.Domicilio ? (congelada ? checkout.EnvioCongelado : null) ?? vigente.Valor : (decimal?)null;
        var totalAPagar = (congelada ? checkout.TotalCongelado : null) ?? checkout.CalcularTotal(datos.Desglose ?? []).Total;
        IReadOnlyList<EnvioDeSucursalDeCompra>? desglose = envio is not null && porSucursal is { Count: > 0 }
            ? [.. porSucursal.Select(e => new EnvioDeSucursalDeCompra(e.CodigoDeSucursal, datos.Nombres.GetValueOrDefault(e.CodigoDeSucursal, e.CodigoDeSucursal), e.Costo.Valor))]
            : null;

        var estado = DeEstado(checkout.Estado);
        var conRetiro = delCarrito is { TieneRetirosPendientes: true };
        var anterior = checkout.TieneImpresosSinSucursal || (checkout.Estado == EstadoDelCheckout.EnEdicion && TieneImpresosSinSucursal(delCarrito));
        Guid? pedido = checkout.Estado == EstadoDelCheckout.PagoPendiente || (checkout.Estado == EstadoDelCheckout.EnPago && !conRetiro && !checkout.TieneImpresosSinSucursal) ? checkout.PedidoId : null;

        return new VistaDelCheckout(
            estado,
            checkout.NumeroDePaso,
            checkout.TotalDePasos,
            lineas,
            checkout.TipoDeEntrega is { } tipo ? DeTipo(tipo) : null,
            checkout.CodigoDeSucursalDeRecojo,
            checkout.RegionDeEntrega,
            subtotal,
            envio,
            totalAPagar,
            checkout.Contacto is { } c ? new ContactoDeCompra(c.Nombre.Valor, c.Telefono.Valor, c.Direccion.Texto, c.Direccion.Region) : null,
            [.. checkout.Aceptaciones.Aceptadas.Select(a => new AceptacionDeCompra(DeTexto(a.Texto), a.Version, a.AceptadoEn))],
            [.. checkout.TextosPorAceptar().Select(DeTexto)],
            checkout.ReservaExpiraEn,
            pedido,
            conRetiro,
            DesgloseDelEnvio: desglose,
            TieneLineasSinSucursal: anterior,
            Comprobante: checkout.Comprobante is { } comprobante ? ComprobantesDelCarrito.AContrato(comprobante) : null,
            RegionesDeDespacho: datos.Regiones);
    }

    private static DisponibilidadDeLineaDeCheckout DisponibilidadDe(LineaDelCheckout l, IReadOnlyDictionary<Guid, InformacionDeLinea>? informacion)
    {
        if (l.EsDigital)
        {
            return DisponibilidadDeLineaDeCheckout.DisponibleAlInstante;
        }

        if (informacion is not null && informacion.TryGetValue(l.LineaId, out var i))
        {
            return i.Disponibilidad;
        }

        return l.RequiereTrasladoInformado is { } traslado
            ? (traslado ? DisponibilidadDeLineaDeCheckout.PorTraslado : DisponibilidadDeLineaDeCheckout.EnSuSucursal)
            : DisponibilidadDeLineaDeCheckout.Disponible;
    }

    private static int? PlazoDe(LineaDelCheckout l, IReadOnlyDictionary<Guid, InformacionDeLinea>? informacion) =>
        informacion is not null && informacion.TryGetValue(l.LineaId, out var i) ? i.PlazoDias : l.PlazoInformadoDias;

    private static bool PlazoAConfirmarDe(LineaDelCheckout l, IReadOnlyDictionary<Guid, InformacionDeLinea>? informacion) =>
        informacion is not null && informacion.TryGetValue(l.LineaId, out var i) ? i.PlazoAConfirmar : l.RequiereTrasladoInformado == true && l.PlazoInformadoDias is null;

    public static EstadoVisibleDelCheckout DeEstado(EstadoDelCheckout estado) => estado switch
    {
        EstadoDelCheckout.EnEdicion => EstadoVisibleDelCheckout.EnEdicion,
        EstadoDelCheckout.Reservando => EstadoVisibleDelCheckout.Reservando,
        EstadoDelCheckout.EnPago => EstadoVisibleDelCheckout.EnPago,
        EstadoDelCheckout.PagoPendiente => EstadoVisibleDelCheckout.PagoPendiente,
        _ => throw new ArgumentOutOfRangeException(nameof(estado), "Un checkout terminado no tiene vista."),
    };

    public static TipoDeEntregaDeCompra DeTipo(Tipo tipo) => tipo switch
    {
        Tipo.Recojo => TipoDeEntregaDeCompra.Recojo,
        Tipo.Domicilio => TipoDeEntregaDeCompra.Domicilio,
        _ => TipoDeEntregaDeCompra.Digital,
    };

    public static string NombreDelTexto(TextoLegal texto) => texto switch
    {
        TextoLegal.Terminos => "terminos",
        TextoLegal.Privacidad => "privacidad",
        _ => "reembolsoDigital",
    };

    public static TextoLegal DeTextoDeCompra(TextoLegalDeCompra texto) => texto switch
    {
        TextoLegalDeCompra.Terminos => TextoLegal.Terminos,
        TextoLegalDeCompra.Privacidad => TextoLegal.Privacidad,
        _ => TextoLegal.ReembolsoDigital,
    };

    public static ConsentimientoDeWhatsAppDeCompra DeOferta(OfertaDeConsentimiento oferta) => oferta.Estado switch
    {
        EstadoDeLaOfertaDeConsentimiento.SeOfrece => new ConsentimientoDeWhatsAppDeCompra(EstadoDelConsentimientoDeCompra.SeOfrece, oferta.HuellaEnmascarada),
        EstadoDeLaOfertaDeConsentimiento.YaConsiente => new ConsentimientoDeWhatsAppDeCompra(EstadoDelConsentimientoDeCompra.YaConsiente),
        _ => new ConsentimientoDeWhatsAppDeCompra(EstadoDelConsentimientoDeCompra.NoSeOfrece),
    };

    public static TextoLegalDeCompra DeTexto(TextoLegal texto) => texto switch
    {
        TextoLegal.Terminos => TextoLegalDeCompra.Terminos,
        TextoLegal.Privacidad => TextoLegalDeCompra.Privacidad,
        _ => TextoLegalDeCompra.ReembolsoDigital,
    };
}
