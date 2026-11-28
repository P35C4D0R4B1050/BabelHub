using System.Reflection;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.ArchitectureTests;

/// <summary>
/// Los contratos de las pantallas de gestión (<c>web-paneles-de-gestion</c> T09): el puerto de gestión del Inventario (<c>Plataforma</c>), las dos lecturas nuevas de <c>Catalogo</c> y <c>Pedidos</c> y los casos de uso de composición de
/// <c>Web</c>. Se publican antes que sus implementaciones, con dobles que <b>fallan cerrado</b> (nunca una cifra ni un «hecho» inventados), que no se componen en producción y que no pisan a una implementación real.
/// </summary>
public sealed class ContratosDeLosPanelesDeGestionTests
{
    private const string Aplicacion = "BabelHub.Ecommerce.Application";

    private static readonly Type[] Contratos =
    [
        typeof(IClienteDeGestionDelInventario),
        typeof(IEdicionesParaLaGestion),
        typeof(IPedidosParaPanelesDeSucursal),
        typeof(IResumenDeSucursal),
        typeof(IInventarioEnPantalla),
        typeof(IAjustesEnPantalla),
        typeof(ITrasladosEnPantalla),
        typeof(ISucursalesEnPantalla),
        typeof(IRutasEnPantalla),
    ];

    private static readonly string[] Prohibidos = ["BabelHub.Ecommerce.Domain", "BabelHub.Ecommerce.Infrastructure", "BabelHub.Shared", ".Interno"];

