using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BabelHub.Ecommerce.Application.Asistente.Interno;

namespace BabelHub.Ecommerce.Infrastructure.Asistente;

/// <summary>
/// La ayuda del asistente como recurso embebido y versionado (D10, ASI-21, ASI-22): solo se embebe <c>Ayuda/ayuda-del-asistente.md</c>, la versión publicada (un
/// borrador nunca entra al ensamblado). Formato: un título <c># …</c>, la línea <c>Publicada: AAAA-MM-DD</c> y secciones <c>## [id] Título</c>, cada una con su línea
/// <c>Pantalla: /ruta</c> (de la lista cerrada de enlaces) y sus párrafos. La versión es <c>fecha-huella</c>, con los 8 primeros hexadecimales del SHA-256 del
/// archivo; una prueba la compara con la versión de referencia, que solo cambia con la aprobación de la persona (T17). Un archivo mal formado impide arrancar.
/// </summary>
internal sealed class AyudaEmbebidaDelAsistente : IAyudaDelAsistente
{
    public const string NombreDelRecurso = "BabelHub.Ecommerce.Asistente.ayuda-del-asistente.md";

    private readonly Lazy<AyudaPublicada> _publicada = new(Cargar);

    public AyudaPublicada Publicada => _publicada.Value;

    private static AyudaPublicada Cargar()
    {
        using var flujo = typeof(AyudaEmbebidaDelAsistente).Assembly.GetManifestResourceStream(NombreDelRecurso)
            ?? throw new InvalidOperationException("Falta la ayuda publicada del asistente en el ensamblado.");
        using var memoria = new MemoryStream();
        flujo.CopyTo(memoria);
        return Leer(memoria.ToArray());
    }

    /// <summary>Lee la ayuda desde sus bytes (UTF-8); un formato inválido lanza <see cref="FormatException"/> sin repetir el contenido.</summary>
    internal static AyudaPublicada Leer(byte[] bytes)
    {
        var texto = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes).Replace("\r\n", "\n", StringComparison.Ordinal);
        var lineas = texto.Split('\n');
        var fecha = lineas.Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("Publicada:", StringComparison.Ordinal));
        if (fecha is null || !DateOnly.TryParseExact(fecha["Publicada:".Length..].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var publicada))
        {
            throw new FormatException("La ayuda del asistente no tiene la línea «Publicada: AAAA-MM-DD».");
        }

        var secciones = new List<SeccionDeAyuda>();
        for (var i = 0; i < lineas.Length; i++)
        {
            if (!lineas[i].StartsWith("## [", StringComparison.Ordinal))
            {
                continue;
            }

            var cierre = lineas[i].IndexOf(']', StringComparison.Ordinal);
            var id = cierre > 4 ? lineas[i][4..cierre] : string.Empty;
            var titulo = cierre > 0 ? lineas[i][(cierre + 1)..].Trim() : string.Empty;
            if (id.Length == 0 || !id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-') || titulo.Length == 0)
            {
                throw new FormatException($"La sección de la línea {i + 1} de la ayuda no tiene la forma «## [id] Título».");
            }

            if (i + 1 >= lineas.Length || !lineas[i + 1].StartsWith("Pantalla:", StringComparison.Ordinal))
            {
                throw new FormatException($"La sección «{id}» de la ayuda no tiene su línea «Pantalla: /ruta».");
            }

            var pantalla = lineas[i + 1]["Pantalla:".Length..].Trim();
            if (EnlacesDelAsistente.PorRuta(pantalla) is null)
            {
                throw new FormatException($"La pantalla de la sección «{id}» de la ayuda no está en la lista cerrada de enlaces.");
            }

            var parrafos = lineas.Skip(i + 2).TakeWhile(l => !l.StartsWith("## ", StringComparison.Ordinal)).Select(l => l.Trim()).Where(l => l.Length > 0);
            var cuerpo = string.Join("\n", parrafos);
            if (cuerpo.Length == 0)
            {
                throw new FormatException($"La sección «{id}» de la ayuda está vacía.");
            }

            if (secciones.Any(s => s.Id == id))
            {
                throw new FormatException($"La sección «{id}» de la ayuda está repetida.");
            }

            secciones.Add(new SeccionDeAyuda(id, titulo, cuerpo, pantalla));
        }

        if (secciones.Count == 0)
        {
            throw new FormatException("La ayuda del asistente no tiene secciones.");
        }

        var huella = Convert.ToHexStringLower(SHA256.HashData(bytes))[..8];
        return new AyudaPublicada($"{publicada:yyyy-MM-dd}-{huella}", texto, secciones);
    }
}
