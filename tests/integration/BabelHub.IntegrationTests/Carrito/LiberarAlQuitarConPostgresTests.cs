using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Carrito.Interno;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Carrito;

/// <summary>
/// Lo que sale del carrito se libera al instante, sobre PostgreSQL real y el Inventario simulado fiel a los contratos (CAR-62 a CAR-66, D24; AC-CAR-53 a AC-CAR-58): quitar un libro libera solo su línea, quitar el último libera toda la reserva, lo que
/// falla lo reintenta el trabajo, abrir el checkout intenta lo pendiente, el primer «Ir al pago» con la reserva ya no vigente reserva con un pedido nuevo, y quitar contra pasar al pago nunca deja stock reservado de un libro que ya no está.
/// </summary>
[Collection(ColeccionPostgresDelCarrito.Nombre)]
public sealed class LiberarAlQuitarConPostgresTests(PostgresDelCarritoFixture bd) : IAsyncLifetime
{
    private EntornoDelCarritoConPostgres _e = null!;

    public async Task InitializeAsync() => _e = await EntornoDelCarritoConPostgres.Crear(bd);

    public async Task DisposeAsync() => await _e.DisposeAsync();

    private Guid Impreso(int stock = 10, decimal precio = 40m)
    {
        var edicion = _e.Catalogo.Poner(FormatoDeEdicion.Impresa, precio);
        _e.Inventario.FijarStock(edicion, stock);
        _e.Inventario.FijarFuente(edicion, "sede-central", false, null);
        _e.Disponibilidad.Vendible(edicion, stock);
        return edicion;
    }

    /// <summary>Un cliente con dos libros (2 y 3 unidades de 40) y el pago iniciado: la reserva cubre los dos.</summary>
    private async Task<(Guid Cuenta, Guid A, Guid B)> EnPagoConDos()
    {
        var (a, b, cuenta) = (Impreso(), Impreso(), EntornoDelCarritoConPostgres.NuevaCuenta());
        Assert.True((await _e.Agregar(cuenta, a, 2)).EsExito);
        Assert.True((await _e.Agregar(cuenta, b, 3)).EsExito);
        await _e.PrepararCheckout(cuenta);
        var pago = await _e.Pagar(cuenta, 200m);
        Assert.True(pago.EsExito, pago.Error?.Clave);
        Assert.Equal((2, 3), (_e.Inventario.Reservado(a), _e.Inventario.Reservado(b)));
        return (cuenta, a, b);
    }

    private async Task<Resultado<ResultadoDeCarrito>> Quitar(Guid cuenta, Guid edicion) => await QuitarLinea(cuenta, await _e.LineaDe(cuenta, edicion));

    private Task<Resultado<ResultadoDeCarrito>> QuitarLinea(Guid cuenta, Guid linea) =>
        _e.Como(cuenta, sp => sp.GetRequiredService<ICarritoDelCliente>().EliminarLinea(new EliminarLineaEntrada(linea)));

    private Task<string?> Estado(Guid cuenta) => bd.Consultar<string>($"SELECT estado FROM carrito.checkouts WHERE cuenta_id = '{cuenta}' ORDER BY creado_en DESC LIMIT 1");

    private Task<long> LineasDelCheckout(Guid cuenta) =>
        bd.Consultar<long>($"SELECT count(*) FROM carrito.lineas_del_checkout l JOIN carrito.checkouts c ON c.id = l.checkout_id WHERE c.cuenta_id = '{cuenta}' AND c.estado IN ('en_edicion', 'en_pago')");

    private Task<Resultado<ResumenDeLiberaciones>> CorrerElTrabajo() =>
        _e.ComoSistema(sp => new LiberarLineasQuitadas(sp.GetRequiredService<ServiciosDelCheckout>()).Ejecutar(new LiberarLineasQuitadasEntrada()));

