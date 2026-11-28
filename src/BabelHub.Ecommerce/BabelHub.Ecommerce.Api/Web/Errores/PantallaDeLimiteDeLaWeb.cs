using System.Text;
using System.Text.Encodings.Web;
using BabelHub.Ecommerce.Api.Biblioteca;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Shared.Errores;

namespace BabelHub.Ecommerce.Api.Web.Errores;

/// <summary>
/// La pantalla de un límite de uso para quien navega (WEB-24, SEG-18): el motivo y la espera en español, con el texto de <see cref="TraductorDeErrores"/>. Es una página fija y barata, sin consultar la sesión, el menú ni ningún módulo (se muestra justo cuando
/// hay que ahorrar trabajo), sin guiones ni estilos en línea y sin ningún secreto. Un envío de formulario no se repite solo: se explica cómo volver a él. Una integración o htmx siguen recibiendo el <c>application/problem+json</c>.
/// </summary>
internal sealed class PantallaDeLimiteDeLaWeb : IPantallaDeLimite
{
    private static readonly HtmlEncoder Codificador = HtmlEncoder.Create(System.Text.Unicode.UnicodeRanges.All);

    public async Task<bool> Escribir(HttpContext contexto, RespuestaDeLimiteDto problema)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(problema);
        var solicitud = contexto.Request;
        if (contexto.Response.HasStarted || !PantallasDeBiblioteca.PrefiereHtml(solicitud) || solicitud.Headers.ContainsKey("HX-Request"))
        {
            return false;
        }

        var vista = TraductorDeErrores.Traducir(problema).Vista;
        var respuesta = contexto.Response;
        respuesta.Clear();
        respuesta.StatusCode = problema.Status;
        respuesta.ContentType = "text/html; charset=utf-8";
        respuesta.Headers.RetryAfter = problema.RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        respuesta.Headers.CacheControl = "no-store";
        await respuesta.WriteAsync(Pagina(solicitud, vista.Titulo, vista.Mensaje, problema), Encoding.UTF8, contexto.RequestAborted).ConfigureAwait(false);
        return true;
    }

    private static string Pagina(HttpRequest solicitud, string titulo, string? mensaje, RespuestaDeLimiteDto problema)
    {
        var tema = Temas.Validar(solicitud.Cookies[Temas.Cookie]) is { } valido ? $" data-theme=\"{valido}\"" : string.Empty;
        var salida = HttpMethods.IsGet(solicitud.Method) || HttpMethods.IsHead(solicitud.Method)
            ? $"<p class=\"mt-6\"><a class=\"btn btn-primary\" href=\"{Codificador.Encode(RutaDeReintento(solicitud))}\">Reintentar</a></p>"
            : "<p class=\"mt-4\">Lo que enviaste no se guardó. Cuando pase la espera, vuelve atrás con tu navegador para recuperar el formulario y envíalo de nuevo.</p>"
                + "<p class=\"mt-6\"><a class=\"btn btn-primary\" href=\"/\">Ir al inicio</a></p>";
        return $"""
            <!DOCTYPE html>
            <html lang="es-PE"{tema}>
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="robots" content="noindex">
            <title>{Codificador.Encode(titulo)} · BabelHub</title>
            <link rel="stylesheet" href="/css/app.css">
            </head>
            <body class="min-h-screen bg-base-100 text-base-content">
            <main class="mx-auto max-w-xl px-4 py-12">
            <h1 class="bh-subtitulo mb-4">{Codificador.Encode(titulo)}</h1>
            <p role="alert" class="alert alert-warning alert-soft items-start">{Codificador.Encode(mensaje ?? string.Empty)}</p>
            {salida}
            <details class="mt-6 text-sm"><summary class="cursor-pointer">{TextosDeInterfaz.Soporte}</summary><p>Código: <span class="font-mono">{Codificador.Encode(problema.Code)}</span></p><p>Seguimiento: <span class="font-mono">{Codificador.Encode(problema.TraceId ?? string.Empty)}</span></p></details>
            </main>
            </body>
            </html>
            """;
    }

    /// <summary>La misma dirección que se pidió, solo si es de este sitio: una que empiece por «//» o «/\» la leería el navegador como otro servidor.</summary>
    private static string RutaDeReintento(HttpRequest solicitud)
    {
        var ruta = solicitud.PathBase.ToUriComponent() + solicitud.Path.ToUriComponent() + solicitud.QueryString.ToUriComponent();
        return ruta.StartsWith('/') && !ruta.StartsWith("//", StringComparison.Ordinal) && !ruta.StartsWith("/\\", StringComparison.Ordinal) ? ruta : "/";
    }
}
