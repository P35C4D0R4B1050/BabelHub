namespace BabelHub.IntegrationTests.Plataforma;

/// <summary>
/// Cada servicio tiene su copia de los adaptadores de la plataforma y del Dominio de Auditoría (no comparten código, regla 5). Esta prueba de contrato
/// comprueba que las copias siguen siendo la misma salvo el nombre del servicio, para que una corrección no llegue a una sola.
/// </summary>
public sealed class CopiasDeAdaptadoresTests
{
    private static readonly string[] Archivos =
    [
        "Infrastructure/Plataforma/AdaptadoresBase.cs",
        // UnidadDeTrabajoPostgres.cs ya no es copia: la del Inventario fija el alcance de datos y ofrece la lectura coherente (inventario-fuentes T03 y T04).
        "Application/Plataforma/ConexionDeLaUnidadDeTrabajo.cs",
        "Application/Plataforma/PuertosBase.cs",
        "Application/Plataforma/FallaSegura.cs",
        "Application/Plataforma/DependenciasExternas.cs",
        "Application/Plataforma/DatosProhibidos.cs",
        "Application/Plataforma/AlcancesDeServicio.cs",
        "Application/Plataforma/EntradasDeIntegracion.cs",
        "Application/Plataforma/CasoDeUso.cs",
        "Application/Plataforma/ConstructorDeValidacion.cs",
        "Application/Plataforma/TrabajosDeFondo.cs",
        "Infrastructure/Plataforma/TrabajoDeUmbralesDeAlerta.cs",
        "Infrastructure/Plataforma/MotorDeLimitesLocal.cs",
        "Infrastructure/Plataforma/AlmacenDeEntradasProcesadas.cs",
        "Infrastructure/Plataforma/VerificadorDeFirmaHmac.cs",
        "Infrastructure/Plataforma/ClientesHttpDeServicio.cs",
        "Infrastructure/Plataforma/ConfiguracionDeSeguridad.cs",
        "Infrastructure/Plataforma/RegistroRedactado.cs",
        "Application/Plataforma/MotorDeLimitesNoDisponible.cs",
        "Api/Plataforma/ManejoDeErrores.cs",
        "Api/Plataforma/DenegacionesHttp.cs",
        "Api/Plataforma/RutaRegistrable.cs",
        "Application/Plataforma/AlcanceDeDatosDenegado.cs",
        "Api/Plataforma/LimitesDeUsoHttp.cs",
        "Api/Plataforma/CredencialDeServicio.cs",
        "Application/Plataforma/PasosDeRestauracion.cs",
        "Infrastructure/Plataforma/TrabajosDeFondoPostgres.cs",
        "Infrastructure/Plataforma/LatidoDeLaBase.cs",
        "Api/Plataforma/ModoDeArranque.cs",
        "Infrastructure/Migracion/MigradorDeLaBase.cs",
        "Api/Plataforma/SaludHttp.cs",
        "Domain/Auditoria/DetalleSeguro.cs",
        "Domain/Auditoria/CatalogoDeAcciones.cs",
        "Domain/Auditoria/RegistroDeAuditoria.cs",
        "Domain/Auditoria/PoliticaDeAnonimizacion.cs",
        "Domain/Auditoria/AlertaDeSeguridad.cs",
        "Domain/Auditoria/AcumuladoDeLimite.cs",
        "Application/Auditoria/AccionAuditable.cs",
        "Application/Auditoria/SolicitudDeRegistro.cs",
        "Application/Auditoria/Interno/ConstructorDeRegistros.cs",
        "Application/Auditoria/RegistroAuditado.cs",
        "Application/Auditoria/ContratosDeAlertas.cs",
        "Application/Auditoria/ContratosDeConsulta.cs",
        "Application/Auditoria/AccionesAuditables.StockCatalogoYFuentes.cs",
        "Application/Auditoria/Interno/CatalogoDeAccionesDeAuditoria.cs",
        "Application/Auditoria/Interno/CatalogoDeAccionesDeAuditoria.StockCatalogoYFuentes.cs",
        "Application/Auditoria/Interno/ConversionDeRegistros.cs",
        "Application/Auditoria/AccionesAuditables.Operaciones.cs",
        "Application/Auditoria/Interno/CatalogoDeAccionesDeAuditoria.Operaciones.cs",
        "Application/Auditoria/AccionesAuditables.IdentidadYOtrosModulos.cs",
        "Application/Auditoria/Interno/CatalogoDeAccionesDeAuditoria.IdentidadYOtrosModulos.cs",
        "Application/Auditoria/AccionesAuditables.EventosDeSeguridad.cs",
        "Application/Auditoria/Interno/CatalogoDeAccionesDeAuditoria.EventosDeSeguridad.cs",
        "Application/Auditoria/Interno/DenegacionDeAccesoDeAplicacion.cs",
        "Application/Auditoria/AccionesAuditables.AvisosYOrigenReenviado.cs",
        "Application/Auditoria/Interno/CatalogoDeAccionesDeAuditoria.AvisosYOrigenReenviado.cs",
        "Application/Auditoria/Interno/CatalogoDeAccionesDeAuditoria.TiposDeObjeto.cs",
        "Application/Auditoria/Interno/AlertasDeAuditoria.cs",
        "Application/Auditoria/Interno/PublicadorDeAlertas.cs",
        "Application/Auditoria/Interno/EventosDeSeguridadDePlataforma.cs",
        "Application/Auditoria/Interno/CursoresYFiltrosDeConsulta.cs",
        "Application/Auditoria/AccionesAuditables.AlertasYDepuracion.cs",
        "Application/Auditoria/Interno/CatalogoDeAccionesDeAuditoria.AlertasYDepuracion.cs",
        "Application/Auditoria/Interno/DepurarAuditoria.cs",
        "Application/Auditoria/IntegracionesDeAuditoria.cs",
        "Infrastructure/Auditoria/DefinicionDeAuditoria.cs",
        "Application/Auditoria/Interno/CerrarVentanasDeLimite.cs",
        "Infrastructure/Auditoria/RegistrosPostgres.cs",
        "Infrastructure/Auditoria/AlertasPostgres.cs",
        "Infrastructure/Auditoria/LimitesYDepuracionPostgres.cs",
        "Infrastructure/Auditoria/ClavesDeCursorDelEntorno.cs",
        "Infrastructure/Auditoria/TrabajosDeFondoDeAuditoria.cs",
    ];

