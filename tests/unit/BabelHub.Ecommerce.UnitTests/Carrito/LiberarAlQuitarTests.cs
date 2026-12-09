using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Carrito.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Carrito;
using CarritoDeDominio = BabelHub.Ecommerce.Domain.Carrito.Carrito;

namespace BabelHub.Ecommerce.UnitTests.Carrito;

/// <summary>
/// Lo que sale del carrito se libera al instante (CAR-62 a CAR-65, D24; AC-CAR-53 a AC-CAR-55): quitar una línea impresa con la compra en curso pide al Inventario liberar solo esa línea, quitar la última impresa libera toda la
/// reserva (cancelando antes la intención), una falla del Inventario no rompe la edición y la reintenta un trabajo, un pedido confirmado nunca se libera, y pasar al pago con la reserva de la edición ya vencida usa un pedido nuevo.
/// </summary>
public sealed class LiberarAlQuitarTests
{
    private static readonly DateTimeOffset Inicio = EntornoDelCarrito.Inicio;

    /// <summary>Un checkout <c>en_pago</c> con la reserva vigente de los libros dados (cada uno con su línea del carrito, de la que sale la línea del checkout).</summary>
    private static (EntornoDelCarrito Entorno, Checkout Checkout, CarritoDeDominio Carrito, Guid[] Libros) EnPago(int impresos = 2, bool conDigital = false, bool confirmar = true, EntornoDelCarrito? entorno = null, Guid? cuentaId = null)
    {
        var e = entorno ?? EntornoDelCarrito.DeCliente();
        var cuenta = cuentaId ?? e.Actor.Actual!.UsuarioId!.Value;
        var carrito = CarritoDeDominio.Crear(Guid.NewGuid(), PropietarioDelCarrito.DeCuenta(cuenta), Inicio);
        var libros = new List<Guid>();
        var lineas = new List<LineaParaCheckout>();
        for (var i = 0; i < impresos; i++)
        {
            var libro = e.Impreso(10, titulo: $"Libro {i + 1}");
            carrito.Agregar(libro, false, 2, Inicio);
            libros.Add(libro);
            lineas.Add(new LineaParaCheckout(libro, false, $"Libro {i + 1}", "9780000000019", 2, 50m, libro, Sucursal.Principal));
        }

        if (conDigital)
        {
            var digital = e.Digital();
            carrito.Agregar(digital, true, 1, Inicio);
            libros.Add(digital);
            lineas.Add(new LineaParaCheckout(digital, true, "Digital", "9780000000026", 1, 20m, digital));
        }

        e.Carritos.Sembrar(carrito);
        var checkout = Checkout.Iniciar(Guid.NewGuid(), cuenta, carrito.Id, lineas, Guid.NewGuid, Inicio);
        checkout.Aceptar(TextoLegal.Terminos, "t-1", Inicio);
        checkout.Aceptar(TextoLegal.Privacidad, "p-1", Inicio);
        if (conDigital)
        {
            checkout.Aceptar(TextoLegal.ReembolsoDigital, "r-1", Inicio);
        }

        checkout.ElegirRecojo(Inicio);
        Assert.Equal(EfectoDeTransicion.Aplicada, checkout.PrepararPasoAlPago(Guid.NewGuid(), CostoDeEnvio.Cero, s => s, s => s, carrito, Inicio).Efecto);
        if (confirmar)
        {
            Assert.Equal(EfectoDeTransicion.Aplicada, checkout.ConfirmarEnPago(checkout.PedidoId!.Value, checkout.GeneracionDeReserva, checkout.HuellaDeInstantanea!, Inicio.AddMinutes(15), carrito).Efecto);
        }

        e.Checkouts.Sembrar(checkout);
        return (e, checkout, carrito, [.. libros]);
    }

    private static EliminarLinea Quitar(EntornoDelCarrito e) => new(e.Servicios(), new LiberadorDeLineasQuitadas(e.ServiciosDelCheckout()));

    private static Task<Resultado<ResultadoDeCarrito>> Quitar(EntornoDelCarrito e, Guid libro) =>
        Quitar(e).Ejecutar(new EliminarLineaEntrada(e.LineaDe(libro)));

