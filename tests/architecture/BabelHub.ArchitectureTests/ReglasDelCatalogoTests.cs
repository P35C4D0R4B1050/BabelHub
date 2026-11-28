using System.Reflection;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Shared.Contratos;

namespace BabelHub.ArchitectureTests;

/// <summary>
/// Reglas del módulo <c>Catalogo</c> que no caben en una prueba unitaria (<c>ecommerce-catalogo</c> T06): la Aplicación no referencia <c>Shared</c> (regla 6), así que su constante de rol se compara aquí con
/// <c>RolesDeUsuario.AdministradorCentral</c>, y los DTO públicos del catálogo no llevan ningún campo interno (CAT-14, plan §6).
/// </summary>
public class ReglasDelCatalogoTests
{
    private static readonly Assembly Aplicacion = typeof(IConsultaDeCatalogo).Assembly;

    [Theory]
    [InlineData("AdministradorCentral", RolesDeUsuario.AdministradorCentral)]
    [InlineData("EncargadoDeSucursal", RolesDeUsuario.EncargadoDeSucursal)]
    [InlineData("PersonalDeLogistica", RolesDeUsuario.PersonalDeLogistica)]
    public void Las_constantes_de_rol_del_catalogo_son_las_de_Shared(string nombre, string esperado)
    {
        var roles = Aplicacion.GetType("BabelHub.Ecommerce.Application.Catalogo.Interno.RolesDelCatalogo", throwOnError: true)!;
        var campo = roles.GetField(nombre, BindingFlags.Public | BindingFlags.Static)!;

        Assert.True(campo.IsLiteral, "El rol debe ser una constante.");
        Assert.Equal(esperado, (string?)campo.GetRawConstantValue());
    }

    /// <summary>Los campos que un cliente nunca ve: titular, territorios, vigencia, claves y huellas del almacén, versión, motivo de retiro, licencia, ISBN tal como se ingresó y datos de quién subió.</summary>
    private static readonly string[] FragmentosInternos =
    [
        "Titular", "Territorio", "Vigente", "Licencia", "Clave", "Version", "MotivoDeRetiro", "IsbnIngresado", "SubidoPor", "UsuarioId", "Archivo", "RegistroPendiente",
    ];

    /// <summary>Los tipos del contrato que, por diseño, llevan datos internos: las entradas de la administración, sus salidas «DeAdministracion» y los dos de archivos para la Biblioteca y la subida.</summary>
    private static bool EsPublico(Type tipo) =>
        tipo is { IsPublic: true } && tipo.Namespace == "BabelHub.Ecommerce.Application.Catalogo"
        && !tipo.IsInterface
        && !tipo.Name.EndsWith("Entrada", StringComparison.Ordinal)
        && !tipo.Name.Contains("DeAdministracion", StringComparison.Ordinal)
        && tipo.Name is not (nameof(ReferenciaDeArchivoDigital) or nameof(ArchivoSubido) or nameof(ClaveDeIngresoEmitida) or nameof(PortadaServida)
            or nameof(ResultadoDeAlta) or nameof(ResultadoDeEscritura) or nameof(IngresoDeAlta) or nameof(ResultadoDeIngreso) or nameof(HistorialDeIngresos) or nameof(IngresoDeLaLista));

    [Fact]
    public void Los_modelos_publicos_de_consulta_no_llevan_ningun_campo_interno()
    {
        var infractores = Infractores(Aplicacion.GetTypes().Where(EsPublico));

        Assert.True(infractores.Count == 0, $"Estos modelos públicos del catálogo exponen un campo interno: {string.Join(", ", infractores)}.");
    }

    [Fact]
    public void Los_modelos_de_administracion_son_tipos_distintos_de_los_publicos()
    {
        var publicos = new[] { typeof(ResumenDeObra), typeof(EdicionDeObra), typeof(EdicionConsultada), typeof(DisponibilidadDeEdicion) };
        var administracion = new[] { typeof(ObraDeAdministracion), typeof(EdicionDeAdministracion), typeof(LicenciaDeEdicionDeAdministracion), typeof(ArchivoDeEdicionDeAdministracion) };

        Assert.Empty(publicos.Intersect(administracion));
        Assert.Contains(typeof(EdicionDeAdministracion).GetProperties(), p => p.Name == nameof(EdicionDeAdministracion.Licencia));
        Assert.DoesNotContain(typeof(EdicionDeObra).GetProperties(), p => p.Name.Contains("Licencia", StringComparison.Ordinal));
        Assert.DoesNotContain(typeof(ResumenDeObra).GetProperties(), p => p.Name.Contains("Version", StringComparison.Ordinal));
    }

