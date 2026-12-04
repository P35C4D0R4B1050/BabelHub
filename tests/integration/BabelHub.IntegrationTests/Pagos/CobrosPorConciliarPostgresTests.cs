using BabelHub.Ecommerce.Domain.Pagos;

namespace BabelHub.IntegrationTests.Pagos;

/// <summary>
/// T64: la consulta de los cobros por conciliar sobre PostgreSQL real con el rol <c>rol_pagos</c> (PAG-67, AC-PAG-59): solo <c>por_conciliar</c>, del más antiguo al más nuevo (<c>resuelto_en</c>), paginada con su total, con lo que cobró la pasarela
/// intacto, y un cobro cerrado manualmente sale de la lista.
/// </summary>
[Collection(ColeccionPostgresDePagos.Nombre)]
public sealed class CobrosPorConciliarPostgresTests(PostgresDePagosFixture bd) : IAsyncLifetime
{
    private static readonly DateTimeOffset Inicio = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static readonly Guid Cuenta = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public Task InitializeAsync() => bd.Limpiar();

    public Task DisposeAsync() => Task.CompletedTask;

    private static TextoAceptado Texto() => new("2026-11", Inicio.AddMinutes(-5));

    private static IntencionDePago Intencion() =>
        IntencionDePago.Crear(
            Guid.NewGuid(),
            InstantaneaDeIntencion.Crear(
                Cuenta,
                TipoDeEntrega.SinEntrega,
                null,
                null,
                [new LineaDeIntencion(Guid.NewGuid(), Guid.NewGuid(), EsDigital: true, "Rayuela", "9780306406164", 1, Importe.De(25m), Importe.De(25m))],
                Importe.Cero,
                Importe.De(25m),
                "huella-d",
                Texto(),
                Texto(),
                Texto(),
                null),
            null,
            Inicio);

    /// <summary>Una intención con su intento, ya <c>por_conciliar</c> si se pide: lo detectó la pasarela en <paramref name="detectado"/>.</summary>
    private async Task<IntentoDeCobro> Sembrar(DateTimeOffset detectado, bool porConciliar = true, decimal cobrado = 30m, string moneda = "PEN", string orden = "ORD-1")
    {
        var intencion = Intencion();
        var intento = IntentoDeCobro.Iniciar(Guid.NewGuid(), intencion.Id, MedioDePago.Yape, intencion.Total, detectado.AddMinutes(-31));
        if (porConciliar)
        {
            Assert.True(intento.MarcarPorConciliar(orden, Importe.De(cobrado), moneda, detectado));
        }

        await bd.Unidad.Ejecutar(async token =>
        {
            await bd.Pagos.AgregarIntencion(intencion, token);
            await bd.Pagos.AgregarIntento(intento, token);
            return 0;
        });
        return intento;
    }

    private Task<(IReadOnlyList<IntentoDeCobro> Intentos, int Total)> Listar(int pagina, int tamano) =>
        bd.Unidad.Ejecutar(token => bd.Pagos.ListarIntentosPorConciliar(pagina, tamano, token));

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Lista_solo_los_por_conciliar_con_lo_que_cobro_la_pasarela_y_el_total()
    {
        var detectado = Inicio.AddMinutes(40);
        var porConciliar = await Sembrar(detectado, cobrado: 139.99m, moneda: "USD", orden: "ORD-77");
        await Sembrar(Inicio.AddMinutes(45), porConciliar: false);

        var (intentos, total) = await Listar(1, 20);

        Assert.Equal(1, total);
        var leido = Assert.Single(intentos);
        Assert.Equal(porConciliar.Id, leido.Id);
        Assert.Equal(porConciliar.IntencionId, leido.IntencionId);
        Assert.Equal(EstadoDeIntento.PorConciliar, leido.Estado);
        Assert.Equal(Importe.De(139.99m), leido.ImporteCobrado);
        Assert.Equal("USD", leido.MonedaCobrada);
        Assert.Equal("ORD-77", leido.OrdenDeLaPasarela);
        Assert.Equal(detectado, leido.ResueltoEn);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Va_del_mas_antiguo_al_mas_nuevo_y_pagina_con_el_total_completo()
    {
        var tercero = await Sembrar(Inicio.AddMinutes(90));
        var primero = await Sembrar(Inicio.AddMinutes(50));
        var segundo = await Sembrar(Inicio.AddMinutes(70));

        var primera = await Listar(1, 2);
        var ultima = await Listar(2, 2);
        var fuera = await Listar(3, 2);

        Assert.Equal([primero.Id, segundo.Id], primera.Intentos.Select(i => i.Id));
        Assert.Equal([tercero.Id], ultima.Intentos.Select(i => i.Id));
        Assert.Empty(fuera.Intentos);
        Assert.All(new[] { primera.Total, ultima.Total, fuera.Total }, total => Assert.Equal(3, total));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Un_cobro_cerrado_manualmente_sale_de_la_lista()
    {
        var abierto = await Sembrar(Inicio.AddMinutes(50));
        var cerrado = await Sembrar(Inicio.AddMinutes(60));
        var guardado = (await bd.Unidad.Ejecutar(token => bd.Pagos.ObtenerIntento(cerrado.Id, token)))!;
        Assert.True(guardado.CerrarManualmente(MotivoDeCierreManual.ConciliadoConElPanel, Guid.NewGuid(), Inicio.AddHours(3)));
        await bd.Unidad.Ejecutar(async token => { await bd.Pagos.GuardarIntento(guardado, token); return 0; });

        var (intentos, total) = await Listar(1, 20);

        Assert.Equal(1, total);
        Assert.Equal(abierto.Id, Assert.Single(intentos).Id);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Sin_cobros_por_conciliar_la_lista_esta_vacia_con_total_cero()
    {
        await Sembrar(Inicio.AddMinutes(50), porConciliar: false);

        var (intentos, total) = await Listar(1, 20);

        Assert.Empty(intentos);
        Assert.Equal(0, total);
    }
}
