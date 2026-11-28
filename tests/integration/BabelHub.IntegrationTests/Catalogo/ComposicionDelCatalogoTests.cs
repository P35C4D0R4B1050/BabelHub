using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Plataforma.Interno;
using BabelHub.IntegrationTests.Plataforma;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Catalogo;

/// <summary>La composición real del Catálogo (T18, plan §5): qué casos de uso van dentro de su transacción y cuáles no, los contratos públicos que quedan registrados y la auditoría que queda en la misma base.</summary>
[Collection(ColeccionDeLaApiDelCatalogo.Nombre)]
public sealed class ComposicionDelCatalogoTests(PostgresDelCatalogoYAuditoriaFixture bd, AlmacenDeObjetosFixture almacen) : IAsyncLifetime
{
    private CatalogoApiHost _host = null!;

    public async Task InitializeAsync() => _host = await CatalogoApiHost.Crear(bd, almacen.Cliente);

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private static bool EsTransaccional(object casoDeUso) => casoDeUso.GetType() is { IsGenericType: true } tipo && tipo.GetGenericTypeDefinition() == typeof(TransaccionPorCasoDeUso<,>);

    [Fact]
    [Trait("Criterio", "AC-CAT-15")]
    public void Los_casos_de_uso_que_escriben_van_dentro_de_su_transaccion_y_los_que_hacen_llamadas_externas_no()
    {
        using var alcance = _host.Servicios.CreateScope();
        var sp = alcance.ServiceProvider;

        var transaccionales = new object[]
        {
            sp.GetRequiredService<ICasoDeUso<RegistrarObraEntrada, ResultadoDeAlta>>(),
            sp.GetRequiredService<ICasoDeUso<RegistrarEdicionEntrada, ResultadoDeAlta>>(),
            sp.GetRequiredService<ICasoDeUso<EditarObraEntrada, ResultadoDeEscritura>>(),
            sp.GetRequiredService<ICasoDeUso<EditarEdicionEntrada, ResultadoDeEscritura>>(),
            sp.GetRequiredService<ICasoDeUso<DarDeBajaObraEntrada, ResultadoDeEscritura>>(),
            sp.GetRequiredService<ICasoDeUso<DarDeBajaEdicionEntrada, ResultadoDeEscritura>>(),
            sp.GetRequiredService<ICasoDeUso<RetirarEdicionDigitalEntrada, ResultadoDeEscritura>>(),
            sp.GetRequiredService<ICasoDeUso<RegistrarIngresoEntrada, IngresoPedido>>(),
            sp.GetRequiredService<ICasoDeUso<MarcarResultadoDeIngresoEntrada, EstadoDeIngresoSolicitado>>(),
            sp.GetRequiredService<ICasoDeUso<EmitirClaveDeIngresoEntrada, ClaveDeIngresoEmitida>>(),
        };
        var noTransaccionales = new object[]
        {
            sp.GetRequiredService<ICasoDeUso<SubirArchivoEntrada, ArchivoSubido>>(),
            sp.GetRequiredService<ICasoDeUso<ReintentarIngresoEntrada, ResultadoDeIngreso>>(),
            sp.GetRequiredService<ICasoDeUso<ConciliarIngresoEntrada, ResultadoDeIngreso>>(),
            sp.GetRequiredService<ICasoDeUso<ListarIngresosEntrada, HistorialDeIngresos>>(),
            sp.GetRequiredService<OrquestadorDeIngresos>(),
        };

        Assert.All(transaccionales, caso => Assert.True(EsTransaccional(caso), caso.GetType().Name));
        Assert.All(noTransaccionales, caso => Assert.False(EsTransaccional(caso), caso.GetType().Name));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-17")]
    public async Task La_portada_compuesta_se_arma_con_los_permisos_reales_y_su_falla_queda_guardada_como_alerta_tecnica()
    {
        await bd.Limpiar();
        await bd.Ejecutar(
            """
            INSERT INTO catalogo.obras (id, titulo, autor, editorial, categoria, portada_clave, portada_huella, portada_tipo, estado, version, creada_en)
                VALUES ('c0000000-0000-0000-0000-000000000001', 'Obra de la portada', 'Autora', 'Editorial', 'Narrativa', repeat('c', 32), decode(repeat('0c', 32), 'hex'), 'jpeg', 'activa', 1, now());
            INSERT INTO catalogo.ediciones (id, obra_id, tipo, isbn13, isbn_ingresado, precio, estado)
                VALUES ('c0000000-0000-0000-0000-000000000011', 'c0000000-0000-0000-0000-000000000001', 'impresa', '9786120000014', '9786120000014', 40, 'activa');
            """);
        using var alcance = _host.Servicios.CreateScope();

        var portada = await alcance.ServiceProvider.GetRequiredService<IMuestrarioDeLaPortada>().Obtener();
        _host.Servicios.GetRequiredService<IRegistroDeFallasDeLaPortada>().Registrar(MotivosDeFallaDeLaPortada.SinCatalogo);

        Assert.Equal(EstadoDelMuestrario.Disponible, portada.Estado);
        Assert.Equal("Obra de la portada", portada.Destacado!.Titulo);
        Assert.Equal([new ColeccionDeLaPortada("Narrativa", 1)], portada.Colecciones);
        // La alerta se escribe en segundo plano, con su propio alcance y sin actor.
        const string Guardadas = "SELECT count(*) FROM auditoria.alertas WHERE motivo = 'portada-sin-catalogo' AND clase = 'tecnica'";
        var espera = System.Diagnostics.Stopwatch.StartNew();
        while (await bd.Consultar<long>(Guardadas) == 0 && espera.Elapsed < TimeSpan.FromSeconds(30))
        {
            await Task.Delay(100);
        }

        Assert.Equal(1, await bd.Consultar<long>(Guardadas));
        await bd.Limpiar();
    }

    [Fact]
    [Trait("Criterio", "AC-CAT-15")]
    public void Los_contratos_publicos_del_catalogo_quedan_registrados_y_la_auditoria_real_comparte_la_unidad_de_trabajo()
    {
        using var alcance = _host.Servicios.CreateScope();
        var sp = alcance.ServiceProvider;

        Assert.NotNull(sp.GetService<IConsultaDeCatalogo>());
        Assert.NotNull(sp.GetService<IDisponibilidadDeEdiciones>());
        Assert.NotNull(sp.GetService<IAdministracionDelCatalogo>());
        Assert.NotNull(sp.GetService<IArchivosDelCatalogo>());
        Assert.NotNull(sp.GetService<IIngresosDeMercaderia>());
        Assert.NotNull(sp.GetService<IRetiroDeEdicionDeCarritos>());
        Assert.Equal("AuditoriaDeAplicacion", sp.GetRequiredService<IAuditoria>().GetType().Name);
        Assert.Same(_host.Servicios.GetRequiredService<IUnidadDeTrabajo>(), sp.GetRequiredService<IUnidadDeTrabajo>());
        Assert.Same(_host.Servicios.GetRequiredService<LimitadorDeSubidas>(), sp.GetRequiredService<LimitadorDeSubidas>());
    }
}
