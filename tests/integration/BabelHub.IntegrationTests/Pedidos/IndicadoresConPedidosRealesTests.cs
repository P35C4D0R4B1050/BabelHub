using System.Reflection;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Domain.Pedidos;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using BabelHub.Ecommerce.Infrastructure.Pedidos;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using BabelHub.Shared.Contratos;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Pedidos;

/// <summary>
/// <c>ecommerce-indicadores</c> T11 (hallazgo del 2026-11-28): la composición real de los indicadores, con un ámbito de dependencias por grupo, las autorizaciones reales de Pagos y Pedidos y Pedidos sobre PostgreSQL. El actor de la petición llega a
/// cada ámbito (ningún acceso denegado para la administración central ni para el encargado) y varias consultas a la vez no estorban a una compra que escribe un pedido (KPI-23).
/// </summary>
[Collection(ColeccionPostgresDePedidos.Nombre)]
public sealed class IndicadoresConPedidosRealesTests(PostgresDePedidosFixture bd) : IAsyncLifetime
{
    private static readonly DateTimeOffset Ahora = DateTimeOffset.UtcNow;

    public Task InitializeAsync() => bd.Limpiar();

    public Task DisposeAsync() => Task.CompletedTask;

    private static Pedido Crear(params string[] fuentes)
    {
        var lineas = fuentes.Select(f => new DatosDeLineaNueva(Guid.NewGuid(), Guid.NewGuid(), false, "Ficciones", null, 1, 50m, 50m, f, false, null, null)).ToArray();
        var datos = new DatosDePedidoNuevo(
            Guid.NewGuid(), NumeroDePedido.Generar(Random.Shared.Next).Valor, Guid.NewGuid(), TipoDeEntregaDelPedido.Recojo, null, null, 0m, lineas.Sum(l => l.Importe), null,
            new("t-1", Ahora), new("p-1", Ahora), null, lineas, Ahora);
        return Pedido.Crear(datos).Pedido!;
    }

    private sealed class Denegaciones : IDenegacionDeAcceso
    {
        public List<DenegacionDeAcceso> Registradas { get; } = [];

        public Task Registrar(DenegacionDeAcceso denegacion, CancellationToken cancelacion = default)
        {
            lock (Registradas)
            {
                Registradas.Add(denegacion);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class CobrosDe(IReadOnlyList<Pedido> pedidos) : ILecturasDeCifrasDePagos
    {
        public Task<IReadOnlyList<CobroAprobado>> CobrosAprobados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default) =>
            Task.FromResult<IReadOnlyList<CobroAprobado>>([.. pedidos.Select(p => new CobroAprobado(p.Id, Ahora))]);

        public Task<IReadOnlyList<ReembolsoCompletado>> ReembolsosCompletados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default) =>
            Task.FromResult<IReadOnlyList<ReembolsoCompletado>>([]);
    }

