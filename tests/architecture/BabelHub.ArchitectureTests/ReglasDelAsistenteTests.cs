using System.Reflection;
using BabelHub.Ecommerce.Application.Asistente;
using BabelHub.Ecommerce.Application.Identidad;
using Mono.Cecil;
using Mono.Cecil.Cil;
using NetArchTest.Rules;

namespace BabelHub.ArchitectureTests;

/// <summary>
/// El asistente de compra (<c>asistente-compra-ia</c> T14; AC-ASI-06, AC-ASI-14, D17, regla 13):
/// <list type="bullet">
/// <item>su contrato público tiene modelos propios y no expone el Dominio, la Infraestructura, <c>Shared</c>, su interior ni la Web;</item>
/// <item>de los demás módulos solo <b>invoca</b> lecturas: <c>ListarOfrecidas</c>, <c>ObtenerObra</c> e <c>IEstadoDeCuenta.Consultar</c> (no <c>AceptarLosTextos</c>), más los puertos de
/// Plataforma y Auditoría del plan. NetArchTest no ve invocaciones: se leen las instrucciones con Mono.Cecil, y una prueba de sensibilidad comprueba que el análisis detecta una escritura;</item>
/// <item>el SDK del proveedor (<c>Anthropic</c>) solo vive en <c>Infrastructure.Asistente</c>, y el asistente no tiene base de datos ni cadena de conexión propia.</item>
/// </list>
/// </summary>
public class ReglasDelAsistenteTests
{
    private const string Raiz = "BabelHub.Ecommerce.Application.Asistente";

    private static readonly string[] Prohibidos =
    [
        "BabelHub.Ecommerce.Domain",
        "BabelHub.Ecommerce.Infrastructure",
        "BabelHub.Shared",
        "BabelHub.Ecommerce.Application.Asistente.Interno",
        "BabelHub.Ecommerce.Application.Web",
    ];

    /// <summary>Las operaciones de otros módulos que el asistente puede invocar (por tipo y método); todo lo demás de esos contratos es una violación.</summary>
    internal static readonly HashSet<string> Permitidas = new(StringComparer.Ordinal)
    {
        "BabelHub.Ecommerce.Application.Catalogo.IObrasParaElAsistente::ListarOfrecidas",
        "BabelHub.Ecommerce.Application.Catalogo.IConsultaDeCatalogo::ObtenerObra",
        "BabelHub.Ecommerce.Application.Identidad.IEstadoDeCuenta::Consultar",
        "BabelHub.Ecommerce.Application.Plataforma.IActorActual::get_Actual",
        "BabelHub.Ecommerce.Application.Plataforma.IReloj::get_Ahora",
        "BabelHub.Ecommerce.Application.Plataforma.IReloj::get_HoyEnLima",
        "BabelHub.Ecommerce.Application.Plataforma.IControlDeLimites::Reservar",
        "BabelHub.Ecommerce.Application.Plataforma.IDependenciasExternas::Consultar",
        "BabelHub.Ecommerce.Application.Plataforma.IPublicadorDeAlertasTecnicas::Publicar",
        "BabelHub.Ecommerce.Application.Auditoria.IDenegacionDeAcceso::Registrar",
    };

    private static Assembly Aplicacion => typeof(IAsistenteDeCompra).Assembly;

