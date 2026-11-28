using System.Reflection;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using BabelHub.Shared.Contratos;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.ArchitectureTests;

/// <summary>
/// Los contratos de los indicadores (<c>ecommerce-indicadores</c> T03): las cifras de <c>Pagos</c> y de <c>Pedidos</c> y la composición de <c>Web</c>. Se publican antes que sus implementaciones, con dobles que <b>fallan cerrado</b> y que no
/// se componen en producción; y las cifras de Pagos, que traen toda la red también ante un encargado, solo las puede consumir la composición (plan §4).
/// </summary>
public sealed class ContratosDeLosIndicadoresTests
{
    private const string Aplicacion = "BabelHub.Ecommerce.Application";

    private static readonly Type[] Contratos = [typeof(ICifrasDeCobros), typeof(ICifrasDeReembolsos), typeof(ICifrasDeVentas), typeof(IIndicadores)];

    private const BindingFlags Declarados = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    [Fact]
    public void Los_contratos_estan_en_la_raiz_de_su_modulo_y_no_exponen_dominio_infraestructura_Shared_ni_interiores()
    {
        Assert.Equal(["Pagos", "Pagos", "Pedidos", "Web"], Contratos.Select(c => c.Namespace![(Aplicacion.Length + 1)..]).Order(StringComparer.Ordinal));
        string[] prohibidos = ["BabelHub.Ecommerce.Domain", "BabelHub.Ecommerce.Infrastructure", "BabelHub.Shared", ".Interno"];

        var violaciones = Alcanzados().Where(t => prohibidos.Any(p => (t.FullName ?? t.Name).Contains(p, StringComparison.Ordinal))).Select(t => t.FullName).ToList();

        Assert.True(violaciones.Count == 0, $"Los contratos de los indicadores exponen tipos que no deben: {string.Join(", ", violaciones)}.");
    }

