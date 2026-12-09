using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Application.Auditoria;
using BabelHub.Inventario.Application.Reservas;
using Microsoft.Extensions.DependencyInjection;
using static BabelHub.IntegrationTests.Reservas.PilaDeReservas;

namespace BabelHub.IntegrationTests.Reservas;

/// <summary>
/// SEL-48 (AC-SEL-54, AC01) con PostgreSQL real: liberar solo algunas líneas de un pedido con el motivo de checkout cancelado libera las pendientes entre ellas y devuelve sus unidades al vendible, sin tocar las demás ni su expiración, sin contar
/// reservas ni reemplazos, rechaza una línea confirmada y, repetida o concurrente con una reserva ajena de las mismas unidades o con la confirmación del mismo pedido, nunca vende de más ni deja a medias.
/// </summary>
public sealed class LiberarLineasSueltasPostgresTests(PostgresDeReservasFixture bd) : IClassFixture<PostgresDeReservasFixture>, IAsyncLifetime
{
    private static readonly ActorActual Servicio = ActorActual.DeIntegracion("expiracion-de-reservas");

    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(120);

    public Task InitializeAsync() => bd.Limpiar();

    public Task DisposeAsync() => Task.CompletedTask;

    private static Task<Resultado<ReservaDelPedido>> Liberar(PilaDeReservas pila, Guid pedido, params Guid[] lineas) =>
        pila.Ejecutar<LiberarReservasEntrada, ReservaDelPedido>(Servicio, new LiberarReservasEntrada(pedido, MotivoDeLiberacionDeReserva.CheckoutCancelado, lineas));

    private static Task<Resultado<ReservaDelPedido>> Confirmar(PilaDeReservas pila, Guid pedido) =>
        pila.Ejecutar<ConfirmarReservasEntrada, ReservaDelPedido>(Servicio, new ConfirmarReservasEntrada(pedido, Guid.NewGuid().ToString("N")));

    private static async Task Reservar(PilaDeReservas pila, ReservarEntrada entrada)
    {
        var r = await pila.Reservar(Cliente(), entrada);
        Assert.True(r.EsExito, $"{r.Error?.Clave} {string.Join(",", r.Error?.Errores?.Select(e => e.Campo + ":" + e.Clave) ?? [])}");
    }

    /// <summary>Lima con stock de dos libros: el primero (el de la línea que se libera) y otro.</summary>
    private async Task<(Guid Lima, Guid Libro, Guid Otro)> Preparar(int stock)
    {
        var lima = await bd.AgregarFuente("lima", recepcion: true);
        var libro = await bd.AgregarEdicion();
        var otro = await bd.AgregarEdicion();
        await bd.PonerStock(lima, libro, stock, 0);
        await bd.PonerStock(lima, otro, stock, 0);
        return (lima, libro, otro);
    }

    private async Task AfirmarCoherencia(params Guid[] libros)
    {
        foreach (var libro in libros)
        {
            Assert.Equal(await bd.ReservadoDeLaRed(libro), await bd.UnidadesDeLineasActivas(libro));
            Assert.Equal(0L, await bd.Consultar<long>($"SELECT count(*) FROM fuentes.stock WHERE edicion_id = '{libro}' AND (reservado < 0 OR reservado > fisico)"));
        }
    }

    private static async Task<T[]> Simultaneas<T>(IEnumerable<Func<Task<T>>> trabajos)
    {
        var compuerta = new TaskCompletionSource();
        var tareas = trabajos.Select(trabajo => Task.Run(async () =>
        {
            await compuerta.Task;
            return await trabajo();
        })).ToList();

        compuerta.SetResult();
        return await Task.WhenAll(tareas).WaitAsync(Limite);
    }

    [Fact]
    [Trait("Criterio", "AC-SEL-54")]
    [Trait("Criterio", "AC-SEL-58")]
    public async Task Liberar_una_linea_devuelve_sus_unidades_deja_la_otra_pendiente_con_su_expiracion_y_repetir_no_cambia_nada()
    {
        var (lima, libro, otro) = await Preparar(10);
        using var pila = new PilaDeReservas(bd);
        var (primera, segunda) = (Linea(libro, 6), Linea(otro, 4));
        var entrada = ARecojo("lima", [primera, segunda]);
        await Reservar(pila, entrada);
        var expiracion = await bd.Consultar<DateTime?>($"SELECT fecha_expiracion FROM reservas.reservas WHERE pedido_id = '{entrada.PedidoId}'");

        var liberada = await Liberar(pila, entrada.PedidoId, primera.LineaId);
        var repetida = await Liberar(pila, entrada.PedidoId, primera.LineaId);

        Assert.True(liberada.EsExito, liberada.Error?.Clave);
        Assert.True(repetida.EsExito, repetida.Error?.Clave);
        Assert.Equal((10, 0), await bd.StockDe(lima, libro));
        Assert.Equal((10, 4), await bd.StockDe(lima, otro));
        Assert.Equal("liberada", await bd.Consultar<string>($"SELECT estado FROM reservas.reserva_lineas WHERE linea_id = '{primera.LineaId}'"));
        Assert.Equal("pendiente", await bd.Consultar<string>($"SELECT estado FROM reservas.reserva_lineas WHERE linea_id = '{segunda.LineaId}'"));
        Assert.Equal(expiracion, await bd.Consultar<DateTime?>($"SELECT fecha_expiracion FROM reservas.reservas WHERE pedido_id = '{entrada.PedidoId}'"));
        Assert.Equal(0, await bd.Consultar<int>($"SELECT reemplazos FROM reservas.reservas WHERE pedido_id = '{entrada.PedidoId}'"));
        Assert.Single(pila.Auditoria.Registros, r => r.Accion == "ReservaLiberada");
        await AfirmarCoherencia(libro, otro);
    }