    [Fact]
    public void Los_contratos_nuevos_estan_en_la_raiz_de_su_modulo()
    {
        Assert.All(Contratos, c => Assert.True(c.IsInterface && c.IsPublic, c.Name));
        Assert.Equal(
            ["Catalogo", "Pedidos", "Plataforma", "Web", "Web", "Web", "Web", "Web", "Web"],
            Contratos.Select(c => c.Namespace![(Aplicacion.Length + 1)..]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Ningun_tipo_que_alcanzan_los_contratos_nuevos_es_del_dominio_de_la_infraestructura_de_Shared_ni_de_un_interior()
    {
        var violaciones = Alcanzados().Where(t => Prohibidos.Any(p => (t.FullName ?? t.Name).Contains(p, StringComparison.Ordinal))).Select(t => t.FullName).ToList();

        Assert.True(violaciones.Count == 0, $"Los contratos de los paneles exponen tipos que la Presentación no puede usar: {string.Join(", ", violaciones)}.");
    }

    [Fact]
    public void Los_modelos_de_los_contratos_nuevos_son_inmutables()
    {
        var mutables = Alcanzados()
            .Where(t => !t.IsInterface && !t.IsEnum)
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(p => p.SetMethod is { IsPublic: true } set && !set.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.Name == "IsExternalInit"))
                .Select(p => $"{t.Name}.{p.Name}"))
            .ToList();

        Assert.True(mutables.Count == 0, $"Estas propiedades del contrato son mutables: {string.Join(", ", mutables)}.");
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-26")]
    public void Ningun_modelo_con_nota_motivo_guia_contacto_o_nombre_de_una_persona_los_imprime()
    {
        // Un registro de diagnóstico que vuelque un modelo nunca debe escribir estos textos (PNL-26). La lista es la de los nombres de propiedad que los llevan.
        string[] reservados = ["Nota", "Motivo", "MotivoDeCierre", "Guia", "Contacto", "ContactoDeNotificacion", "NombreDelEncargado"];
        const string Centinela = "CENTINELA-9Q";

        var conTexto = Alcanzados()
            .Where(t => t is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false } && t != typeof(RechazoPorLimiteDelInventario)) // Su «motivo» es la clave de una política de límites (SEG-07), no texto de una persona.
            .Where(t => t.GetProperties().Any(p => p.PropertyType == typeof(string) && reservados.Contains(p.Name)))
            .ToList();

        Assert.True(conTexto.Count >= 10, $"Se esperaban los modelos con texto libre o personal; solo hay {conTexto.Count}.");
        Assert.Contains(typeof(EncargadoEnPantalla), conTexto);
        Assert.All(conTexto, tipo =>
        {
            var constructor = tipo.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
            var instancia = constructor.Invoke([.. constructor.GetParameters().Select(p => p.ParameterType != typeof(string) ? ValorPorDefecto(p.ParameterType) : reservados.Contains(p.Name!) ? Centinela : "x")]);
            Assert.DoesNotContain(Centinela, instancia.ToString(), StringComparison.Ordinal);
        });
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public void Un_bloque_no_disponible_o_limitado_no_entrega_ningun_valor()
    {
        var caido = BloqueDePantalla<int>.NoDisponible();
        var limitado = BloqueDePantalla<int>.Limitado(30);
        var con = BloqueDePantalla<int>.ConValor(0);

        Assert.Equal(EstadoDeBloque.NoDisponible, caido.Estado);
        Assert.Throws<InvalidOperationException>(() => caido.Valor);
        Assert.Equal((EstadoDeBloque.Limitado, 30), (limitado.Estado, limitado.EsperaEnSegundos));
        Assert.Throws<InvalidOperationException>(() => limitado.Valor);
        Assert.True(con.Disponible);
        Assert.Equal(0, con.Valor);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task El_cliente_de_gestion_provisional_responde_sin_respuesta_a_toda_operacion()
    {
        using var proveedor = Provisionales();
        var cliente = proveedor.GetRequiredService<IClienteDeGestionDelInventario>();

        var metodos = typeof(IClienteDeGestionDelInventario).GetMethods();
        Assert.True(metodos.Length >= 20, "El puerto declara una operación por llamada.");
        foreach (var metodo in metodos)
        {
            var argumentos = metodo.GetParameters().Select(p => p.ParameterType == typeof(CancellationToken) ? CancellationToken.None : ValorPorDefecto(p.ParameterType)).ToArray();
            var tarea = (Task)metodo.Invoke(cliente, argumentos)!;
            await tarea;
            var resultado = (ResultadoDelInventario)tarea.GetType().GetProperty("Result")!.GetValue(tarea)!;
            Assert.True(resultado.Estado == EstadoDeLlamadaAlInventario.NoDisponible, metodo.Name);
        }
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    [Trait("Criterio", "AC-PNL-04")]
    public async Task Las_lecturas_y_las_pantallas_provisionales_fallan_como_servicio_no_disponible()
    {
        using var proveedor = Provisionales();
        using var alcance = proveedor.CreateScope();
        var llamadas = 0;

        foreach (var contrato in Contratos.Where(c => c != typeof(IClienteDeGestionDelInventario)))
        {
            var doble = alcance.ServiceProvider.GetRequiredService(contrato);
            foreach (var metodo in contrato.GetMethods())
            {
                var argumentos = metodo.GetParameters().Select(p => p.ParameterType == typeof(CancellationToken) ? CancellationToken.None : ValorPorDefecto(p.ParameterType)).ToArray();
                var tarea = (Task)metodo.Invoke(doble, argumentos)!;
                await tarea;
                var resultado = tarea.GetType().GetProperty("Result")!.GetValue(tarea)!;
                var error = (ErrorDeAplicacion?)resultado.GetType().GetProperty("Error")!.GetValue(resultado);
                Assert.True(error?.Categoria == CategoriaDeError.NoDisponible, $"{contrato.Name}.{metodo.Name}");
                llamadas++;
            }
        }

        Assert.True(llamadas >= 20, $"Se esperaban todas las operaciones de lectura y de pantalla; solo se probaron {llamadas}.");
    }

    [Fact]
    public void Los_provisionales_no_pisan_a_una_implementacion_real_ya_registrada()
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton<IPedidosParaPanelesDeSucursal, PedidosReales>();
        servicios.AgregarContratosPendientesDeLosPaneles(esProduccion: false);
        using var proveedor = servicios.BuildServiceProvider();

        Assert.IsType<PedidosReales>(proveedor.GetRequiredService<IPedidosParaPanelesDeSucursal>());
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public void Las_pantallas_reales_registradas_antes_ganan_a_los_provisionales_y_la_guarda_de_produccion_las_acepta()
    {
        var pantallas = Contratos.Where(c => c.Namespace!.EndsWith(".Web", StringComparison.Ordinal)).ToList();
        var servicios = new ServiceCollection();
        servicios.AgregarPantallasDeGestionDeLaWeb();

        var enProduccion = Assert.Throws<InvalidOperationException>(() => servicios.AgregarContratosPendientesDeLosPaneles(esProduccion: true));
        servicios.AgregarContratosPendientesDeLosPaneles(esProduccion: false);

        Assert.Equal(6, pantallas.Count);
        Assert.All(pantallas, c => Assert.DoesNotContain("Pendiente", Assert.Single(servicios, d => d.ServiceType == c).ImplementationType!.Name, StringComparison.Ordinal));
        Assert.All(pantallas, c => Assert.DoesNotContain(c.Name, enProduccion.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void En_produccion_no_se_compone_ningun_provisional_de_los_paneles()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AgregarContratosPendientesDeLosPaneles(esProduccion: true));

        Assert.All(Contratos, c => Assert.Contains(c.Name, error.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void Nada_fuera_de_la_composicion_guardada_puede_registrar_un_provisional_de_los_paneles()
    {
        // La guarda de producción está en la composición: ni los dobles ni sus extensiones pueden ser públicos, o la Api podría registrarlos antes y producción los aceptaría.
        var publicos = typeof(ComposicionDeLosPanelesDeGestion).Assembly.GetExportedTypes()
            .Where(t => t.Name.StartsWith("GestionDelInventarioPendiente", StringComparison.Ordinal)
                || t.Name.StartsWith("EdicionesParaLaGestionPendiente", StringComparison.Ordinal)
                || t.Name.StartsWith("PedidosParaPanelesDeSucursalPendiente", StringComparison.Ordinal)
                || t.Name.StartsWith("PantallasDeGestionPendientes", StringComparison.Ordinal))
            .Select(t => t.Name)
            .ToList();

        Assert.True(publicos.Count == 0, $"Tipos provisionales públicos: {string.Join(", ", publicos)}.");
    }

    private static ServiceProvider Provisionales()
    {
        var servicios = new ServiceCollection();
        servicios.AgregarContratosPendientesDeLosPaneles(esProduccion: false);
        return servicios.BuildServiceProvider(validateScopes: true);
    }

    private static object? ValorPorDefecto(Type tipo) => tipo.IsValueType ? Activator.CreateInstance(tipo) : null;

    /// <summary>Todos los tipos de la Aplicación que aparecen en las firmas de los contratos y en las propiedades de sus modelos.</summary>
    private static IReadOnlyCollection<Type> Alcanzados()
    {
        var vistos = new HashSet<Type>();
        var pendientes = new Queue<Type>(Contratos);
        while (pendientes.Count > 0)
        {
            var tipo = pendientes.Dequeue();
            if (tipo.IsGenericType)
            {
                foreach (var argumento in tipo.GetGenericArguments())
                {
                    pendientes.Enqueue(argumento);
                }
            }

            if (Nullable.GetUnderlyingType(tipo) is { } subyacente)
            {
                pendientes.Enqueue(subyacente);
                continue;
            }

            if (tipo.Namespace?.StartsWith("BabelHub.", StringComparison.Ordinal) != true || tipo.IsGenericParameter || !vistos.Add(tipo))
            {
                continue;
            }

            foreach (var siguiente in tipo.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                         .Where(_ => tipo.IsInterface)
                         .SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType))
                         .Concat(tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.PropertyType)))
            {
                pendientes.Enqueue(siguiente);
            }
        }

        return vistos;
    }

    private sealed class PedidosReales : IPedidosParaPanelesDeSucursal
    {
        public Task<Resultado<int>> ContarPorPreparar(string codigoDeSucursal, CancellationToken cancelacion = default) => Task.FromResult(Resultado<int>.Exito(0));

        public Task<Resultado<IReadOnlyDictionary<Guid, string>>> NumerosVisibles(string codigoDeSucursal, IReadOnlyCollection<Guid> pedidoIds, CancellationToken cancelacion = default) =>
            Task.FromResult(Resultado<IReadOnlyDictionary<Guid, string>>.Exito(new Dictionary<Guid, string>()));
    }
}
