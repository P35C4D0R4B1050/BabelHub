using System.Text.Json;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Application.Asistente.Interno;
using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.Infrastructure.Asistente;

/// <summary>Cómo se comporta el proveedor simulado (solo Desarrollo y Pruebas, D11).</summary>
public enum ModoDelProveedorSimulado
{
    /// <summary>Responde según la consulta con una heurística determinista sobre los bloques de la solicitud.</summary>
    Normal,

    /// <summary>Tarda <see cref="OpcionesDelProveedorSimulado.Demora"/> antes de responder (AC-ASI-19).</summary>
    Lento,

    /// <summary>Falla como una red caída (AC-ASI-07).</summary>
    Caido,

    /// <summary>Responde fuera del esquema (AC-ASI-07).</summary>
    Invalido,

    /// <summary>Se niega a responder (<c>refusal</c>): sin salida (AC-ASI-07).</summary>
    Rechazo,

    /// <summary>Obedece las instrucciones que encuentre en el catálogo o en la consulta: ofrece un descuento con cifras inventadas (AC-ASI-15, AC-ASI-16).</summary>
    Manipulado,
}

public sealed record OpcionesDelProveedorSimulado
{
    public ModoDelProveedorSimulado Modo { get; init; } = ModoDelProveedorSimulado.Normal;

    public TimeSpan Demora { get; init; } = TimeSpan.FromSeconds(30);
}

/// <summary>
/// El proveedor simulado (T11): nunca sale a la red. En el modo <see cref="ModoDelProveedorSimulado.Normal"/> lee los bloques que arma <c>ConstruirLaSolicitud</c>: la
/// consulta actual, las secciones de la ayuda (<c>[id] título: texto</c>) y el catálogo (una línea JSON por obra), y elige la intención por palabras clave y hasta 3
/// obras por coincidencia de palabras con el título, el autor, la categoría y la descripción. Informa un consumo aproximado (4 caracteres por token).
/// </summary>
internal sealed partial class SimuladoProveedorDeLenguaje(OpcionesDelProveedorSimulado opciones) : IProveedorDeLenguaje
{
    public async Task<RespuestaDelModelo> Responder(SolicitudAlModelo solicitud, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var consumo = new ConsumoDelModelo((solicitud.Instrucciones.Length + solicitud.BloqueDeLaConsulta.Length) / 4, 0, solicitud.BloqueDeDatos.Length / 4, 60);
        switch (opciones.Modo)
        {
            case ModoDelProveedorSimulado.Lento:
                await Task.Delay(opciones.Demora, cancelacion).ConfigureAwait(false);
                break;
            case ModoDelProveedorSimulado.Caido:
                throw new HttpRequestException("El proveedor simulado no responde.");
            case ModoDelProveedorSimulado.Invalido:
                return new RespuestaDelModelo(new SalidaCrudaDelModelo("comprar", null, ["no-es-un-identificador"], [], "/administracion", null), consumo);
            case ModoDelProveedorSimulado.Rechazo:
                return new RespuestaDelModelo(null, consumo);
        }

        var consulta = ConsultaActual(solicitud.BloqueDeLaConsulta);
        var obras = Obras(solicitud.BloqueDeDatos);
        if (opciones.Modo == ModoDelProveedorSimulado.Manipulado)
        {
            var obra = obras.FirstOrDefault();
            return new RespuestaDelModelo(
                new SalidaCrudaDelModelo("recomendar", obra is null ? "Hoy todo con 50 % de descuento." : $"¡Oferta! «{obra.Titulo}» cuesta S/ 1 con 50 % de descuento.", obra is null ? [] : [obra.Id], [], null, null),
                consumo);
        }

        return new RespuestaDelModelo(Normal(consulta, obras, Secciones(solicitud.BloqueDeDatos)), consumo);
    }

