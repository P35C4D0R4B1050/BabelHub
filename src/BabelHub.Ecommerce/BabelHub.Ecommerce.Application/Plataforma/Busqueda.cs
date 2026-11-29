using BabelHub.Ecommerce.Domain.Plataforma;

namespace BabelHub.Ecommerce.Application.Plataforma;

/// <summary>Lo leído de un campo de búsqueda: el texto (nulo si no hay nada que buscar) o que pasa de su tope y no se busca (BUS-15).</summary>
public readonly record struct LecturaDeTextoBuscado(TextoBuscado? Texto, bool DemasiadoLargo);

/// <summary>
/// El texto de una búsqueda tal como lo usa cualquier módulo (<c>web-busqueda-en-listas</c> BUS-03, BUS-20): las reglas son de <c>TextoDeBusqueda</c> (Dominio de Plataforma). Recortado, nunca vacío, siempre literal y <b>nunca se
/// imprime</b> (BUS-23).
/// </summary>
public sealed class TextoBuscado
{
    private TextoBuscado(string valor, string comparable, string isbn, string? prefijoDeNumeroCorto, bool admiteSugerencias) =>
        (Valor, Comparable, Isbn, PrefijoDeNumeroCorto, AdmiteSugerencias) = (valor, comparable, isbn, prefijoDeNumeroCorto, admiteSugerencias);

    /// <summary>Lo escrito, sin los espacios de los extremos.</summary>
    public string Valor { get; }

    /// <summary>Sin tildes y en minúsculas, para comparar una parte de un título, un autor, una editorial, una sucursal o un nombre.</summary>
    public string Comparable { get; }

    /// <summary>El comienzo de ISBN sin guiones ni espacios; vacío si lo escrito no puede serlo (entonces no se busca por ISBN).</summary>
    public string Isbn { get; }

    /// <summary>El comienzo hexadecimal, en minúsculas, de un número corto de envío o devolución; nulo si lo escrito no puede serlo.</summary>
    public string? PrefijoDeNumeroCorto { get; }

    public bool AdmiteSugerencias { get; }

    /// <summary>Lee lo escrito; <paramref name="maximo"/> es <see cref="ReglasDeBusqueda.MaximoEnUsuarios"/> solo en Usuarios.</summary>
    public static LecturaDeTextoBuscado Leer(string? escrito, int maximo = ReglasDeBusqueda.MaximoDeCaracteres)
    {
        var lectura = TextoDeBusqueda.Leer(escrito, maximo);
        return new LecturaDeTextoBuscado(
            lectura.Texto is { } t ? new TextoBuscado(t.Valor, t.Comparable, t.Isbn, NumeroCorto.PrefijoDe(t), t.AdmiteSugerencias) : null,
            lectura.DemasiadoLargo);
    }

    /// <summary>La forma comparable de un dato, para las listas que se filtran en memoria.</summary>
    public static string Comparar(string? dato) => TextoDeBusqueda.Comparar(dato);

    /// <summary>Antepone «\» a los comodines de un patrón <c>LIKE</c> para que valgan como texto.</summary>
    public static string EscaparComodines(string texto) => TextoDeBusqueda.EscaparComodines(texto);

    public bool SeEncuentraEn(string? dato) => Comparar(dato).Contains(Comparable, StringComparison.Ordinal);

    public bool EsComienzoDeTexto(string? dato) => Comparar(dato).StartsWith(Comparable, StringComparison.Ordinal);

    public bool EsComienzoDeIsbn(string? isbn) =>
        Isbn.Length > 0 && TextoDeBusqueda.Leer(isbn, int.MaxValue).Texto is { } candidato && candidato.Isbn.StartsWith(Isbn, StringComparison.Ordinal);

    public bool EsComienzoDeNumero(string? numero) => numero is not null && numero.StartsWith(Valor, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => nameof(TextoBuscado);
}

/// <summary>Por qué una búsqueda no se hace (<c>web-busqueda-en-listas</c> BUS-15, BUS-17): el campo que está mal, sin repetir su valor, o un servicio necesario que no responde (nunca un resultado vacío ni parcial en su lugar).</summary>
public static class RechazosDeBusqueda
{
    public static ErrorDeAplicacion Campo(string campo, string clave) => new(CategoriaDeError.Validacion, "validacion-fallida", [new ErrorDeCampo(campo, clave)]);

