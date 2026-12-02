using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BabelHub.Tools.GeografiaPeru;

/// <summary>Un distrito del catálogo con los códigos postales que le corresponden (ninguno, uno o varios).</summary>
public sealed record DistritoDelCatalogo(string Nombre, IReadOnlyList<string> Codigos);

public sealed record ProvinciaDelCatalogo(string Nombre, IReadOnlyList<DistritoDelCatalogo> Distritos);

public sealed record RegionDelCatalogoGenerado(string Codigo, string Nombre, IReadOnlyList<ProvinciaDelCatalogo> Provincias);

/// <summary>El informe de la construcción: lo que se unió y lo que no coincidió entre las dos fuentes.</summary>
public sealed record InformeDelCatalogo(int Regiones, int Provincias, int Distritos, int DistritosSinCodigo, int DistritosConVarios, int NombresQueNoCoinciden, int CodigosDeDistritosDesconocidos);

public sealed record CatalogoGenerado(IReadOnlyList<RegionDelCatalogoGenerado> Regiones, InformeDelCatalogo Informe);

/// <summary>
/// Construye el catálogo geográfico del Perú (CAR-51 a CAR-53) a partir de los tres CSV de ubigeo (departamentos, provincias y distritos; dominio público CC0) y del CSV de códigos postales por distrito (MTC y GeoNames vía
/// codigopostal.pe, CC BY 4.0). <b>Une siempre por <c>ubigeo_distrito</c></b> y nunca por nombre (hay 98 nombres de distrito repetidos en provincias distintas). El ubigeo es la llave de construcción y no sale en el resultado.
/// Región: el nombre sin tildes, en minúsculas y con guiones (el código de entrega del Inventario). Nombres para mostrar: los de la tabla de códigos postales (con tildes) si coinciden con los del ubigeo sin tildes; si no, el del ubigeo
/// en formato título.
/// </summary>
public static class ConstructorDelCatalogo
{
    private static readonly HashSet<string> Conectores = new(StringComparer.Ordinal) { "de", "del", "la", "las", "los", "el", "y", "e", "o" };

    public static CatalogoGenerado Construir(string departamentosCsv, string provinciasCsv, string distritosCsv, string codigosPostalesCsv)
    {
        var departamentos = Leer(departamentosCsv, ',').ToDictionary(f => f["ubigeo"], f => f["departamento"], StringComparer.Ordinal);
        var provincias = Leer(provinciasCsv, ',').ToDictionary(f => f["ubigeo"], f => f["provincia"], StringComparer.Ordinal);
        var distritos = Leer(distritosCsv, ',').Select(f => (Ubigeo: f["ubigeo"], Nombre: f["distrito"])).ToList();

        var codigosPorDistrito = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        var nombresPostales = new Dictionary<string, (string Dep, string Prov, string Dist)>(StringComparer.Ordinal);
        foreach (var fila in Leer(codigosPostalesCsv, ';'))
        {
            var ubigeo = fila["ubigeo_distrito"];
            var codigo = fila["codigo_postal"].Trim();
            if (!codigosPorDistrito.TryGetValue(ubigeo, out var set))
            {
                codigosPorDistrito[ubigeo] = set = new SortedSet<string>(StringComparer.Ordinal);
            }

            if (codigo.Length == 5 && codigo.All(char.IsAsciiDigit))
            {
                set.Add(codigo);
            }

            nombresPostales[ubigeo] = (fila["departamento"], fila["provincia"], fila["distrito"]);
        }

        var noCoinciden = 0;
        var conocidos = new HashSet<string>(distritos.Select(d => d.Ubigeo), StringComparer.Ordinal);
        var desconocidos = codigosPorDistrito.Keys.Count(k => !conocidos.Contains(k));

        string Elegir(string deUbigeo, string? postal)
        {
            if (postal is not null && string.Equals(SinTildes(postal).Trim().ToUpperInvariant(), SinTildes(deUbigeo).Trim().ToUpperInvariant(), StringComparison.Ordinal))
            {
                return postal.Trim();
            }

            if (postal is not null)
            {
                noCoinciden++;
            }

            return Titulo(deUbigeo);
        }

        var regiones = new List<RegionDelCatalogoGenerado>();
        foreach (var dep in departamentos.OrderBy(d => d.Key, StringComparer.Ordinal))
        {
            var provinciasDeLaRegion = new List<ProvinciaDelCatalogo>();
            var delDepartamento = distritos.Where(d => d.Ubigeo.StartsWith(dep.Key, StringComparison.Ordinal)).ToList();
            var postalDelDep = delDepartamento.Select(d => nombresPostales.TryGetValue(d.Ubigeo, out var n) ? n.Dep : null).FirstOrDefault(n => n is not null);
            var nombreRegion = Elegir(dep.Value, postalDelDep);
            foreach (var prov in provincias.Where(p => p.Key.StartsWith(dep.Key, StringComparison.Ordinal)).OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                var delaProvincia = delDepartamento.Where(d => d.Ubigeo.StartsWith(prov.Key, StringComparison.Ordinal)).ToList();
                var postalDeLaProv = delaProvincia.Select(d => nombresPostales.TryGetValue(d.Ubigeo, out var n) ? n.Prov : null).FirstOrDefault(n => n is not null);
                var nombreProvincia = Elegir(prov.Value, postalDeLaProv);
                var lista = new List<DistritoDelCatalogo>();
                foreach (var d in delaProvincia.OrderBy(d => d.Ubigeo, StringComparer.Ordinal))
                {
                    var postal = nombresPostales.TryGetValue(d.Ubigeo, out var n) ? n.Dist : null;
                    lista.Add(new DistritoDelCatalogo(Elegir(d.Nombre, postal), codigosPorDistrito.TryGetValue(d.Ubigeo, out var set) ? [.. set] : []));
                }

                provinciasDeLaRegion.Add(new ProvinciaDelCatalogo(nombreProvincia, [.. lista.OrderBy(x => x.Nombre, StringComparer.Ordinal)]));
            }

            regiones.Add(new RegionDelCatalogoGenerado(Codigo(dep.Value), nombreRegion, [.. provinciasDeLaRegion.OrderBy(x => x.Nombre, StringComparer.Ordinal)]));
        }

        var todos = regiones.SelectMany(r => r.Provincias).SelectMany(p => p.Distritos).ToList();
        var informe = new InformeDelCatalogo(regiones.Count, regiones.Sum(r => r.Provincias.Count), todos.Count, todos.Count(d => d.Codigos.Count == 0), todos.Count(d => d.Codigos.Count > 1), noCoinciden, desconocidos);
        return new CatalogoGenerado([.. regiones.OrderBy(r => r.Nombre, StringComparer.Ordinal)], informe);
    }