    [Fact]
    public void La_regla_de_campos_internos_detecta_un_modelo_publico_que_los_expone()
    {
        var campos = Infractores([typeof(ModeloQueFiltraElTitular), typeof(ModeloQueFiltraElRegistroPendiente)]);

        Assert.Equal(2, campos.Count);
    }

    /// <summary>
    /// Los casos de uso de la administración del catálogo (CAT-14, CAT-23, AGENTS.md §5): publicar, editar, dar de baja, subir archivos, ingresar mercadería y leer la administración son solo de la administración central y la
    /// Aplicación lo comprueba en <b>cada</b> caso de uso con el <c>AutorizadorDelCatalogo</c>. Si uno nuevo no lo usa, esta prueba falla.
    /// </summary>
    private static readonly string[] CasosDeUsoDeAdministracion =
    [
        "RegistrarObra", "RegistrarEdicion", "EditarObra", "EditarEdicion", "DarDeBajaObra", "DarDeBajaEdicion", "RetirarEdicionDigital", "SubirArchivo",
        "EmitirClaveDeIngreso", "RegistrarIngresoDeMercaderia", "ReintentarIngresoPendiente", "ConciliarIngresoPendiente", "ListarIngresos", "LecturasDeAdministracion",
    ];

    [Fact]
    public void Cada_caso_de_uso_de_administracion_del_catalogo_depende_del_autorizador()
    {
        var interno = Aplicacion.GetTypes().Where(t => t.Namespace == "BabelHub.Ecommerce.Application.Catalogo.Interno").ToList();

        foreach (var nombre in CasosDeUsoDeAdministracion)
        {
            var tipo = interno.SingleOrDefault(t => t.Name == nombre);
            Assert.True(tipo is not null, $"Falta el caso de uso {nombre} del catálogo.");
            Assert.True(
                DependeDelAutorizador(tipo),
                $"El caso de uso de administración {nombre} no depende de AutorizadorDelCatalogo: toda operación de administración comprueba el rol en la Aplicación.");
        }
    }


    /// <summary>Los únicos casos de uso de Interno que no comprueban el rol: pasos internos que solo llama otro caso de uso ya autorizado.</summary>
    private static readonly string[] SinAutorizadorPorDiseno = ["MarcarResultadoDeIngreso"];

    [Fact]
    public void Todo_caso_de_uso_nuevo_de_Interno_comprueba_el_rol_salvo_los_pasos_internos_de_la_lista()
    {
        var casos = Aplicacion.GetTypes()
            .Where(t => t.Namespace == "BabelHub.Ecommerce.Application.Catalogo.Interno" && t is { IsClass: true, IsAbstract: false }
                && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition().Name.StartsWith("ICasoDeUso", StringComparison.Ordinal)))
            .ToList();

        Assert.NotEmpty(casos);
        var sinRol = casos.Where(t => !DependeDelAutorizador(t) && !SinAutorizadorPorDiseno.Contains(t.Name)).Select(t => t.Name).ToList();
        Assert.True(sinRol.Count == 0, $"Estos casos de uso del catálogo no comprueban el rol de administración central: {string.Join(", ", sinRol)}.");
    }
    [Fact]
    public void La_regla_del_autorizador_detecta_un_caso_de_uso_que_no_lo_usa()
    {
        Assert.False(DependeDelAutorizador(typeof(CasoDeUsoSinAutorizador)));
    }

    private static bool DependeDelAutorizador(Type tipo) =>
        tipo.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SelectMany(c => c.GetParameters()).Any(p => p.ParameterType.Name == "AutorizadorDelCatalogo");

    private sealed class CasoDeUsoSinAutorizador(IDisposable otro)
    {
        public IDisposable Otro { get; } = otro;
    }

    private sealed record ModeloQueFiltraElTitular(string Titulo, string TitularDeDerechos);

    private sealed record ModeloQueFiltraElRegistroPendiente(Guid EdicionId, bool RegistroPendiente);

    /// <summary>La regla misma, compartida por la prueba real y la que comprueba que detecta: las propiedades públicas de los tipos dados con un fragmento interno.</summary>
    private static List<string> Infractores(IEnumerable<Type> tipos) =>
        tipos.SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(p => FragmentosInternos.Any(f => p.Name.Contains(f, StringComparison.Ordinal)))
            .Select(p => $"{t.Name}.{p.Name}")).ToList();
}
