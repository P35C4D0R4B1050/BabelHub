using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Domain.Pagos;
using BabelHub.Ecommerce.Infrastructure.Pagos;
using Npgsql;

namespace BabelHub.IntegrationTests.Pagos;

/// <summary>
/// <c>ecommerce-comprobantes</c> T14 sobre PostgreSQL real: los datos del comprobante de la intención y su purga, la marca de compra anterior puesta una sola vez y los reembolsos completados de lo comprado (AC-CPB-03, AC-CPB-23, AC-CPB-27).
/// </summary>
[Collection(ColeccionPostgresDePagos.Nombre)]
public sealed class ComprobanteEnPagosPostgresTests(PostgresDePagosFixture bd) : IAsyncLifetime
{
    private static readonly DateTimeOffset Inicio = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    private static readonly Guid Linea = Guid.Parse("33333333-3333-3333-3333-333333333332");

    public Task InitializeAsync() => bd.Limpiar();

    public Task DisposeAsync() => bd.Limpiar();

    private static TextoAceptado Texto() => new("2026-11", Inicio.AddMinutes(-5));

    private static IntencionDePago Intencion(ComprobanteDeIntencion? comprobante) =>
        IntencionDePago.Crear(
            Guid.NewGuid(),
            InstantaneaDeIntencion.Crear(
                Guid.NewGuid(),
                TipoDeEntrega.SinEntrega,
                null,
                null,
                [new LineaDeIntencion(Linea, Guid.NewGuid(), true, "Rayuela", "9780306406164", 1, Importe.De(25m), Importe.De(25m))],
                Importe.Cero,
                Importe.De(25m),
                "huella-d",
                Texto(),
                Texto(),
                Texto(),
                null,
                comprobante: comprobante),
            null,
            Inicio);

    private static ComprobanteDeIntencion Boleta() => new(false, "Ana Pérez", DocumentoDeLaIntencion.CarneDeExtranjeria, "AB1234567", null, null, null);

    private static ComprobanteDeIntencion Factura() => new(true, null, null, null, "20123456786", "Librería S. A.", "Jr. Lima 123, Ayacucho");

    private Task Sembrar(IntencionDePago intencion) => bd.Unidad.Ejecutar(async token => { await bd.Pagos.AgregarIntencion(intencion, token); return 0; });

    private Task Guardar(IntencionDePago intencion) => bd.Unidad.Ejecutar(async token => { await bd.Pagos.GuardarIntencion(intencion, token); return 0; });

    private async Task<IntencionDePago> Leer(Guid id) => (await bd.Unidad.Ejecutar(token => bd.Pagos.ObtenerIntencion(id, false, token)))!;