    /// <summary>El código de entrega de una región: en minúsculas, sin tildes y con guiones (<c>LA LIBERTAD</c> es <c>la-libertad</c>).</summary>
    public static string Codigo(string nombre) => SinTildes(nombre).Trim().ToLowerInvariant().Replace(' ', '-');

    public static string Titulo(string nombre)
    {
        var palabras = nombre.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var sb = new StringBuilder();
        for (var i = 0; i < palabras.Length; i++)
        {
            var p = palabras[i];
            if (i > 0)
            {
                sb.Append(' ');
            }

            sb.Append(i > 0 && Conectores.Contains(p) ? p : char.ToUpperInvariant(p[0]) + p[1..]);
        }

        return sb.ToString();
    }

    public static string SinTildes(string texto)
    {
        var d = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var c in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>El JSON del catálogo: sin ubigeo, con la fecha de la fuente, la huella SHA-256 de cada CSV de origen y las atribuciones que exige la licencia.</summary>
    public static string ComoJson(CatalogoGenerado catalogo, IReadOnlyDictionary<string, string> huellas, string fecha)
    {
        var raiz = new
        {
            version = 1,
            fuente = fecha,
            atribucion = "Ubigeos: ubigeos-peru-data (CC0 1.0). Códigos postales: codigopostal.pe, MTC y GeoNames (CC BY 4.0), adaptados (unidos por distrito y depurados). Pueden estar desactualizados.",
            huellasSha256 = huellas,
            regiones = catalogo.Regiones.Select(r => new
            {
                codigo = r.Codigo,
                nombre = r.Nombre,
                provincias = r.Provincias.Select(p => new { nombre = p.Nombre, distritos = p.Distritos.Select(d => new { nombre = d.Nombre, codigos = d.Codigos }) }),
            }),
        };
        return JsonSerializer.Serialize(raiz, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    public static string Huella(byte[] contenido) => Convert.ToHexStringLower(SHA256.HashData(contenido));

    private static IEnumerable<Dictionary<string, string>> Leer(string csv, char separador)
    {
        using var lector = new StringReader(csv.TrimStart('﻿'));
        var encabezado = Campos(lector.ReadLine() ?? throw new InvalidDataException("CSV vacío."), separador);
        string? linea;
        while ((linea = lector.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(linea))
            {
                continue;
            }

            var campos = Campos(linea, separador);
            var fila = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < encabezado.Count && i < campos.Count; i++)
            {
                fila[encabezado[i]] = campos[i];
            }

            yield return fila;
        }
    }

    private static List<string> Campos(string linea, char separador)
    {
        var campos = new List<string>();
        var actual = new StringBuilder();
        var entreComillas = false;
        foreach (var c in linea)
        {
            if (c == '"')
            {
                entreComillas = !entreComillas;
            }
            else if (c == separador && !entreComillas)
            {
                campos.Add(actual.ToString());
                actual.Clear();
            }
            else
            {
                actual.Append(c);
            }
        }

        campos.Add(actual.ToString());
        return campos;
    }
}