    [Fact]
    public void Los_modelos_de_los_contratos_son_inmutables()
    {
        var mutables = Alcanzados()
            .Where(t => !t.IsInterface && !t.IsEnum)
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(p => p.SetMethod is { IsPublic: true } set && !set.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.Name == "IsExternalInit"))
                .Select(p => $"{t.Name}.{p.Name}"))
            .ToList();

        Assert.True(mutables.Count == 0, $"Modelos con propiedades mutables: {string.Join(", ", mutables)}.");
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-02")]
    public void Las_cifras_de_Pagos_solo_las_consume_la_composicion_de_los_indicadores()
    {
        Type[] soloParaIndicadores = [typeof(ICifrasDeCobros), typeof(ICifrasDeReembolsos)];
        Assembly[] consumidores = [typeof(IIndicadores).Assembly, Assembly.Load("BabelHub.Ecommerce.Api"), typeof(ComposicionDeLosIndicadores).Assembly];

        var violaciones = consumidores
            .SelectMany(a => a.GetTypes())
            .Where(t => !typeof(IIndicadores).IsAssignableFrom(t))
            .Where(t => t.GetConstructors(Declarados).SelectMany(c => c.GetParameters())
                .Concat(t.GetMethods(Declarados).SelectMany(m => m.GetParameters()))
                .Select(p => p.ParameterType)
                .Concat(t.GetFields(Declarados).Select(f => f.FieldType))
                .Concat(t.GetProperties(Declarados).Select(p => p.PropertyType))
                .Any(soloParaIndicadores.Contains))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(violaciones.Count == 0, $"Consumen las cifras de Pagos sin ser la composición de los indicadores: {string.Join(", ", violaciones)}.");
    }

    /// <summary>Pedirlas al contenedor tampoco vale: solo la composición nombra las cifras de Pagos al resolver servicios.</summary>
    [Fact]
    [Trait("Criterio", "AC-KPI-02")]
    public void Nadie_pide_las_cifras_de_Pagos_al_contenedor_de_dependencias()
    {
        var resolucion = new Regex(@"Get(Required|Keyed|RequiredKeyed)?Services?\s*(<\s*|\(\s*typeof\(\s*)[\w\.]*ICifrasDe(Cobros|Reembolsos)\b", RegexOptions.None, TimeSpan.FromSeconds(1));
        var separador = Path.DirectorySeparatorChar;

        var violaciones = Directory.EnumerateFiles(Path.Combine(Proyectos.Raiz, "src", "BabelHub.Ecommerce"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{separador}obj{separador}", StringComparison.Ordinal) && !f.Contains($"{separador}Composicion{separador}", StringComparison.Ordinal))
            .Where(f => resolucion.IsMatch(File.ReadAllText(f)))
            .Select(Path.GetFileName)
            .ToList();

        Assert.Matches(resolucion, "sp.GetRequiredService<ICifrasDeCobros>()");
        Assert.True(violaciones.Count == 0, $"Piden las cifras de Pagos al contenedor: {string.Join(", ", violaciones)}.");
    }

    [Theory]
    [InlineData("RolDeAdministracionCentral", RolesDeUsuario.AdministradorCentral)]
    [InlineData("RolDeEncargadoDeSucursal", RolesDeUsuario.EncargadoDeSucursal)]
    public void Las_constantes_de_rol_de_Pagos_son_las_de_Shared(string nombre, string esperado)
    {
        var autorizador = typeof(ICifrasDeCobros).Assembly.GetType("BabelHub.Ecommerce.Application.Pagos.Interno.AutorizadorDePagos", throwOnError: true)!;

        var campo = autorizador.GetField(nombre, BindingFlags.NonPublic | BindingFlags.Static)!;

        Assert.Equal(esperado, (string?)campo.GetRawConstantValue());
    }

    [Fact]
    public async Task Los_provisionales_responden_servicio_no_disponible_a_toda_operacion()
    {
        var servicios = new ServiceCollection();
        servicios.AgregarContratosPendientesDeLosIndicadores(esProduccion: false);
        using var proveedor = servicios.BuildServiceProvider(validateScopes: true);
        var llamadas = 0;

        foreach (var contrato in Contratos)
        {
            var doble = proveedor.GetRequiredService(contrato);
            foreach (var metodo in contrato.GetMethods())
            {
                var argumentos = metodo.GetParameters().Select(p => p.ParameterType == typeof(CancellationToken) ? CancellationToken.None : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
                var tarea = (Task)metodo.Invoke(doble, argumentos)!;
                await tarea;
                var resultado = tarea.GetType().GetProperty("Result")!.GetValue(tarea)!;
                var error = (ErrorDeAplicacion?)resultado.GetType().GetProperty("Error")!.GetValue(resultado);
                Assert.True(error?.Categoria == CategoriaDeError.NoDisponible, $"{contrato.Name}.{metodo.Name}");
                llamadas++;
            }
        }

        Assert.Equal(7, llamadas);
    }

    [Fact]
    public void Los_provisionales_no_pisan_a_una_implementacion_real_y_en_produccion_no_se_componen()
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton<ICifrasDeCobros, CobrosReales>();
        servicios.AgregarContratosPendientesDeLosIndicadores(esProduccion: false);
        using var proveedor = servicios.BuildServiceProvider();

        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AgregarContratosPendientesDeLosIndicadores(esProduccion: true));

        Assert.IsType<CobrosReales>(proveedor.GetRequiredService<ICifrasDeCobros>());
        Assert.All(Contratos, c => Assert.Contains(c.Name, error.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void Ningun_provisional_de_los_indicadores_es_publico()
    {
        var publicos = typeof(ComposicionDeLosIndicadores).Assembly.GetExportedTypes()
            .Where(t => t.Name.Contains("Pendiente", StringComparison.Ordinal) && Contratos.Any(c => c.IsAssignableFrom(t)))
            .Select(t => t.Name)
            .ToList();

        Assert.True(publicos.Count == 0, $"Tipos provisionales públicos: {string.Join(", ", publicos)}.");
    }

    /// <summary>Todos los tipos de BabelHub que aparecen en las firmas de los contratos y en las propiedades de sus modelos.</summary>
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

    private sealed class CobrosReales : ICifrasDeCobros
    {
        public Task<Resultado<IReadOnlyList<CobroAprobado>>> Aprobados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default) =>
            Task.FromResult(Resultado<IReadOnlyList<CobroAprobado>>.Exito([]));
    }
}