    [Fact]
    [Trait("Criterio", "AC-SEL-56")]
    public async Task Liberar_una_linea_confirmada_se_rechaza_por_estado_invalido_sin_cambiar_nada()
    {
        var (lima, libro, otro) = await Preparar(10);
        using var pila = new PilaDeReservas(bd);
        var (primera, segunda) = (Linea(libro, 6), Linea(otro, 4));
        var entrada = ARecojo("lima", [primera, segunda]);
        await Reservar(pila, entrada);
        Assert.True((await Confirmar(pila, entrada.PedidoId)).EsExito);

        var rechazada = await Liberar(pila, entrada.PedidoId, primera.LineaId);

        Assert.False(rechazada.EsExito);
        Assert.Equal(CategoriaDeError.Conflicto, rechazada.Error!.Categoria);
        Assert.Equal((10, 6), await bd.StockDe(lima, libro));
        Assert.Equal((10, 4), await bd.StockDe(lima, otro));
        await AfirmarCoherencia(libro, otro);
    }

    [Fact]
    [Trait("Criterio", "AC-SEL-56")]
    public async Task Una_linea_que_no_es_del_pedido_rechaza_toda_la_solicitud_sin_liberar_las_demas()
    {
        var (lima, libro, otro) = await Preparar(10);
        using var pila = new PilaDeReservas(bd);
        var (primera, segunda) = (Linea(libro, 6), Linea(otro, 4));
        var entrada = ARecojo("lima", [primera, segunda]);
        await Reservar(pila, entrada);

        var rechazada = await Liberar(pila, entrada.PedidoId, primera.LineaId, Guid.NewGuid());

        Assert.False(rechazada.EsExito);
        Assert.Equal(CategoriaDeError.NoEncontrado, rechazada.Error!.Categoria);
        Assert.Equal((10, 6), await bd.StockDe(lima, libro));
        Assert.Equal((10, 4), await bd.StockDe(lima, otro));
        await AfirmarCoherencia(libro, otro);
    }

    [Fact]
    [Trait("Criterio", "AC-SEL-57")]
    public async Task Una_credencial_de_otro_alcance_o_una_auditoria_caida_no_liberan_nada()
    {
        var (lima, libro, otro) = await Preparar(10);
        using var pila = new PilaDeReservas(bd);
        var (primera, segunda) = (Linea(libro, 6), Linea(otro, 4));
        var entrada = ARecojo("lima", [primera, segunda]);
        await Reservar(pila, entrada);

        var sinAlcance = await pila.Ejecutar<LiberarReservasEntrada, ReservaDelPedido>(ActorActual.DeIntegracion("consulta-de-pendientes"), new LiberarReservasEntrada(entrada.PedidoId, MotivoDeLiberacionDeReserva.CheckoutCancelado, [primera.LineaId]));
        pila.Auditoria.Falla = true;
        // Sin poder auditar, la operación falla y se revierte entera (AGENTS §4).
        await Assert.ThrowsAsync<AuditoriaNoDisponibleException>(() => Liberar(pila, entrada.PedidoId, primera.LineaId));

        Assert.False(sinAlcance.EsExito);
        Assert.Equal((10, 6), await bd.StockDe(lima, libro));
        Assert.Equal("pendiente", await bd.Consultar<string>($"SELECT estado FROM reservas.reserva_lineas WHERE linea_id = '{primera.LineaId}'"));
        await AfirmarCoherencia(libro, otro);
    }

    [Fact]
    [Trait("Criterio", "AC-SEL-55")]
    public async Task Reservar_de_nuevo_un_pedido_sin_lineas_pendientes_se_rechaza_y_no_impide_reservar_con_otro_pedido()
    {
        var (lima, libro, otro) = await Preparar(10);
        using var pila = new PilaDeReservas(bd);
        var cliente = Cliente();
        var (primera, segunda) = (Linea(libro, 6), Linea(otro, 4));
        var entrada = ARecojo("lima", [primera, segunda]);
        Assert.True((await pila.Reservar(cliente, entrada)).EsExito);
        Assert.True((await Liberar(pila, entrada.PedidoId, primera.LineaId, segunda.LineaId)).EsExito);

        var mismo = await pila.Reservar(cliente, ARecojo("lima", [Linea(libro, 2)], entrada.PedidoId));
        var distinto = await pila.Reservar(cliente, ARecojo("lima", [Linea(libro, 2)]));

        Assert.False(mismo.EsExito);
        Assert.Equal(CategoriaDeError.Conflicto, mismo.Error!.Categoria);
        Assert.True(distinto.EsExito, distinto.Error?.Clave);
        Assert.Equal((10, 2), await bd.StockDe(lima, libro));
        await AfirmarCoherencia(libro, otro);
    }