    private Task<IReadOnlyList<Guid>> Vencidas(DateTimeOffset ahora) => bd.Unidad.Ejecutar(token => bd.Pagos.ListarIntencionesConDatosVencidos(ahora, 10, token));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "AC-CPB-03")]
    public async Task LaIntencion_GuardaYLeeLosDatosDelComprobante(bool factura)
    {
        var intencion = Intencion(factura ? Factura() : Boleta());
        await Sembrar(intencion);

        var leida = await Leer(intencion.Id);

        Assert.Equal(factura ? Factura() : Boleta(), leida.Comprobante);
        Assert.False(leida.CompraAnterior);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-27")]
    public async Task UnaCompraSinContacto_SePurgaALos30Dias_YAlCompletarseTambienLosPierde()
    {
        var vencida = Intencion(Boleta());
        var completada = Intencion(Factura());
        await Sembrar(vencida);
        await Sembrar(completada);

        Assert.Empty(await Vencidas(Inicio.AddDays(30).AddTicks(-1)));
        Assert.Equal(new[] { vencida.Id, completada.Id }.Order(), (await Vencidas(Inicio.AddDays(30))).Order());

        Assert.True(vencida.LiberarComprobante());
        await Guardar(vencida);
        completada.IniciarCobro(Inicio.AddMinutes(1));
        completada.AplicarAprobacion(IntentoDeCobro.Iniciar(Guid.NewGuid(), completada.Id, MedioDePago.Tarjeta, completada.Total, Inicio.AddMinutes(1)), "chr_c", Inicio.AddMinutes(2));
        completada.Completar(Inicio.AddMinutes(3));
        await Guardar(completada);

        Assert.Empty(await Vencidas(Inicio.AddDays(31)));
        Assert.Equal(0L, await bd.Consultar<long>("SELECT count(*) FROM pagos.intenciones WHERE num_nonnulls(comprobante_tipo, comprobante_nombre, comprobante_documento, comprobante_numero, comprobante_ruc, comprobante_razon_social, comprobante_direccion) > 0"));
    }

    [Theory]
    [InlineData("comprobante_tipo = 'boleta'")]
    [InlineData("comprobante_nombre = 'Ana'")]
    [InlineData("comprobante_tipo = 'factura', comprobante_ruc = '20123456786', comprobante_razon_social = 'X'")]
    public async Task LaBase_NoAdmiteDatosIncompletos(string cambio)
    {
        var intencion = Intencion(null);
        await Sembrar(intencion);

        await Assert.ThrowsAsync<PostgresException>(() => bd.Ejecutar($"UPDATE pagos.intenciones SET {cambio} WHERE id = '{intencion.Id}'"));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-23")]
    public async Task LaMigracion_MarcaComoCompraAnteriorSoloLoQueExistiaAlCrearLaColumna_YRepetirlaNoVuelveAMarcar()
    {
        var anterior = Intencion(null);
        await Sembrar(anterior);

        // Una base anterior a esta versión: sin la columna. La definición se aplica dos veces, con una compra nueva entre ambas.
        await bd.Ejecutar("ALTER TABLE pagos.intenciones DROP COLUMN compra_anterior");
        await bd.Ejecutar(DefinicionDePagos.Sql);
        var nueva = Intencion(null);
        await Sembrar(nueva);
        await bd.Ejecutar(DefinicionDePagos.Sql);

        Assert.True((await Leer(anterior.Id)).CompraAnterior);
        Assert.False((await Leer(nueva.Id)).CompraAnterior);

        // Quien no nombra la columna (la imagen anterior, aún en servicio durante el despliegue) deja la compra marcada como anterior.
        await bd.Ejecutar($"UPDATE pagos.intenciones SET compra_anterior = DEFAULT WHERE id = '{nueva.Id}'");
        Assert.True((await Leer(nueva.Id)).CompraAnterior);

        // Guardarla no cambia la marca.
        var leida = await Leer(anterior.Id);
        leida.Cancelar(Inicio.AddMinutes(1));
        await Guardar(leida);
        Assert.True((await Leer(anterior.Id)).CompraAnterior);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-19")]
    public async Task LosReembolsosCompletadosDeLoComprado_SeLeenPorPaginas_SinCompensacionesNiPendientes()
    {
        var intencion = Intencion(null);
        intencion.IniciarCobro(Inicio.AddMinutes(1));
        var intento = IntentoDeCobro.Iniciar(Guid.NewGuid(), intencion.Id, MedioDePago.Tarjeta, intencion.Total, Inicio.AddMinutes(1));
        intencion.AplicarAprobacion(intento, "chr_1", Inicio.AddMinutes(2));
        await Sembrar(intencion);
        await bd.Unidad.Ejecutar(token => bd.Pagos.AgregarIntento(intento, token));

        Reembolso DeLineas(OrigenDeReembolso origen, string clave) =>
            Reembolso.Crear(Guid.NewGuid(), origen, clave, intencion.Id, intento.Id, [new LineaDeReembolso(Linea, Importe.De(5m))], Importe.Cero, Inicio.AddMinutes(3));

        var uno = DeLineas(OrigenDeReembolso.Devolucion, "dev:1");
        var dos = DeLineas(OrigenDeReembolso.Anulacion, "anul:2");
        var pendiente = DeLineas(OrigenDeReembolso.CancelacionDelCliente, "canc:3");
        var compensacion = Reembolso.CrearDeCargo(Guid.NewGuid(), OrigenDeReembolso.Compensacion, "comp:4", intencion.Id, intento.Id, Importe.De(25m), Inicio.AddMinutes(3));
        foreach (var reembolso in new[] { uno, dos, pendiente, compensacion })
        {
            await bd.Unidad.Ejecutar(async token => { await bd.Reembolsos.Agregar(reembolso, token); return 0; });
        }

        foreach (var reembolso in new[] { uno, dos, compensacion })
        {
            Assert.True(reembolso.Reclamar(Inicio.AddMinutes(4)));
            await bd.Unidad.Ejecutar(async token => { await bd.Reembolsos.Guardar(reembolso, token); return 0; });
            Assert.True(reembolso.MarcarReembolsado($"rfd_{reembolso.Id:N}", Inicio.AddMinutes(5)));
            await bd.Unidad.Ejecutar(async token => { await bd.Reembolsos.Guardar(reembolso, token); return 0; });
        }

        var lecturas = (ILecturasDeReembolsosCompletados)bd.Reembolsos;
        var primera = await bd.Unidad.Ejecutar(token => lecturas.CompletadosDeLoComprado(null, 1, token));
        var resto = await bd.Unidad.Ejecutar(token => lecturas.CompletadosDeLoComprado(primera[0].Id, 10, token));

        Assert.Equal(new[] { uno.Id, dos.Id }.Order(), primera.Concat(resto).Select(r => r.Id));
        Assert.Equal([new LineaDeReembolso(Linea, Importe.De(5m))], primera[0].Lineas);
        Assert.Equal(Inicio.AddMinutes(5), primera[0].ResueltoEn);
    }
}