    [Fact]
    public void CadaCopiaDelInventario_EsLaMismaQueLaDelECommerceSalvoElNombreDelServicio()
    {
        var raiz = BuscarRaiz();
        var distintos = Archivos.Select(ruta => Diferencia(raiz, ruta)).OfType<string>().ToList();

        Assert.True(Archivos.Length > 0, "No hay copias que comparar.");
        Assert.True(distintos.Count == 0, $"{distintos.Count} copia(s) que ya no coinciden:\n" + string.Join('\n', distintos));
    }

    /// <summary>En qué difieren las dos copias de un archivo (la primera línea distinta), o nulo si son la misma.</summary>
    private static string? Diferencia(string raiz, string ruta)
    {
        string[] ecommerce, inventario;
        try
        {
            ecommerce = Normalizar(Leer(raiz, "Ecommerce", ruta)).Split('\n');
            inventario = Normalizar(Leer(raiz, "Inventario", ruta)).Split('\n');
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return $"{ruta}: falta una de las dos copias ({error.Message})";
        }

        if (ecommerce.SequenceEqual(inventario, StringComparer.Ordinal))
        {
            return null;
        }

        var linea = 0;
        while (linea < ecommerce.Length && linea < inventario.Length && ecommerce[linea] == inventario[linea])
        {
            linea++;
        }

        return $"{ruta}, línea {linea + 1}: E-commerce «{ecommerce.ElementAtOrDefault(linea) ?? "(fin)"}» / Inventario «{inventario.ElementAtOrDefault(linea) ?? "(fin)"}»";
    }

    private static string Leer(string raiz, string servicio, string ruta)
    {
        var capa = ruta[..ruta.IndexOf('/', StringComparison.Ordinal)];
        var resto = ruta[(ruta.IndexOf('/', StringComparison.Ordinal) + 1)..];
        return File.ReadAllText(Path.Combine(raiz, "src", $"BabelHub.{servicio}", $"BabelHub.{servicio}.{capa}", resto.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static string Normalizar(string texto) =>
        texto.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("BabelHub.Ecommerce", "BabelHub.Servicio", StringComparison.Ordinal)
            .Replace("BabelHub.Inventario", "BabelHub.Servicio", StringComparison.Ordinal);

    private static string BuscarRaiz()
    {
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (directorio is not null && !File.Exists(Path.Combine(directorio.FullName, "AGENTS.md")))
        {
            directorio = directorio.Parent;
        }

        return directorio?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