    [Fact]
    [Trait("Criterio", "AC-CAR-53")]
    public async Task Quitar_un_libro_con_el_pago_iniciado_libera_su_stock_al_instante_y_conserva_la_reserva_del_otro()
    {
        var (cuenta, a, b) = await EnPagoConDos();

        var quitado = await Quitar(cuenta, b);

        Assert.True(quitado.EsExito, quitado.Error?.Clave);
        Assert.Equal((2, 0), (_e.Inventario.Reservado(a), _e.Inventario.Reservado(b)));
        Assert.Equal("en_edicion", await Estado(cuenta));
        Assert.NotNull(await bd.Consultar<Guid?>($"SELECT pedido_id FROM carrito.checkouts WHERE cuenta_id = '{cuenta}'"));
        Assert.Equal(1L, await LineasDelCheckout(cuenta));
        Assert.Equal(0, (await CorrerElTrabajo()).Valor.Encontradas);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-54")]
    public async Task Con_el_Inventario_sin_responder_la_edicion_se_guarda_y_el_trabajo_libera_cuando_vuelve()
    {
        var (cuenta, a, b) = await EnPagoConDos();
        _e.InventarioDeLasPruebas.RespuestaDeLiberarLineas = () => ResultadoDeLiberar.NoSePudo;

        var quitado = await Quitar(cuenta, b);
        var sinInventario = await CorrerElTrabajo();

        Assert.True(quitado.EsExito, quitado.Error?.Clave);
        Assert.Equal(3, _e.Inventario.Reservado(b));
        Assert.Equal((1, 0, 1), (sinInventario.Valor.Encontradas, sinInventario.Valor.Liberadas, sinInventario.Valor.SinRespuesta));

        _e.InventarioDeLasPruebas.RespuestaDeLiberarLineas = null;
        var conInventario = await CorrerElTrabajo();
        var repetido = await CorrerElTrabajo();

        Assert.Equal((1, 1), (conInventario.Valor.Encontradas, conInventario.Valor.Liberadas));
        Assert.Equal(0, repetido.Valor.Encontradas);
        Assert.Equal((2, 0), (_e.Inventario.Reservado(a), _e.Inventario.Reservado(b)));
        Assert.Equal(1L, await LineasDelCheckout(cuenta));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-54")]
    public async Task Abrir_el_checkout_intenta_primero_la_liberacion_pendiente_antes_de_sincronizar_las_lineas()
    {
        var (cuenta, _, b) = await EnPagoConDos();
        _e.InventarioDeLasPruebas.RespuestaDeLiberarLineas = () => ResultadoDeLiberar.NoSePudo;
        await Quitar(cuenta, b);
        Assert.Equal(3, _e.Inventario.Reservado(b));
        _e.InventarioDeLasPruebas.RespuestaDeLiberarLineas = null;

        var inicio = await _e.Como(cuenta, sp => sp.GetRequiredService<ICheckoutDelCliente>().Iniciar(new IniciarCheckoutEntrada()));

        Assert.True(inicio.EsExito, inicio.Error?.Clave);
        Assert.Equal(0, _e.Inventario.Reservado(b));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-54")]
    public async Task Ir_al_pago_con_el_total_anterior_intenta_la_liberacion_pendiente_antes_de_sincronizar_las_lineas()
    {
        var (cuenta, a, b) = await EnPagoConDos();
        _e.InventarioDeLasPruebas.RespuestaDeLiberarLineas = () => ResultadoDeLiberar.NoSePudo;
        await Quitar(cuenta, b);
        Assert.Equal(3, _e.Inventario.Reservado(b));
        _e.InventarioDeLasPruebas.RespuestaDeLiberarLineas = null;

        var conElTotalAnterior = await _e.Pagar(cuenta, 200m);

        Assert.False(conElTotalAnterior.EsExito);
        Assert.Equal((2, 0), (_e.Inventario.Reservado(a), _e.Inventario.Reservado(b)));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-56")]
    public async Task Quitar_el_ultimo_libro_cancela_la_intencion_libera_toda_la_reserva_y_el_siguiente_pago_crea_una_nueva()
    {
        var (cuenta, a, b) = (EntornoDelCarritoConPostgres.NuevaCuenta(), Impreso(), Impreso());
        await _e.Agregar(cuenta, a, 2);
        await _e.PrepararCheckout(cuenta);
        var primero = await _e.Pagar(cuenta, 80m);
        var pedido = primero.Valor.PedidoId!.Value;

        var quitado = await Quitar(cuenta, a);

        Assert.True(quitado.EsExito, quitado.Error?.Clave);
        Assert.Equal(0, _e.Inventario.Reservado(a));
        Assert.Equal(1, _e.Pagos.Cancelaciones);
        Assert.Equal("en_edicion", await Estado(cuenta));
        Assert.Null(await bd.Consultar<Guid?>($"SELECT pedido_id FROM carrito.checkouts WHERE cuenta_id = '{cuenta}'"));
        Assert.Equal(pedido, await bd.Consultar<Guid?>($"SELECT pedido_descartado FROM carrito.checkouts WHERE cuenta_id = '{cuenta}'"));
        Assert.Equal(0L, await bd.Consultar<long>("SELECT count(*) FROM carrito.checkouts WHERE reserva_a_liberar_desde IS NOT NULL"));

        await _e.Agregar(cuenta, b, 1);
        await _e.PrepararCheckout(cuenta);
        var segundo = await _e.Pagar(cuenta, 40m);

        Assert.True(segundo.EsExito, segundo.Error?.Clave);
        Assert.NotEqual(pedido, segundo.Valor.PedidoId);
        Assert.Equal((0, 1), (_e.Inventario.Reservado(a), _e.Inventario.Reservado(b)));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-56")]
    public async Task Si_no_se_puede_auditar_el_vaciado_la_operacion_se_revierte_y_el_trabajo_la_repite()
    {
        var (a, cuenta) = (Impreso(), EntornoDelCarritoConPostgres.NuevaCuenta());
        await _e.Agregar(cuenta, a, 2);
        await _e.PrepararCheckout(cuenta);
        var pago = await _e.Pagar(cuenta, 80m);
        var pedido = pago.Valor.PedidoId!.Value;
        _e.Auditoria.Caida = true;

        var quitado = await Quitar(cuenta, a);

        Assert.True(quitado.EsExito, quitado.Error?.Clave);
        Assert.Equal(pedido, await bd.Consultar<Guid?>($"SELECT pedido_id FROM carrito.checkouts WHERE cuenta_id = '{cuenta}'"));
        Assert.Equal(2, _e.Inventario.Reservado(a));
        Assert.DoesNotContain("terminado:vaciado", _e.Auditoria.Eventos);

        _e.Auditoria.Caida = false;
        var trabajo = await CorrerElTrabajo();

        Assert.Equal((1, 1), (trabajo.Valor.Encontradas, trabajo.Valor.Liberadas));
        Assert.Null(await bd.Consultar<Guid?>($"SELECT pedido_id FROM carrito.checkouts WHERE cuenta_id = '{cuenta}'"));
        Assert.Equal(0, _e.Inventario.Reservado(a));
        Assert.Contains("terminado:vaciado", _e.Auditoria.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-56")]
    public async Task Quitar_el_libro_reservado_tras_volver_al_checkout_con_otro_agregado_libera_todo_y_descarta_el_pedido()
    {
        var (a, c, cuenta) = (Impreso(), Impreso(), EntornoDelCarritoConPostgres.NuevaCuenta());
        await _e.Agregar(cuenta, a, 2);
        await _e.PrepararCheckout(cuenta);
        var pago = await _e.Pagar(cuenta, 80m);
        var pedido = pago.Valor.PedidoId!.Value;
        await _e.Agregar(cuenta, c, 1);
        // La persona vuelve al checkout: las líneas se sincronizan y el libro agregado entra, sin estar reservado.
        var inicio = await _e.Como(cuenta, sp => sp.GetRequiredService<ICheckoutDelCliente>().Iniciar(new IniciarCheckoutEntrada()));
        Assert.True(inicio.EsExito, inicio.Error?.Clave);

        var quitado = await Quitar(cuenta, a);

        Assert.True(quitado.EsExito, quitado.Error?.Clave);
        Assert.Equal((0, 0), (_e.Inventario.Reservado(a), _e.Inventario.Reservado(c)));
        Assert.Equal(1, _e.Pagos.Cancelaciones);
        Assert.Null(await bd.Consultar<Guid?>($"SELECT pedido_id FROM carrito.checkouts WHERE cuenta_id = '{cuenta}'"));
        Assert.Equal(pedido, await bd.Consultar<Guid?>($"SELECT pedido_descartado FROM carrito.checkouts WHERE cuenta_id = '{cuenta}'"));
        Assert.Contains("terminado:vaciado", _e.Auditoria.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-57")]
    public async Task Con_el_pedido_ya_confirmado_en_el_Inventario_no_se_libera_ni_se_reintenta_y_se_avisa()
    {
        var (cuenta, a, b) = await EnPagoConDos();
        var pedido = (await bd.Consultar<Guid?>($"SELECT pedido_id FROM carrito.checkouts WHERE cuenta_id = '{cuenta}'"))!.Value;
        _e.Inventario.Confirmar(pedido);

        var quitado = await Quitar(cuenta, b);
        var trabajo = await CorrerElTrabajo();

        Assert.True(quitado.EsExito, quitado.Error?.Clave);
        Assert.Equal((2, 3), (_e.Inventario.Reservado(a), _e.Inventario.Reservado(b)));
        Assert.Equal(0, trabajo.Valor.Encontradas);
        Assert.Contains(_e.Alertas.Publicadas, t => t == TipoDeAlertaDelCarrito.LiberacionDeUnPedidoConfirmado);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-55")]
    public async Task El_primer_Ir_al_pago_con_la_reserva_ya_vencida_de_la_edicion_reserva_con_un_pedido_nuevo()
    {
        var (a, cuenta) = (Impreso(), EntornoDelCarritoConPostgres.NuevaCuenta());
        await _e.Agregar(cuenta, a, 2);
        await _e.PrepararCheckout(cuenta);
        var primero = await _e.Pagar(cuenta, 80m);
        var vencido = primero.Valor.PedidoId!.Value;
        var linea = await _e.LineaDe(cuenta, a);
        await _e.Como(cuenta, sp => sp.GetRequiredService<ICarritoDelCliente>().ModificarLinea(new ModificarLineaEntrada(linea, 3)));
        _e.Reloj.Adelantar(TimeSpan.FromMinutes(16));
        await _e.PrepararCheckout(cuenta);

        var segundo = await _e.Pagar(cuenta, 120m);

        Assert.True(segundo.EsExito, segundo.Error?.Clave);
        Assert.NotEqual(vencido, segundo.Valor.PedidoId);
        Assert.Equal("en_pago", await Estado(cuenta));
        Assert.Equal(3, _e.Inventario.Reservado(a));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-60")]
    public async Task Quitar_el_mismo_libro_a_la_vez_libera_una_sola_vez_sin_errores_ni_bloqueos()
    {
        var (cuenta, a, b) = await EnPagoConDos();

        // La línea se busca una vez antes: buscándola en cada intento, el que llegaba tarde ya no la encontraba y la prueba caía antes de eliminar nada.
        var linea = await _e.LineaDe(cuenta, b);

        var resultados = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => QuitarLinea(cuenta, linea))));

        Assert.Contains(resultados, r => r.EsExito);
        Assert.Equal((2, 0), (_e.Inventario.Reservado(a), _e.Inventario.Reservado(b)));
        Assert.Equal(1L, await LineasDelCheckout(cuenta));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-61")]
    public async Task Quitar_contra_pasar_al_pago_nunca_deja_reservado_un_libro_que_ya_no_esta_en_el_carrito()
    {
        for (var i = 0; i < 15; i++)
        {
            var (a, b, cuenta) = (Impreso(), Impreso(), EntornoDelCarritoConPostgres.NuevaCuenta());
            await _e.Agregar(cuenta, a, 2);
            await _e.Agregar(cuenta, b, 3);
            await _e.PrepararCheckout(cuenta);
            var pago = await _e.Pagar(cuenta, 200m);
            Assert.True(pago.EsExito, pago.Error?.Clave);

            var tarea = Task.WhenAll(Task.Run(() => Quitar(cuenta, b)), Task.Run(() => _e.Pagar(cuenta, 200m)));
            Assert.True(await Task.WhenAny(tarea, Task.Delay(TimeSpan.FromSeconds(60))) == tarea, "Quitar y pagar a la vez no deben bloquearse.");
            await tarea;
            await CorrerElTrabajo();

            var carrito = await _e.Como(cuenta, sp => sp.GetRequiredService<ICarritoDelCliente>().Obtener(new SolicitudSobreElCarrito()));
            var sigueB = carrito.Valor.Carrito.Lineas.Any(l => l.EdicionId == b);
            Assert.True(sigueB || _e.Inventario.Reservado(b) == 0, $"Iteración {i}: el libro B ya no está en el carrito pero sigue reservado.");
        }
    }
}