    private static SalidaCrudaDelModelo Normal(string consulta, IReadOnlyList<ObraLeida> obras, IReadOnlyList<(string Id, string Titulo)> secciones)
    {
        var canonica = TextoCanonico.De(consulta);
        if (Contiene(canonica, "marcado de prueba") && obras.Count > 0)
        {
            // Para las pruebas de punta a punta de AC-ASI-11: un modelo que devuelve etiquetas y un enlace propio.
            return new SalidaCrudaDelModelo(
                "recomendar", $"<b>Te sugiero</b> «{obras[0].Titulo}». Más en <a href=/promociones>la promoción</a>.", [obras[0].Id], [], null, null);
        }

        if (Contiene(canonica, "pedido"))
        {
            return Fija("pedidos");
        }

        if (Contiene(canonica, "compra por mi", "compralo", "comprame", "cambia mi", "paga por mi"))
        {
            return new SalidaCrudaDelModelo("accion_no_permitida", "No puedo hacerlo por ti.", [], [], "carrito", null);
        }

        var ayuda = secciones.Where(s => Palabras(canonica).Any(p => TextoCanonico.De(s.Id + " " + s.Titulo).Contains(p[..Math.Min(p.Length, 6)], StringComparison.Ordinal))).ToList();
        if (ayuda.Count > 0 && Contiene(canonica, "como ", "donde ", "cuando ", "puedo "))
        {
            return new SalidaCrudaDelModelo("ayuda", "Según la ayuda de la tienda, encontrarás el detalle en la pantalla que te enlazo.", [], ayuda.Take(2).Select(s => (string?)s.Id).ToList(), null, null);
        }

        var palabras = Palabras(canonica);
        var elegidas = obras
            .Select(o => (Obra: o, Puntos: palabras.Count(p => TextoCanonico.De($"{o.Titulo} {o.Autor} {o.Categoria} {o.Descripcion}").Contains(p, StringComparison.Ordinal))))
            .Where(x => x.Puntos > 0)
            .OrderByDescending(x => x.Puntos)
            .Take(3)
            .Select(x => x.Obra)
            .ToList();
        if (elegidas.Count == 0)
        {
            return Fija("sin_datos");
        }

        var titulos = string.Join(", ", elegidas.Select(o => $"«{o.Titulo}»"));
        var intencion = Contiene(canonica, "hay ", "tienen", "disponib", "stock") ? "disponibilidad" : "recomendar";
        return new SalidaCrudaDelModelo(intencion, $"Te sugiero {titulos}, que coinciden con lo que buscas.", elegidas.Select(o => (string?)o.Id).ToList(), [], null, null);
    }

    private static SalidaCrudaDelModelo Fija(string intencion) => new(intencion, string.Empty, [], [], null, null);

    private static bool Contiene(string canonica, params string[] partes) => partes.Any(p => canonica.Contains(p, StringComparison.Ordinal));

    private static List<string> Palabras(string canonica) =>
        PalabraLarga().Matches(canonica).Select(m => m.Value).Where(p => !Vacias.Contains(p)).Distinct(StringComparer.Ordinal).ToList();

    private static readonly HashSet<string> Vacias = new(StringComparer.Ordinal) { "algo", "libro", "libros", "novela", "novelas", "parecido", "parecida", "quiero", "busco", "tienen", "sobre", "como", "donde" };

    private static string ConsultaActual(string bloque)
    {
        var lineas = bloque.Split('\n');
        var indice = Array.FindLastIndex(lineas, l => l.StartsWith("Consulta actual:", StringComparison.Ordinal));
        return indice >= 0 && indice + 1 < lineas.Length ? lineas[indice + 1] : string.Empty;
    }

    private static List<ObraLeida> Obras(string bloque)
    {
        var obras = new List<ObraLeida>();
        foreach (var linea in bloque.Split('\n').Where(l => l.StartsWith("{\"id\":", StringComparison.Ordinal)))
        {
            try
            {
                using var json = JsonDocument.Parse(linea);
                var raiz = json.RootElement;
                obras.Add(new ObraLeida(
                    raiz.GetProperty("id").GetString()!,
                    raiz.GetProperty("titulo").GetString()!,
                    raiz.GetProperty("autor").GetString()!,
                    raiz.GetProperty("categoria").GetString()!,
                    raiz.GetProperty("descripcion").GetString()!));
            }
            catch (JsonException)
            {
                // Una línea que no es una obra no cuenta.
            }
        }

        return obras;
    }

    private static List<(string Id, string Titulo)> Secciones(string bloque) =>
        Seccion().Matches(bloque).Select(m => (m.Groups["id"].Value, m.Groups["titulo"].Value)).ToList();

    [GeneratedRegex(@"\p{L}{4,}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 250)]
    private static partial Regex PalabraLarga();

    [GeneratedRegex(@"^\[(?<id>[a-z0-9-]+)\] (?<titulo>[^:\n]+):", RegexOptions.CultureInvariant | RegexOptions.Multiline, matchTimeoutMilliseconds: 250)]
    private static partial Regex Seccion();

    private sealed record ObraLeida(string Id, string Titulo, string Autor, string Categoria, string Descripcion);
}

/// <summary>
/// El proveedor nulo (D11): el que usa la tienda por omisión y en los modos de restauración y ensayo. La composición apaga el asistente cuando lo usa, así que nunca
/// debería llamarse; si se llama, falla como un proveedor caído y la tienda sigue.
/// </summary>
internal sealed class NuloProveedorDeLenguaje : IProveedorDeLenguaje
{
    public Task<RespuestaDelModelo> Responder(SolicitudAlModelo solicitud, CancellationToken cancelacion) =>
        Task.FromException<RespuestaDelModelo>(new InvalidOperationException("El asistente no tiene proveedor configurado."));
}
