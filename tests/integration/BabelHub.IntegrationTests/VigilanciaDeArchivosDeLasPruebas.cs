using System.Runtime.CompilerServices;

namespace BabelHub.IntegrationTests;

/// <summary>
/// Las pruebas levantan cientos de anfitriones en un solo proceso y cada uno vigila sus archivos (la configuración y la huella
/// <c>?v=…</c> de los archivos fijos). En Linux cada vigilancia consume una instancia de inotify, con un tope de 128 por usuario:
/// al agotarse, las pantallas responden 500. En este proceso se vigila por consulta periódica; los servicios desplegados no cambian.
/// </summary>
internal static class VigilanciaDeArchivosDeLasPruebas
{
#pragma warning disable CA2255 // Es un ensamblado de pruebas: la variable debe existir antes de que se cree el primer anfitrión.
    [ModuleInitializer]
    internal static void UsarConsultaPeriodica() =>
        Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "1");
#pragma warning restore CA2255
}