    /// <summary>El catálogo y la lista de sucursales no participan en esta prueba: responden vacío o «sin respuesta».</summary>
    public class Ajeno : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            nameof(IConsultaDeCatalogo.ObtenerEdiciones) => Task.FromResult(Resultado<IReadOnlyList<EdicionConsultada>>.Exito([])),
            nameof(IClienteDelInventario.ListarSucursales) => Task.FromResult(ResultadoDelInventario<IReadOnlyList<SucursalPublica>>.SinRespuesta),
            _ => throw new NotSupportedException(targetMethod?.Name),
        };
    }

    private ServiceProvider Componer(IReadOnlyList<Pedido> vendidos, Denegaciones denegaciones)
    {
        var servicios = new ServiceCollection();
        var actor = new ActorDelFlujo();
        servicios.AddSingleton<IActorActual>(actor);
        servicios.AddSingleton<IEstablecedorDeActor>(actor);
        servicios.AddSingleton<IReloj>(new RelojDelSistema());
        servicios.AddSingleton<IDenegacionDeAcceso>(denegaciones);
        servicios.AddSingleton<IUnidadDeTrabajo>(bd.Unidad);
        servicios.AddSingleton<IConexionDeLaUnidadDeTrabajo>(bd.Unidad);
        servicios.AddScoped<AccesoAlEsquemaDePedidos>();
        servicios.AddScoped<IRepositorioDePedidos, RepositorioDePedidosPostgres>();
        servicios.AddSingleton<IResolucionDeSucursal, CodigoResolucionDeSucursal>();
        servicios.AddScoped<AutorizadorDePedidos>();
        servicios.AddScoped<ICifrasDeVentas, CifrasDeVentasDeLaAplicacion>();
        servicios.AddSingleton<ILecturasDeCifrasDePagos>(new CobrosDe(vendidos));
        servicios.AddScoped<AutorizadorDePagos>();
        servicios.AddScoped<ICifrasDeCobros, CifrasDePagosDeLaAplicacion>();
        servicios.AddScoped<ICifrasDeReembolsos, CifrasDePagosDeLaAplicacion>();
        servicios.AddSingleton(DispatchProxy.Create<IConsultaDeCatalogo, Ajeno>());
        servicios.AddSingleton(DispatchProxy.Create<IClienteDelInventario, Ajeno>());
        servicios.AddSingleton(DispatchProxy.Create<IAuditoria, Ajeno>());
        servicios.AddIndicadoresDePrueba();
        return servicios.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private static async Task<IndicadoresEnPantalla> Consultar(ServiceProvider proveedor, ActorActual actor, string? sucursalDeLaPantalla)
    {
        proveedor.GetRequiredService<IEstablecedorDeActor>().Establecer(actor);
        await using var peticion = proveedor.CreateAsyncScope();
        var resultado = await peticion.ServiceProvider.GetRequiredService<IIndicadores>().Consultar(new ConsultaDeIndicadores(sucursalDeLaPantalla));
        Assert.True(resultado.EsExito, resultado.Error?.Clave);
        return resultado.Valor;
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-23")]
    public async Task CadaAmbitoRecibeElActorDeLaPeticion_YVariasConsultasALaVezNoEstorbanAUnaCompra()
    {
        Pedido[] vendidos = [Crear("ayacucho", "cusco"), Crear("ayacucho")];
        foreach (var pedido in vendidos)
        {
            Assert.True(await bd.Pedidos.Agregar(pedido));
        }

        var denegaciones = new Denegaciones();
        await using var proveedor = Componer(vendidos, denegaciones);
        var administracion = ActorActual.DeUsuario(Guid.NewGuid(), RolesDeUsuario.AdministradorCentral);
        var encargado = ActorActual.DeUsuario(Guid.NewGuid(), RolesDeUsuario.EncargadoDeSucursal, IdentificadorDeSucursal.DesdeCodigo("ayacucho"));

        var consultas = Enumerable.Range(0, 12).Select(i => i % 2 == 0 ? Consultar(proveedor, administracion, null) : Consultar(proveedor, encargado, "ayacucho")).ToList();
        var compra = bd.Pedidos.Agregar(Crear("lima"));
        var pantallas = await Task.WhenAll(consultas).WaitAsync(TimeSpan.FromSeconds(60));

        Assert.True(await compra);
        Assert.All(pantallas, p => Assert.True(p.Ventas.Disponible && p.Pedidos.Disponible && p.Titulos.Disponible && p.Reembolsos.Disponible));
        Assert.Equal(150m, pantallas[0].Ventas.Valor.Importe);
        Assert.Equal(100m, pantallas[1].Ventas.Valor.Importe);
        Assert.Empty(denegaciones.Registradas);
    }
}

internal static class ComposicionDeIndicadoresDePrueba
{
    /// <summary>La composición real de los indicadores con el puerto de gestión del Inventario que falla cerrado (sus grupos no se miran aquí).</summary>
    public static IServiceCollection AddIndicadoresDePrueba(this IServiceCollection servicios)
    {
        servicios.AgregarIndicadoresDeLaWeb();
        return servicios.AgregarContratosPendientesDeLosPaneles(esProduccion: false);
    }
}
