using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace BabelHub.Ecommerce.Domain.Asistente;

/// <summary>Una obra del catálogo compacto (D02, D03): sin precio ni disponibilidad. Los campos ya están neutralizados cuando vienen de <see cref="CatalogoCompacto"/>.</summary>
public sealed record ObraCompacta(Guid ObraId, string Titulo, string Autor, string Categoria, string Descripcion);

/// <summary>
/// El catálogo compacto que va en el bloque de datos cacheado (D02): una línea JSON por obra (identificador, título, autor, categoría y descripción). Cada campo se
/// <b>neutraliza</b>: se normaliza como en D05 (sin controles ni saltos de línea), se quitan el delimitador del bloque (sin distinguir mayúsculas), <c>&lt;</c>,
/// <c>&gt;</c> y las marcas de cierre (<c>```</c>, <c>]]&gt;</c>, <c>--&gt;</c>). El texto no pasa de <see cref="MaximoDeCaracteres"/>: si se pasa, las descripciones se
/// recortan a <see cref="LargoDeDescripcionRecortada"/> y, si aún no cabe, quedan fuera las últimas obras; en ambos casos <see cref="Recortado"/> pide una alerta técnica.
/// </summary>
public sealed class CatalogoCompacto
{
    public const int MaximoDeCaracteres = 200_000;

    public const int LargoDeDescripcionRecortada = 200;

    /// <summary>Un delimitador aleatorio tiene al menos este largo (D02).</summary>
    public const int LargoMinimoDelDelimitador = 16;

    private static readonly string[] MarcasDeCierre = ["```", "]]>", "-->", "<", ">"];

    private static readonly JsonWriterOptions Opciones = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private CatalogoCompacto(string texto, IReadOnlyDictionary<Guid, ObraCompacta> obras, bool recortado, string delimitador)
    {
        Texto = texto;
        Obras = obras;
        Recortado = recortado;
        Delimitador = delimitador;
    }

    /// <summary>Las líneas JSON, sin el delimitador (lo pone quien arma el bloque).</summary>
    public string Texto { get; }

    /// <summary>Las obras incluidas, ya neutralizadas, por identificador.</summary>
    public IReadOnlyDictionary<Guid, ObraCompacta> Obras { get; }

    public bool Recortado { get; }

    public string Delimitador { get; }

    public static CatalogoCompacto Crear(IReadOnlyList<ObraCompacta> obras, string delimitador)
    {
        ArgumentNullException.ThrowIfNull(obras);
        if (string.IsNullOrWhiteSpace(delimitador) || delimitador.Length < LargoMinimoDelDelimitador)
        {
            throw new ArgumentException("El delimitador es aleatorio y tiene al menos 16 caracteres.", nameof(delimitador));
        }

        var neutralizadas = obras
            .Select(o => new ObraCompacta(o.ObraId, Neutralizar(o.Titulo, delimitador), Neutralizar(o.Autor, delimitador), Neutralizar(o.Categoria, delimitador), Neutralizar(o.Descripcion, delimitador)))
            .ToList();

        var completo = Serializar(neutralizadas, int.MaxValue);
        if (completo.Texto.Length <= MaximoDeCaracteres)
        {
            return new CatalogoCompacto(completo.Texto, completo.Incluidas, recortado: false, delimitador);
        }

        var recortadas = neutralizadas.Select(o => o with { Descripcion = Recortar(o.Descripcion, LargoDeDescripcionRecortada) }).ToList();
        var recorte = Serializar(recortadas, MaximoDeCaracteres);
        return new CatalogoCompacto(recorte.Texto, recorte.Incluidas, recortado: true, delimitador);
    }

    public override string ToString() => $"CatalogoCompacto {{ Obras = {Obras.Count}, Caracteres = {Texto.Length}, Recortado = {Recortado} }}";

    /// <summary>La neutralización de un campo de datos (D02), también para las preguntas previas y la consulta del bloque de cada consulta.</summary>
    public static string Neutralizar(string? valor, string delimitador)
    {
        var limpio = RedactorDeDatosPersonales.Normalizar(valor ?? string.Empty);
        string anterior;
        do
        {
            anterior = limpio;
            limpio = limpio.Replace(delimitador, string.Empty, StringComparison.OrdinalIgnoreCase);
            foreach (var marca in MarcasDeCierre)
            {
                limpio = limpio.Replace(marca, string.Empty, StringComparison.Ordinal);
            }
        }
        while (!string.Equals(anterior, limpio, StringComparison.Ordinal));

        return RedactorDeDatosPersonales.Normalizar(limpio);
    }

    private static (string Texto, IReadOnlyDictionary<Guid, ObraCompacta> Incluidas) Serializar(List<ObraCompacta> obras, int maximo)
    {
        var texto = new StringBuilder();
        var incluidas = new Dictionary<Guid, ObraCompacta>();
        foreach (var obra in obras)
        {
            var linea = Linea(obra);
            if (texto.Length + linea.Length + 1 > maximo)
            {
                break;
            }

            texto.Append(linea).Append('\n');
            incluidas[obra.ObraId] = obra;
        }

        return (texto.ToString(), incluidas);
    }

    private static string Linea(ObraCompacta obra)
    {
        using var memoria = new MemoryStream();
        using (var escritor = new Utf8JsonWriter(memoria, Opciones))
        {
            escritor.WriteStartObject();
            escritor.WriteString("id", obra.ObraId.ToString("D"));
            escritor.WriteString("titulo", obra.Titulo);
            escritor.WriteString("autor", obra.Autor);
            escritor.WriteString("categoria", obra.Categoria);
            escritor.WriteString("descripcion", obra.Descripcion);
            escritor.WriteEndObject();
        }

        return Encoding.UTF8.GetString(memoria.ToArray());
    }

    private static string Recortar(string texto, int maximo)
    {
        if (texto.Length <= maximo)
        {
            return texto;
        }

        var corte = maximo;
        if (char.IsHighSurrogate(texto[corte - 1]))
        {
            corte--;
        }

        return texto[..corte];
    }
}
