namespace BabelHub.Ecommerce.Domain.Catalogo;

/// <summary>
/// Los datos adicionales y opcionales de una edición (<c>web-ficha-ampliada</c>, sección 5): idioma, año y colección en cualquiera; páginas, encuadernación, alto, ancho y peso solo en la impresa.
/// Un texto se recorta y vacío no existe. <see cref="Validar"/> devuelve los nombres de los campos que no cumplen.
/// </summary>
public sealed record DatosDeEdicion(
    int? Paginas = null,
    string? Encuadernacion = null,
    decimal? AltoCm = null,
    decimal? AnchoCm = null,
    int? PesoG = null,
    string? Idioma = null,
    int? Anio = null,
    string? Coleccion = null)
{
    public const int MaximoDePaginas = 5000;
    public const int LargoMaximoDeLaEncuadernacion = 40;
    public const decimal MedidaMinima = 1.0m;
    public const decimal MedidaMaxima = 100.0m;
    public const int PesoMaximo = 20000;
    public const int LargoMaximoDelIdioma = 40;
    public const int AnioMinimo = 1450;
    public const int LargoMaximoDeLaColeccion = 100;

    public static DatosDeEdicion Vacios { get; } = new();

    public bool EstaVacio => Equals(Vacios);

    /// <summary>Los textos recortados; uno que queda vacío no existe.</summary>
    public DatosDeEdicion Normalizar() => this with
    {
        Encuadernacion = Recortar(Encuadernacion),
        Idioma = Recortar(Idioma),
        Coleccion = Recortar(Coleccion),
    };

    /// <summary>Los campos que no cumplen los límites (FIC-02) o que una digital no admite (FIC-03). El año máximo es el actual de Lima más uno.</summary>
    public IReadOnlyList<string> Validar(bool esDigital, int anioMaximo)
    {
        var invalidos = new List<string>();
        void Exigir(bool cumple, string campo)
        {
            if (!cumple)
            {
                invalidos.Add(campo);
            }
        }

        Exigir(Paginas is null || (!esDigital && Paginas is >= 1 and <= MaximoDePaginas), "paginas");
        Exigir(Encuadernacion is null || (!esDigital && TextoValido(Encuadernacion, LargoMaximoDeLaEncuadernacion)), "encuadernacion");
        Exigir(AltoCm is null ? AnchoCm is null : !esDigital && MedidaValida(AltoCm.Value), "altoCm");
        Exigir(AnchoCm is null ? AltoCm is null : !esDigital && MedidaValida(AnchoCm.Value), "anchoCm");
        Exigir(PesoG is null || (!esDigital && PesoG is >= 1 and <= PesoMaximo), "pesoG");
        Exigir(Idioma is null || TextoValido(Idioma, LargoMaximoDelIdioma), "idioma");
        Exigir(Anio is null || (Anio >= AnioMinimo && Anio <= anioMaximo), "anio");
        Exigir(Coleccion is null || TextoValido(Coleccion, LargoMaximoDeLaColeccion), "coleccion");
        return invalidos;
    }

    /// <summary>Los nombres de los datos que difieren de <paramref name="otros"/> (para la auditoría, FIC-04).</summary>
    public IReadOnlyList<string> CamposDistintos(DatosDeEdicion otros)
    {
        ArgumentNullException.ThrowIfNull(otros);
        var campos = new List<string>();
        void Comparar(bool igual, string campo)
        {
            if (!igual)
            {
                campos.Add(campo);
            }
        }

        Comparar(Paginas == otros.Paginas, "paginas");
        Comparar(Encuadernacion == otros.Encuadernacion, "encuadernacion");
        Comparar(AltoCm == otros.AltoCm, "altoCm");
        Comparar(AnchoCm == otros.AnchoCm, "anchoCm");
        Comparar(PesoG == otros.PesoG, "pesoG");
        Comparar(Idioma == otros.Idioma, "idioma");
        Comparar(Anio == otros.Anio, "anio");
        Comparar(Coleccion == otros.Coleccion, "coleccion");
        return campos;
    }

    /// <summary>Estos datos con los vacíos tomados de <paramref name="declarados"/>; lo registrado no cambia (CIN-22, CIN-23). Las medidas solo se completan si faltan las dos.</summary>
    public DatosDeEdicion CompletarCon(DatosDeEdicion declarados)
    {
        ArgumentNullException.ThrowIfNull(declarados);
        var sinMedidas = AltoCm is null && AnchoCm is null;
        return new DatosDeEdicion(
            Paginas ?? declarados.Paginas,
            Encuadernacion ?? declarados.Encuadernacion,
            sinMedidas ? declarados.AltoCm : AltoCm,
            sinMedidas ? declarados.AnchoCm : AnchoCm,
            PesoG ?? declarados.PesoG,
            Idioma ?? declarados.Idioma,
            Anio ?? declarados.Anio,
            Coleccion ?? declarados.Coleccion);
    }

    /// <summary>Solo lo que admite una digital: idioma, año y colección.</summary>
    public DatosDeEdicion SinDatosFisicos() => new(Idioma: Idioma, Anio: Anio, Coleccion: Coleccion);

    private static string? Recortar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static bool MedidaValida(decimal medida) => medida >= MedidaMinima && medida <= MedidaMaxima && decimal.Round(medida, 1) == medida;

    /// <summary>Sin caracteres de control, saltos de línea ni de dirección de texto.</summary>
    private static bool TextoValido(string texto, int largoMaximo) =>
        texto.Length <= largoMaximo
        && !texto.Any(c => char.IsControl(c) || c is (char)0x061C or (char)0x200E or (char)0x200F or (char)0x2028 or (char)0x2029 or (>= (char)0x202A and <= (char)0x202E) or (>= (char)0x2066 and <= (char)0x2069));
}