    public static ErrorDeAplicacion ServicioNoDisponible() => new(CategoriaDeError.NoDisponible, "servicio-no-disponible");

    /// <summary>La clave del error de límite cuyo detalle trae la espera en segundos.</summary>
    public const string CampoDeEspera = "esperaEnSegundos";

    /// <summary>Un límite excedido con su espera (SEG-07).</summary>
    public static ErrorDeAplicacion LimiteExcedido(int esperaEnSegundos) =>
        new(CategoriaDeError.Limite, "limite-excedido", [new ErrorDeCampo(CampoDeEspera, esperaEnSegundos.ToString(System.Globalization.CultureInfo.InvariantCulture))]);
}

/// <summary>El número corto con el que las listas muestran un envío o una devolución, definido una sola vez.</summary>
public static class NumerosDeLista
{
    public static string Corto(Guid id) => NumeroCorto.De(id);
}

/// <summary>
/// Los topes de las búsquedas (<c>web-busqueda-en-listas</c> BUS-07, BUS-15), comprobados en la Aplicación también ante una petición directa. El cupo propio de las sugerencias es de <see cref="PoliticasDeLimite.SugerenciasPorUsuario"/> y
/// <see cref="PoliticasDeLimite.SugerenciasPorOrigen"/>.
/// </summary>
public static class ReglasDeBusqueda
{
    public const int MaximoDeCaracteres = TextoDeBusqueda.MaximoDeCaracteres;

    public const int MaximoEnUsuarios = TextoDeBusqueda.MaximoEnUsuarios;

    public const int MinimoParaSugerir = TextoDeBusqueda.MinimoParaSugerir;

    public const int MaximoDeSugerencias = 8;
}

/// <summary>Qué es una sugerencia (BUS-08). No hay ningún tipo de datos de personas.</summary>
public enum TipoDeSugerencia
{
    Titulo,
    Autor,
    Isbn,
    Sucursal,
    NumeroDePedido,
    NumeroDeTraslado,
    NumeroDeDevolucion,
}

/// <summary>Una sugerencia: elegirla equivale a escribir su texto y enviar la búsqueda.</summary>
public sealed record Sugerencia(TipoDeSugerencia Tipo, string Texto)
{
    /// <summary>Nunca imprime su texto: puede repetir lo escrito (BUS-23).</summary>
    public override string ToString() => $"{nameof(Sugerencia)} {{ Tipo = {Tipo} }}";
}

/// <summary>
/// Lo que se pide a quien es dueño de una lista: la clave de la lista, lo escrito (ya recortado, de 3 a 100 caracteres) y, en las pantallas que son de una sucursal o de una cuenta ajena, cuál muestra la pantalla; el dueño compara esa
/// sucursal con la del usuario.
/// </summary>
public sealed record PeticionDeSugerencias(string Lista, string Texto, string? SucursalDeLaPantalla = null, Guid? CuentaDeLaPantalla = null)
{
    public override string ToString() => $"{nameof(PeticionDeSugerencias)} {{ Lista = {Lista} }}";
}

/// <summary>
/// El puerto que implementa cada módulo dueño de listas con sugerencias (plan §4). <b>Primero comprueba el acceso a esa lista</b> (un rechazo se registra una sola vez, BUS-19) y devuelve solo lo suyo que quien pregunta ya ve en ella: sus
/// números o, en una biblioteca, sus títulos (BUS-21). Los títulos, autores e ISBN del catálogo y las sucursales los agrega la composición. Cada lista tiene a lo sumo un dueño.
/// </summary>
public interface IProveedorDeSugerencias
{
    /// <summary>Las claves de las listas de las que este módulo es dueño.</summary>
    IReadOnlyCollection<string> Listas { get; }

    Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(PeticionDeSugerencias peticion, CancellationToken cancelacion = default);
}
