using System.Text;
using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.Application.Asistente.Interno;

/// <summary>Lo que va al modelo de una consulta, ya redactado (D05): la consulta, las preguntas previas y las obras previas.</summary>
internal sealed record ConsultaRedactada(string Texto, IReadOnlyList<string> Previas, IReadOnlyList<Guid> ObrasPrevias)
{
    public override string ToString() => $"ConsultaRedactada {{ Previas = {Previas.Count}, ObrasPrevias = {ObrasPrevias.Count} }}";
}

/// <summary>La solicitud armada y el delimitador de su bloque de consulta (el detector de filtración busca los dos delimitadores en la salida).</summary>
internal sealed record SolicitudArmada(SolicitudAlModelo Solicitud, string DelimitadorDeLaConsulta)
{
    public override string ToString() => nameof(SolicitudArmada);
}

/// <summary>
/// Arma la solicitud al modelo (D01, D02, ASI-15, ASI-30): el <c>system</c> lleva <b>solo</b> las instrucciones fijas; el bloque de datos (cacheado) lleva la ayuda
/// publicada y el catálogo compacto entre el delimitador del catálogo; el bloque de la consulta lleva, entre un delimitador nuevo, las preguntas previas ya
/// redactadas, las obras previas vueltas a buscar en el catálogo por identificador (solo título y autor; una que ya no está se descarta) y la consulta. Todo valor
/// que viene del cliente, del catálogo o de la ayuda se neutraliza contra los dos delimitadores.
/// </summary>
internal static class ConstruirLaSolicitud
{
    public static SolicitudArmada Armar(AyudaPublicada ayuda, CatalogoCompacto catalogo, ConsultaRedactada consulta, int maximoDeTokensDeSalida)
    {
        ArgumentNullException.ThrowIfNull(ayuda);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(consulta);
        var delimitadorDeLaConsulta = InstruccionesDelAsistente.NuevoDelimitador(InstruccionesDelAsistente.PrefijoDeConsulta);
        var solicitud = new SolicitudAlModelo(
            InstruccionesDelAsistente.Texto,
            BloqueDeDatos(ayuda, catalogo),
            BloqueDeLaConsulta(catalogo, consulta, delimitadorDeLaConsulta),
            InstruccionesDelAsistente.EsquemaDeSalida(EnlacesDelAsistente.Pantallas.Keys),
            maximoDeTokensDeSalida);
        return new SolicitudArmada(solicitud, delimitadorDeLaConsulta);
    }

    /// <summary>El bloque cacheado: depende solo de la ayuda y de la copia del catálogo, así que es idéntico durante los 10 minutos de la copia.</summary>
    public static string BloqueDeDatos(AyudaPublicada ayuda, CatalogoCompacto catalogo)
    {
        var d = catalogo.Delimitador;
        var bloque = new StringBuilder();
        bloque.Append(d).Append('\n');
        bloque.Append("AYUDA PUBLICADA DE LA TIENDA (una sección por línea: [identificador] título: texto)\n");
        foreach (var seccion in ayuda.Secciones)
        {
            bloque.Append('[').Append(CatalogoCompacto.Neutralizar(seccion.Id, d)).Append("] ")
                .Append(CatalogoCompacto.Neutralizar(seccion.Titulo, d)).Append(": ")
                .Append(CatalogoCompacto.Neutralizar(seccion.Texto, d)).Append('\n');
        }

        bloque.Append("CATÁLOGO (una obra por línea, en JSON; sin precio ni existencias)\n");
        bloque.Append(catalogo.Texto);
        bloque.Append(d);
        return bloque.ToString();
    }

    private static string BloqueDeLaConsulta(CatalogoCompacto catalogo, ConsultaRedactada consulta, string d)
    {
        string N(string valor) => CatalogoCompacto.Neutralizar(CatalogoCompacto.Neutralizar(valor, d), catalogo.Delimitador);

        var bloque = new StringBuilder();
        bloque.Append(d).Append('\n');
        if (consulta.Previas.Count > 0)
        {
            bloque.Append("Preguntas anteriores del cliente:\n");
            for (var i = 0; i < consulta.Previas.Count; i++)
            {
                bloque.Append(i + 1).Append(". ").Append(N(consulta.Previas[i])).Append('\n');
            }
        }

        var obras = consulta.ObrasPrevias.Select(id => catalogo.Obras.GetValueOrDefault(id)).OfType<ObraCompacta>().ToList();
        if (obras.Count > 0)
        {
            bloque.Append("Obras que ya se le mostraron, en orden:\n");
            for (var i = 0; i < obras.Count; i++)
            {
                bloque.Append(i + 1).Append(". «").Append(obras[i].Titulo).Append("» de ").Append(obras[i].Autor)
                    .Append(" (id ").Append(obras[i].ObraId.ToString("D")).Append(")\n");
            }
        }

        bloque.Append("Consulta actual:\n").Append(N(consulta.Texto)).Append('\n');
        bloque.Append(d);
        return bloque.ToString();
    }
}