    [Fact]
    public void El_contrato_publico_del_Asistente_declara_su_interfaz_y_no_expone_tipos_prohibidos()
    {
        var tipos = Aplicacion.GetTypes().Where(t => t.IsPublic && t.Namespace == Raiz).ToList();

        Assert.Contains(tipos, t => t == typeof(IAsistenteDeCompra));
        var violaciones = ContratoPublicoDeFuentesTests.Violaciones(tipos, Prohibidos);
        Assert.True(violaciones.Count == 0, $"El contrato del Asistente expone tipos prohibidos: {string.Join("; ", violaciones)}.");
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-14")]
    [Trait("Criterio", "AC-ASI-06")]
    public void El_Asistente_solo_invoca_lecturas_de_los_demas_modulos()
    {
        var violaciones = InvocacionesNoPermitidas(Aplicacion.Location, t => EspacioDe(t) is var ns && (ns == Raiz || ns.StartsWith(Raiz + ".", StringComparison.Ordinal)));

        Assert.True(violaciones.Count == 0, $"El asistente invoca operaciones de otros módulos fuera de su lista de lecturas: {string.Join("; ", violaciones)}.");
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-14")]
    public void El_analisis_de_invocaciones_detecta_una_operacion_de_escritura()
    {
        var violaciones = InvocacionesNoPermitidas(typeof(AsistenteQueAceptaTextosParaSensibilidad).Assembly.Location, t => Externo(t).Name == nameof(AsistenteQueAceptaTextosParaSensibilidad));

        Assert.Contains(violaciones, v => v.Contains("IEstadoDeCuenta::AceptarLosTextos", StringComparison.Ordinal));
    }

    [Fact]
    public void El_SDK_del_proveedor_solo_se_usa_en_Infrastructure_Asistente()
    {
        var infraestructura = Types.InAssembly(typeof(BabelHub.Ecommerce.Infrastructure.AssemblyMarker).Assembly)
            .That().DoNotResideInNamespace("BabelHub.Ecommerce.Infrastructure.Asistente")
            .ShouldNot().HaveDependencyOnAny("Anthropic", "Microsoft.Extensions.AI")
            .GetResult();
        var api = Types.InAssembly(typeof(BabelHub.Ecommerce.Api.AssemblyMarker).Assembly)
            .ShouldNot().HaveDependencyOnAny("Anthropic", "Microsoft.Extensions.AI")
            .GetResult();

        Assert.True(infraestructura.IsSuccessful, $"Usan el SDK fuera de Infrastructure.Asistente: {string.Join(", ", infraestructura.FailingTypeNames ?? [])}");
        Assert.True(api.IsSuccessful, $"La Api usa el SDK del proveedor: {string.Join(", ", api.FailingTypeNames ?? [])}");
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-06")]
    public void El_Asistente_no_tiene_base_de_datos_ni_lee_la_de_otros_modulos()
    {
        var resultado = Types.InAssembly(typeof(BabelHub.Ecommerce.Infrastructure.AssemblyMarker).Assembly)
            .That().ResideInNamespace("BabelHub.Ecommerce.Infrastructure.Asistente")
            .ShouldNot().HaveDependencyOnAny("Npgsql", "Microsoft.EntityFrameworkCore", "BabelHub.Ecommerce.Infrastructure.Catalogo", "BabelHub.Ecommerce.Infrastructure.Identidad", "BabelHub.Ecommerce.Infrastructure.Plataforma.HttpClienteDelInventario")
            .GetResult();

        Assert.True(resultado.IsSuccessful, $"El asistente toca una base de datos o la infraestructura de otro módulo: {string.Join(", ", resultado.FailingTypeNames ?? [])}");
    }

    /// <summary>El tipo de nivel superior: los métodos <c>async</c> y las lambdas viven en tipos anidados generados, sin espacio de nombres propio.</summary>
    private static TypeDefinition Externo(TypeDefinition tipo)
    {
        while (tipo.DeclaringType is { } contenedor)
        {
            tipo = contenedor;
        }

        return tipo;
    }

    private static string EspacioDe(TypeDefinition tipo) => Externo(tipo).Namespace ?? string.Empty;

    /// <summary>Las invocaciones (call, callvirt, newobj de delegados) a métodos de interfaces de otros módulos de la Aplicación que no están en <see cref="Permitidas"/>.</summary>
    internal static IReadOnlyList<string> InvocacionesNoPermitidas(string ensamblado, Func<TypeDefinition, bool> analizar)
    {
        using var modulo = ModuleDefinition.ReadModule(ensamblado);
        var violaciones = new List<string>();
        foreach (var tipo in modulo.GetTypes().Where(analizar))
        {
            foreach (var metodo in tipo.Methods.Where(m => m.HasBody))
            {
                foreach (var instruccion in metodo.Body.Instructions)
                {
                    if (instruccion.OpCode.Code is not (Code.Call or Code.Callvirt or Code.Ldftn or Code.Ldvirtftn) || instruccion.Operand is not MethodReference llamado)
                    {
                        continue;
                    }

                    var declarante = llamado.DeclaringType.Resolve();
                    var espacio = llamado.DeclaringType.Namespace ?? string.Empty;
                    if (declarante is null || !declarante.IsInterface || !espacio.StartsWith("BabelHub.Ecommerce.Application.", StringComparison.Ordinal)
                        || espacio == Raiz || espacio.StartsWith(Raiz + ".", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var clave = $"{llamado.DeclaringType.Namespace}.{llamado.DeclaringType.Name.Split('`')[0]}::{llamado.Name}";
                    if (!Permitidas.Contains(clave))
                    {
                        violaciones.Add($"{tipo.FullName}.{metodo.Name} → {clave}");
                    }
                }
            }
        }

        return violaciones;
    }
}

/// <summary>Solo para la prueba de sensibilidad: un «asistente» que invocaría una escritura de Identidad. Nunca se ejecuta.</summary>
internal sealed class AsistenteQueAceptaTextosParaSensibilidad(IEstadoDeCuenta cuentas)
{
    public async Task<bool> Aceptar(Guid usuario)
    {
        await Task.Yield();
        return await cuentas.AceptarLosTextos(usuario, "version") == ResultadoDeLaAceptacion.Aceptada;
    }
}
