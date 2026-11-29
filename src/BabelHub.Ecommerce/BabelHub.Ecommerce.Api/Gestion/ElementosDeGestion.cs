using System.Globalization;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.Ecommerce.Api.Gestion;

/// <summary>Los textos comunes de las pantallas de gestión.</summary>
public static class TextosDeGestion
{
    public const string TituloNoDisponible = "Título no disponible";

    public const string NoDisponible = "No disponible";

    /// <summary>El número visible de un traslado (TR-0042).</summary>
    public static string Numero(long? numero) => numero is { } n ? "TR-" + n.ToString("0000", CultureInfo.InvariantCulture) : "Traslado sin número";

    /// <summary>Distingue una edición cuyo título no se conoce.</summary>
    public static string IdentificadorCorto(Guid id) => id.ToString("N")[..8].ToUpperInvariant();

    /// <summary>El título de un libro o, si no se conoce, el aviso con el identificador que lo distingue.</summary>
    public static string Titulo(LibroEnPantalla libro)
    {
        ArgumentNullException.ThrowIfNull(libro);
        return libro.Ficha?.Titulo ?? $"{TituloNoDisponible} ({IdentificadorCorto(libro.EdicionId)})";
    }

    /// <summary>La cifra de un bloque o, sin dato, por qué falta: nunca un cero inventado (PNL-23); con un límite de uso, cuánto esperar.</summary>
    public static string Cifra<T>(BloqueDePantalla<T> bloque, Func<T, int> valor)
    {
        ArgumentNullException.ThrowIfNull(bloque);
        ArgumentNullException.ThrowIfNull(valor);
        return bloque.Estado switch
        {
            EstadoDeBloque.Disponible => valor(bloque.Valor).ToString(CultureInfo.InvariantCulture),
            EstadoDeBloque.Limitado => $"Vuelve en {bloque.EsperaEnSegundos?.ToString(CultureInfo.InvariantCulture)} segundos",
            _ => NoDisponible,
        };
    }

    /// <summary>El nombre de la sucursal o, si su fuente no respondió, su código.</summary>
    public static string Nombre(SucursalEnPantalla sucursal)
    {
        ArgumentNullException.ThrowIfNull(sucursal);
        return sucursal.Nombre ?? sucursal.Codigo;
    }
}

/// <summary>Un bloque de una pantalla que no trae su dato: dice cuál y, si hay un límite de uso, cuánto esperar (PNL-23, WEB-24).</summary>
public sealed record AvisoDeBloque(string Parte, EstadoDeBloque Estado, int? EsperaEnSegundos, string RutaDeReintento)
{
    public static AvisoDeBloque De<T>(BloqueDePantalla<T> bloque, string parte, string rutaDeReintento)
    {
        ArgumentNullException.ThrowIfNull(bloque);
        return new AvisoDeBloque(parte, bloque.Estado, bloque.EsperaEnSegundos, rutaDeReintento);
    }

    public EstadoVista Vista => Estado == EstadoDeBloque.Limitado
        ? new EstadoVista
        {
            Estado = EstadoDePantalla.Error,
            Titulo = $"{Parte}: demasiadas solicitudes",
            Mensaje = EsperaEnSegundos is { } s ? $"Vuelve a intentarlo en {s.ToString(CultureInfo.InvariantCulture)} segundos." : "Vuelve a intentarlo en unos minutos.",
            RutaDeReintento = RutaDeReintento,
        }
        : EstadoVista.ServicioNoDisponible($"{Parte}: no disponible ahora.", RutaDeReintento);
}

/// <summary>El desenlace de una escritura que no se aplicó o no se sabe, con el sitio donde comprobarlo antes de repetirla (PNL-24, PNL-29).</summary>
public sealed record AvisoDeEscritura(RechazoEnPantalla? Rechazo, bool SinConfirmar, string DondeComprobar);

/// <summary>Cómo fue una búsqueda y qué se ve quitando su texto, para su aviso.</summary>
public sealed record AvisoDeBusqueda(EstadoDeLaBusqueda Estado, string QueSeVeSinTexto);

/// <summary>La paginación de una tabla: la ruta, sus filtros vigentes y el nombre del parámetro de página.</summary>
public sealed record PaginacionDeGestion(string Ruta, IReadOnlyList<KeyValuePair<string, string?>> Filtros, int Pagina, int Tamano, int Total, string Parametro = "pagina", string Etiqueta = "Paginación")
{
    public int TotalDePaginas => Math.Max(1, (int)Math.Ceiling(Total / (double)Math.Max(1, Tamano)));

    public string RutaDe(int pagina)
    {
        var partes = Filtros
            .Where(f => !string.IsNullOrEmpty(f.Value))
            .Select(f => $"{f.Key}={Uri.EscapeDataString(f.Value!)}")
            .Concat(pagina > 1 ? [$"{Parametro}={pagina.ToString(CultureInfo.InvariantCulture)}"] : [])
            .ToList();
        return partes.Count == 0 ? Ruta : Ruta + "?" + string.Join('&', partes);
    }
}