    private static Guid LineaDelCheckout(Checkout checkout, Guid libro) => checkout.Lineas.Single(l => l.EdicionId == libro).LineaId;

    // ---------- AC-CAR-53: se libera lo que sale ----------

    [Fact]
    [Trait("Criterio", "AC-CAR-53")]
    public async Task Quitar_un_libro_de_dos_con_el_pago_iniciado_libera_solo_esa_linea_y_conserva_la_reserva_del_otro()
    {
        var (e, checkout, carrito, libros) = EnPago();
        var pedido = checkout.PedidoId!.Value;
        var quitada = LineaDelCheckout(checkout, libros[1]);

        var resultado = await Quitar(e, libros[1]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        var llamada = Assert.Single(e.Inventario.LiberacionesDeLineas);
        Assert.Equal(pedido, llamada.PedidoId);
        Assert.Equal([quitada], llamada.LineaIds);
        Assert.Empty(e.Inventario.Liberaciones);
        Assert.Empty(e.Inventario.Reservas);
        Assert.Equal(2, e.Pagos.Reaperturas); // la de la edición (D21) y el sondeo de Pagos antes de liberar
        Assert.Equal(0, e.Pagos.Cancelaciones);
        Assert.Equal(0, e.Pagos.Creaciones);
        Assert.Equal(EstadoDelCheckout.EnEdicion, checkout.Estado);
        Assert.Equal(pedido, checkout.PedidoId);
        Assert.Equal(Inicio.AddMinutes(15), checkout.ReservaExpiraEn);
        Assert.Null(checkout.ReservaALiberarDesde);
        Assert.Equal([libros[0]], checkout.Lineas.Select(l => l.EdicionId));
        Assert.Equal([libros[0]], carrito.Lineas.Select(l => l.EdicionId));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-56")]
    public async Task Quitar_la_ultima_linea_impresa_cancela_la_intencion_y_libera_toda_la_reserva_descartando_el_pedido()
    {
        var (e, checkout, carrito, libros) = EnPago(impresos: 1);
        var pedido = checkout.PedidoId!.Value;
        var generacion = checkout.GeneracionDeReserva;

        var resultado = await Quitar(e, libros[0]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Equal(1, e.Pagos.Cancelaciones);
        Assert.Equal(1, e.Pagos.Reaperturas); // solo la de la edición (D21)
        Assert.Equal((pedido, "checkout-cancelado"), Assert.Single(e.Inventario.Liberaciones));
        Assert.Empty(e.Inventario.LiberacionesDeLineas);
        Assert.Equal(EstadoDelCheckout.EnEdicion, checkout.Estado);
        Assert.Null(checkout.PedidoId);
        Assert.Equal(pedido, checkout.PedidoDescartado);
        Assert.Equal(generacion + 1, checkout.GeneracionDeReserva);
        Assert.Contains("vaciado", e.Auditoria.Terminados);
        Assert.Null(checkout.ReservaALiberarDesde);
        Assert.Null(checkout.PedidoALiberar);
        Assert.Empty(carrito.Lineas);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-56")]
    public async Task Si_no_se_puede_auditar_el_vaciado_la_edicion_se_guarda_y_no_se_libera_nada()
    {
        var (e, checkout, carrito, libros) = EnPago(impresos: 1);
        checkout.Editar(carrito, Inicio.AddMinutes(1));
        e.Auditoria.Caida = true;

        var resultado = await Quitar(e, libros[0]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Empty(e.Inventario.Liberaciones);
        Assert.DoesNotContain("vaciado", e.Auditoria.Terminados);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-63")]
    public async Task Al_quitar_el_ultimo_libro_con_el_Inventario_sin_responder_la_liberacion_total_queda_anotada_y_se_reintenta()
    {
        var (e, checkout, _, libros) = EnPago(impresos: 1);
        var pedido = checkout.PedidoId!.Value;
        e.Inventario.AlLiberar = ResultadoDeLiberar.NoSePudo;

        var resultado = await Quitar(e, libros[0]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Equal(EstadoDelCheckout.EnEdicion, checkout.Estado);
        Assert.Null(checkout.PedidoId);
        Assert.Equal(pedido, checkout.PedidoDescartado);
        Assert.Equal(pedido, checkout.PedidoALiberar);
        Assert.NotNull(checkout.ReservaALiberarDesde);

        e.Inventario.AlLiberar = ResultadoDeLiberar.Liberada;
        e.Actor.Establecer(ActorActual.DelSistema());
        var trabajo = await new LiberarReservasPendientes(e.ServiciosDelCheckout()).Ejecutar(new LiberarReservasPendientesEntrada());

        Assert.Equal(1, trabajo.Valor.Liberadas);
        Assert.Null(checkout.PedidoALiberar);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-56")]
    public async Task Quitar_la_ultima_impresa_deja_el_digital_y_libera_toda_la_reserva()
    {
        var (e, checkout, carrito, libros) = EnPago(impresos: 1, conDigital: true);
        var pedido = checkout.PedidoId!.Value;

        var resultado = await Quitar(e, libros[0]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Equal((pedido, "checkout-cancelado"), Assert.Single(e.Inventario.Liberaciones));
        Assert.Null(checkout.PedidoId);
        Assert.Equal(libros[1], carrito.Lineas.Single().EdicionId);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-56")]
    public async Task Quitar_la_ultima_impresa_con_el_checkout_ya_en_edicion_cancela_la_intencion_y_libera_toda_la_reserva()
    {
        var (e, checkout, carrito, libros) = EnPago(impresos: 1);
        var pedido = checkout.PedidoId!.Value;
        checkout.Editar(carrito, Inicio.AddMinutes(1));

        var resultado = await Quitar(e, libros[0]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Equal(1, e.Pagos.Cancelaciones);
        Assert.Equal(0, e.Pagos.Reaperturas);
        Assert.Equal((pedido, "checkout-cancelado"), Assert.Single(e.Inventario.Liberaciones));
        Assert.Null(checkout.PedidoId);
        Assert.Equal(pedido, checkout.PedidoDescartado);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-53")]
    public async Task Quitar_con_el_checkout_ya_en_edicion_libera_la_linea_tras_el_sondeo_de_Pagos()
    {
        var (e, checkout, carrito, libros) = EnPago();
        checkout.Editar(carrito, Inicio.AddMinutes(1));
        var quitada = LineaDelCheckout(checkout, libros[0]);

        var resultado = await Quitar(e, libros[0]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Equal([quitada], Assert.Single(e.Inventario.LiberacionesDeLineas).LineaIds);
        Assert.Equal((1, 0), (e.Pagos.Reaperturas, e.Pagos.Cancelaciones));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-56")]
    public async Task Quitar_el_unico_libro_reservado_con_otro_agregado_despues_libera_toda_la_reserva()
    {
        var (e, checkout, carrito, libros) = EnPago(impresos: 1);
        var pedido = checkout.PedidoId!.Value;
        checkout.Editar(carrito, Inicio.AddMinutes(1));
        var otro = e.Impreso(10, titulo: "Agregado después");
        carrito.Agregar(otro, false, 1, Inicio.AddMinutes(2));

        var resultado = await Quitar(e, libros[0]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Equal((pedido, "checkout-cancelado"), Assert.Single(e.Inventario.Liberaciones));
        Assert.Empty(e.Inventario.LiberacionesDeLineas);
        Assert.Null(checkout.PedidoId);
        Assert.Equal(otro, carrito.Lineas.Single().EdicionId);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-56")]
    public async Task Si_tras_liberar_no_queda_nada_reservado_se_cancela_y_se_descarta_aunque_el_checkout_tenga_otro_libro()
    {
        var (e, checkout, carrito, libros) = EnPago(impresos: 1);
        var pedido = checkout.PedidoId!.Value;
        checkout.Editar(carrito, Inicio.AddMinutes(1));
        var otro = e.Impreso(10, titulo: "Agregado después");
        carrito.Agregar(otro, false, 1, Inicio.AddMinutes(2));
        // El checkout se sincroniza al volver a él: el libro agregado entra sin estar reservado.
        checkout.SincronizarLineas(
            [new LineaParaCheckout(libros[0], false, "Libro 1", "9780000000019", 2, 50m, libros[0], Sucursal.Principal), new LineaParaCheckout(otro, false, "Agregado después", "9780000000033", 1, 50m, otro, Sucursal.Principal)],
            Guid.NewGuid,
            Inicio.AddMinutes(3));
        e.Inventario.AlLiberarLineas = ResultadoDeLiberar.LiberadaSinPendientes;

        var resultado = await Quitar(e, libros[0]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Equal(1, e.Pagos.Cancelaciones);
        Assert.Null(checkout.PedidoId);
        Assert.Equal(pedido, checkout.PedidoDescartado);
        Assert.Contains("vaciado", e.Auditoria.Terminados);
        Assert.Equal((pedido, "checkout-cancelado"), Assert.Single(e.Inventario.Liberaciones));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-62")]
    public async Task Una_liberacion_tardia_no_toca_la_linea_que_el_cliente_volvio_a_agregar()
    {
        var (e, checkout, carrito, libros) = EnPago();
        var quitada = LineaDelCheckout(checkout, libros[1]);
        e.Inventario.AlLiberarLineas = ResultadoDeLiberar.NoSePudo;
        await Quitar(e, libros[1]);
        carrito.Agregar(Guid.NewGuid(), libros[1], false, Sucursal.Principal, 2, Inicio.AddMinutes(1));

        e.Inventario.AlLiberarLineas = ResultadoDeLiberar.Liberada;
        await new LiberadorDeLineasQuitadas(e.ServiciosDelCheckout()).Procesar(checkout.CuentaId);

        Assert.Equal([quitada], e.Inventario.LiberacionesDeLineas.Last().LineaIds);
        Assert.DoesNotContain(checkout.Lineas, l => l.LineaId == quitada);
        Assert.Equal(2, carrito.Lineas.Count);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-53")]
    public async Task Quitar_una_digital_o_sin_checkout_no_llama_al_Inventario()
    {
        var (e, _, _, libros) = EnPago(impresos: 1, conDigital: true);
        await Quitar(e, libros[1]);

        var sinCheckout = EntornoDelCarrito.DeCliente();
        var libro = sinCheckout.Impreso(5);
        await new AgregarLinea(sinCheckout.Servicios()).Ejecutar(new AgregarLineaEntrada(libro, 1, CodigoDeSucursal: Sucursal.Principal));
        await Quitar(sinCheckout, libro);

        Assert.Empty(e.Inventario.LiberacionesDeLineas);
        Assert.Empty(e.Inventario.Liberaciones);
        Assert.Empty(sinCheckout.Inventario.LiberacionesDeLineas);
        Assert.Empty(sinCheckout.Inventario.Liberaciones);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-53")]
    public async Task Repetir_el_proceso_no_vuelve_a_llamar_al_Inventario_porque_la_linea_ya_salio_del_checkout()
    {
        var (e, checkout, _, libros) = EnPago();
        await Quitar(e, libros[1]);

        await new LiberadorDeLineasQuitadas(e.ServiciosDelCheckout()).Procesar(checkout.CuentaId);
        await new LiberadorDeLineasQuitadas(e.ServiciosDelCheckout()).Procesar(checkout.CuentaId);

        Assert.Single(e.Inventario.LiberacionesDeLineas);
    }

    // ---------- AC-CAR-54: fallas y pedidos confirmados ----------

    [Fact]
    [Trait("Criterio", "AC-CAR-54")]
    public async Task Con_el_Inventario_sin_responder_la_edicion_se_guarda_y_el_trabajo_reintenta_hasta_liberar()
    {
        var (e, checkout, carrito, libros) = EnPago();
        var quitada = LineaDelCheckout(checkout, libros[1]);
        e.Inventario.AlLiberarLineas = ResultadoDeLiberar.NoSePudo;

        var resultado = await Quitar(e, libros[1]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Equal([libros[0]], carrito.Lineas.Select(l => l.EdicionId));
        Assert.Contains(checkout.Lineas, l => l.LineaId == quitada);
        Assert.Equal(checkout.CuentaId, Assert.Single(await e.Checkouts.CuentasConLineasPorLiberar(Inicio, 10)));

        e.Inventario.AlLiberarLineas = ResultadoDeLiberar.Liberada;
        e.Actor.Establecer(ActorActual.DelSistema());
        var resumen = await new LiberarLineasQuitadas(e.ServiciosDelCheckout()).Ejecutar(new LiberarLineasQuitadasEntrada());

        Assert.True(resumen.EsExito, resumen.Error?.Clave);
        Assert.Equal(1, resumen.Valor.Encontradas);
        Assert.Equal(1, resumen.Valor.Liberadas);
        Assert.DoesNotContain(checkout.Lineas, l => l.LineaId == quitada);
        Assert.Empty(await e.Checkouts.CuentasConLineasPorLiberar(Inicio, 10));
        Assert.Equal(2, e.Inventario.LiberacionesDeLineas.Count);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-54")]
    public async Task Si_el_Inventario_lanza_una_excepcion_la_edicion_igual_se_guarda()
    {
        var (e, _, carrito, libros) = EnPago();
        e.Inventario.AlLiberarLineas = ResultadoDeLiberar.NoSePudo;
        e.Inventario.LanzarAlLiberarLineas = true;

        var resultado = await Quitar(e, libros[1]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Equal([libros[0]], carrito.Lineas.Select(l => l.EdicionId));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-57")]
    public async Task Un_pedido_ya_confirmado_no_se_libera_no_se_reintenta_y_se_avisa_al_equipo_tecnico()
    {
        var (e, checkout, _, libros) = EnPago();
        var quitada = LineaDelCheckout(checkout, libros[1]);
        e.Inventario.AlLiberarLineas = ResultadoDeLiberar.PedidoConfirmado;

        var resultado = await Quitar(e, libros[1]);
        await new LiberadorDeLineasQuitadas(e.ServiciosDelCheckout()).Procesar(checkout.CuentaId);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Single(e.Inventario.LiberacionesDeLineas);
        Assert.DoesNotContain(checkout.Lineas, l => l.LineaId == quitada);
        Assert.Contains(e.Alertas.Publicadas, a => a.Tipo == TipoDeAlertaDelCarrito.LiberacionDeUnPedidoConfirmado);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-59")]
    public async Task Con_el_checkout_en_edicion_y_un_cobro_vivo_la_edicion_se_guarda_pero_no_se_libera_nada()
    {
        var (e, checkout, carrito, libros) = EnPago();
        checkout.Editar(carrito, Inicio.AddMinutes(1));
        e.Pagos.AlReabrir = ResultadoDeReabrirIntencion.NoCancelable;

        var resultado = await Quitar(e, libros[1]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Empty(e.Inventario.LiberacionesDeLineas);
        Assert.Equal(checkout.CuentaId, Assert.Single(await e.Checkouts.CuentasConLineasPorLiberar(Inicio, 10)));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-59")]
    public async Task Al_quitar_el_ultimo_libro_reservado_si_Pagos_no_puede_cancelar_la_intencion_no_se_libera_ni_se_descarta_el_pedido()
    {
        var (e, checkout, carrito, libros) = EnPago(impresos: 1);
        var pedido = checkout.PedidoId!.Value;
        checkout.Editar(carrito, Inicio.AddMinutes(1));
        e.Pagos.AlCancelar = ResultadoDeCancelarIntencion.NoCancelable;

        var resultado = await Quitar(e, libros[0]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Empty(e.Inventario.Liberaciones);
        Assert.Equal(pedido, checkout.PedidoId);
        Assert.Equal(checkout.CuentaId, Assert.Single(await e.Checkouts.CuentasConLineasPorLiberar(Inicio, 10)));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-59")]
    public async Task Con_el_checkout_en_edicion_y_Pagos_sin_responder_la_edicion_se_guarda_pero_no_se_libera_nada()
    {
        var (e, checkout, carrito, libros) = EnPago(impresos: 1);
        checkout.Editar(carrito, Inicio.AddMinutes(1));
        e.Pagos.NoResponde = true;

        var resultado = await Quitar(e, libros[0]);

        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        Assert.Empty(e.Inventario.Liberaciones);
        Assert.Empty(e.Inventario.LiberacionesDeLineas);
        Assert.Equal(EstadoDelCheckout.EnEdicion, checkout.Estado);
        Assert.NotNull(checkout.PedidoId);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-58")]
    public async Task Con_un_cobro_vivo_Pagos_no_reabre_y_no_se_quita_ni_se_libera_nada()
    {
        var (e, checkout, carrito, libros) = EnPago(impresos: 1);
        e.Pagos.AlReabrir = ResultadoDeReabrirIntencion.NoCancelable;

        var resultado = await Quitar(e, libros[0]);

        Assert.Equal(ClavesDelCarrito.PagoPendiente, resultado.Error!.Clave);
        Assert.Equal(EstadoDelCheckout.EnPago, checkout.Estado);
        Assert.Single(carrito.Lineas);
        Assert.Empty(e.Inventario.Liberaciones);
        Assert.Empty(e.Inventario.LiberacionesDeLineas);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-58")]
    public async Task Con_el_pago_pendiente_de_confirmacion_no_se_puede_quitar_y_no_se_libera_nada()
    {
        var (e, checkout, carrito, libros) = EnPago();
        checkout.PagoPendiente(checkout.PedidoId!.Value, Inicio.AddMinutes(30), Inicio.AddMinutes(15), Inicio);

        var resultado = await Quitar(e, libros[1]);

        Assert.Equal(ClavesDelCarrito.PagoPendiente, resultado.Error!.Clave);
        Assert.Equal(2, carrito.Lineas.Count);
        Assert.Empty(e.Inventario.LiberacionesDeLineas);
        Assert.Empty(e.Inventario.Liberaciones);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-58")]
    public async Task Con_el_checkout_reservando_la_edicion_se_bloquea_con_en_curso_y_no_se_libera_nada()
    {
        var (e, checkout, carrito, libros) = EnPago(confirmar: false);
        Assert.Equal(EstadoDelCheckout.Reservando, checkout.Estado);

        var resultado = await Quitar(e, libros[1]);

        Assert.Equal(ClavesDelCarrito.EnCurso, resultado.Error!.Clave);
        Assert.Equal(2, carrito.Lineas.Count);
        Assert.Empty(e.Inventario.LiberacionesDeLineas);
        Assert.Empty(e.Inventario.Liberaciones);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-54")]
    public async Task El_trabajo_corta_el_lote_tras_tres_fallos_seguidos_y_un_fallo_suelto_no_frena_a_las_demas()
    {
        var e = EntornoDelCarrito.DeCliente();
        var cuentas = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToList();
        foreach (var cuenta in cuentas)
        {
            var (_, checkout, carrito, libros) = EnPago(entorno: e, cuentaId: cuenta);
            checkout.Editar(carrito, Inicio.AddMinutes(1));
            carrito.Eliminar(libros[1], Inicio.AddMinutes(1));
        }

        e.Actor.Establecer(ActorActual.DelSistema());
        e.Inventario.AlLiberarLineas = ResultadoDeLiberar.NoSePudo;
        var conCaida = await new LiberarLineasQuitadas(e.ServiciosDelCheckout()).Ejecutar(new LiberarLineasQuitadasEntrada());

        Assert.Equal(5, conCaida.Valor.Encontradas);
        Assert.Equal(LiberarLineasQuitadas.FallosSeguidosParaCortar, conCaida.Valor.SinRespuesta);
        Assert.Equal(LiberarLineasQuitadas.FallosSeguidosParaCortar, e.Inventario.LiberacionesDeLineas.Count);

        e.Inventario.LiberacionesDeLineas.Clear();
        e.Inventario.AlLiberarLineas = ResultadoDeLiberar.Liberada;
        var recuperado = await new LiberarLineasQuitadas(e.ServiciosDelCheckout()).Ejecutar(new LiberarLineasQuitadasEntrada());

        Assert.Equal((5, 5, 0), (recuperado.Valor.Encontradas, recuperado.Valor.Liberadas, recuperado.Valor.SinRespuesta));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-58")]
    public async Task Si_Pagos_no_responde_con_el_checkout_en_pago_se_falla_cerrado_sin_liberar()
    {
        var (e, checkout, carrito, libros) = EnPago(impresos: 1);
        e.Pagos.NoResponde = true;

        var resultado = await Quitar(e, libros[0]);

        Assert.Equal(CategoriaDeError.NoDisponible, resultado.Error!.Categoria);
        Assert.Equal(EstadoDelCheckout.EnPago, checkout.Estado);
        Assert.Single(carrito.Lineas);
        Assert.Empty(e.Inventario.Liberaciones);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-54")]
    public async Task El_trabajo_solo_lo_corre_el_sistema()
    {
        var (e, _, _, _) = EnPago();

        var resultado = await new LiberarLineasQuitadas(e.ServiciosDelCheckout()).Ejecutar(new LiberarLineasQuitadasEntrada());

        Assert.False(resultado.EsExito);
        Assert.Empty(e.Inventario.LiberacionesDeLineas);
    }

    // ---------- Dominio ----------

    [Fact]
    [Trait("Criterio", "AC-CAR-53")]
    public void Las_lineas_que_salieron_del_carrito_son_las_impresas_del_checkout_que_el_carrito_ya_no_tiene_solo_con_la_reserva_vigente()
    {
        var (_, checkout, carrito, libros) = EnPago(conDigital: true);
        checkout.Editar(carrito, Inicio.AddMinutes(1));
        carrito.Eliminar(libros[1], Inicio.AddMinutes(1));
        carrito.Eliminar(libros[2], Inicio.AddMinutes(1));

        var salieron = checkout.LineasQueSalieronDelCarrito(carrito, Inicio.AddMinutes(2));

        Assert.Equal([LineaDelCheckout(checkout, libros[1])], salieron);
        Assert.Empty(checkout.LineasQueSalieronDelCarrito(carrito, Inicio.AddMinutes(15)));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-53")]
    public void Con_el_checkout_en_pago_o_sin_pedido_no_hay_lineas_por_liberar()
    {
        var (_, checkout, carrito, libros) = EnPago();
        carrito.Eliminar(libros[1], Inicio);

        Assert.Empty(checkout.LineasQueSalieronDelCarrito(carrito, Inicio));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-53")]
    public void Quitar_lineas_liberadas_es_condicional_al_pedido_y_nunca_deja_el_checkout_sin_lineas()
    {
        var (_, checkout, carrito, libros) = EnPago();
        checkout.Editar(carrito, Inicio.AddMinutes(1));
        var primera = LineaDelCheckout(checkout, libros[0]);
        var segunda = LineaDelCheckout(checkout, libros[1]);

        Assert.False(checkout.QuitarLineasLiberadas(Guid.NewGuid(), [primera]));
        Assert.True(checkout.QuitarLineasLiberadas(checkout.PedidoId!.Value, [primera]));
        Assert.False(checkout.QuitarLineasLiberadas(checkout.PedidoId!.Value, [segunda]));
        Assert.Equal([segunda], checkout.Lineas.Select(l => l.LineaId));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-56")]
    public void El_aborto_desde_en_edicion_descarta_el_pedido_y_anota_la_liberacion_completa()
    {
        var (_, checkout, carrito, _) = EnPago();
        var pedido = checkout.PedidoId!.Value;
        checkout.Editar(carrito, Inicio.AddMinutes(1));

        var otro = checkout.AbortarPasoAlPago(EstadoDelCheckout.EnEdicion, pedido, checkout.GeneracionDeReserva + 5, carrito, Inicio.AddMinutes(2));
        var aborto = checkout.AbortarPasoAlPago(EstadoDelCheckout.EnEdicion, pedido, checkout.GeneracionDeReserva, carrito, Inicio.AddMinutes(2));

        Assert.Equal(EfectoDeTransicion.NoAplica, otro.Efecto);
        Assert.Equal(EfectoDeTransicion.Aplicada, aborto.Efecto);
        Assert.Null(checkout.PedidoId);
        Assert.Equal(pedido, checkout.PedidoDescartado);
        Assert.Equal(pedido, checkout.PedidoALiberar);
        Assert.NotNull(checkout.ReservaALiberarDesde);
    }
}