    [Fact]
    [Trait("Criterio", "AC-SEL-55")]
    public async Task Reservar_de_nuevo_un_pedido_con_la_reserva_vencida_se_rechaza_y_no_impide_reservar_con_otro_pedido()
    {
        var (lima, libro, otro) = await Preparar(10);
        using var pila = new PilaDeReservas(bd);
        var cliente = Cliente();
        var entrada = ARecojo("lima", [Linea(libro, 6), Linea(otro, 4)]);
        Assert.True((await pila.Reservar(cliente, entrada)).EsExito);
        pila.Reloj.Ahora = pila.Reloj.Ahora.AddMinutes(20);

        var mismo = await pila.Reservar(cliente, ARecojo("lima", [Linea(libro, 2)], entrada.PedidoId));
        var distinto = await pila.Reservar(cliente, ARecojo("lima", [Linea(libro, 2)]));

        Assert.False(mismo.EsExito);
        Assert.Equal(CategoriaDeError.Conflicto, mismo.Error!.Categoria);
        Assert.True(distinto.EsExito, distinto.Error?.Clave);
        Assert.Equal((10, 2), await bd.StockDe(lima, libro));
        await AfirmarCoherencia(libro, otro);
    }

    [Fact]
    [Trait("Criterio", "AC-SEL-54")]
    public async Task Liberar_una_linea_contra_veinte_reservas_ajenas_de_esas_unidades_nunca_aparta_mas_que_el_fisico()
    {
        var (lima, libro, otro) = await Preparar(10);
        using var pila = new PilaDeReservas(bd);
        var (primera, segunda) = (Linea(libro, 6), Linea(otro, 4));
        var entrada = ARecojo("lima", [primera, segunda]);
        await Reservar(pila, entrada);

        var trabajos = new List<Func<Task<bool>>> { async () => (await Liberar(pila, entrada.PedidoId, primera.LineaId)).EsExito };
        trabajos.AddRange(Enumerable.Range(0, 20).Select<int, Func<Task<bool>>>(_ => async () => (await pila.Reservar(Cliente(), ARecojo("lima", [Linea(libro, 6)]))).EsExito));
        var resultados = await Simultaneas(trabajos);

        Assert.True(resultados[0]);
        var ajenas = resultados.Skip(1).Count(r => r);
        Assert.InRange(ajenas, 0, 1);
        var stock = await bd.StockDe(lima, libro);
        Assert.Equal(10, stock!.Value.Fisico);
        Assert.Equal(6 * ajenas, stock.Value.Reservado);
        Assert.Equal((10, 4), await bd.StockDe(lima, otro));
        await AfirmarCoherencia(libro, otro);

        // Con la liberación ya hecha, una reserva ajena de esas 6 unidades cabe si nadie más las tomó.
        if (ajenas == 0)
        {
            await Reservar(pila, ARecojo("lima", [Linea(libro, 6)]));
        }
    }

    [Fact]
    [Trait("Criterio", "AC-SEL-54")]
    public async Task Liberar_una_linea_contra_la_confirmacion_del_mismo_pedido_gana_una_y_nunca_queda_a_medias()
    {
        for (var i = 0; i < 10; i++)
        {
            await bd.Limpiar();
            var (lima, libro, otro) = await Preparar(10);
            using var pila = new PilaDeReservas(bd);
            var (primera, segunda) = (Linea(libro, 6), Linea(otro, 4));
            var entrada = ARecojo("lima", [primera, segunda]);
            await Reservar(pila, entrada);

            var resultados = await Simultaneas<bool>(
            [
                async () => (await Liberar(pila, entrada.PedidoId, primera.LineaId)).EsExito,
                async () => (await Confirmar(pila, entrada.PedidoId)).EsExito,
            ]);

            var reservado = (await bd.StockDe(lima, libro))!.Value.Reservado;
            // O ganó la liberación (el libro queda en 0 y solo la otra línea se confirma) o ganó la confirmación (las dos líneas confirmadas y la liberación se rechazó); nunca una liberación exitosa con la línea aún reservada.
            Assert.True(reservado is 0 or 6, $"Iteración {i}: reservado {reservado}.");
            Assert.False(resultados[0] && reservado == 6, $"Iteración {i}: la liberación tuvo éxito pero la línea quedó reservada.");
            Assert.False(!resultados[0] && reservado == 0, $"Iteración {i}: la liberación se rechazó pero la línea quedó liberada.");
            await AfirmarCoherencia(libro, otro);
        }
    }
}
