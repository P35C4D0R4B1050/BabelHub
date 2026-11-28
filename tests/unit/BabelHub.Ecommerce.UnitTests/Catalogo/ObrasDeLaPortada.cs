using System.Globalization;
using System.Security.Cryptography;
using BabelHub.Ecommerce.Domain.Catalogo;

namespace BabelHub.Ecommerce.UnitTests.Catalogo;

/// <summary>Obras de prueba de la portada: se registran con una fecha y con las ediciones que cada escenario necesita.</summary>
internal static class ObrasDeLaPortada
{
    public static readonly DateOnly Hoy = new(2026, 11, 14);

    public static readonly DateTimeOffset Base = new(2026, 11, 1, 10, 0, 0, TimeSpan.FromHours(-5));

    private static readonly Guid Ana = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");

    private static int _isbn;

    private static HuellaDeArchivo Huella(string semilla) => HuellaDeArchivo.Desde(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(semilla)));

    private static Isbn SiguienteIsbn()
    {
        var cuerpo = "979" + Interlocked.Increment(ref _isbn).ToString("D9", CultureInfo.InvariantCulture);
        var suma = cuerpo.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return Isbn.Crear(cuerpo + ((10 - (suma % 10)) % 10).ToString(CultureInfo.InvariantCulture));
    }

    public static Edicion Impresa(decimal precio = 50m) => Edicion.Impresa(Guid.NewGuid(), SiguienteIsbn(), Precio.Crear(precio));

    /// <summary>Una digital; <paramref name="vigenteHasta"/> anterior a <see cref="Hoy"/> la deja vencida y <paramref name="territorio"/> distinto de PE, sin Perú.</summary>
    public static Edicion Digital(decimal precio = 30m, DateOnly? vigenteHasta = null, string territorio = "PE")
    {
        var registro = new DateOnly(2026, 1, 1);
        var licencia = LicenciaDigital.Crear(TipoDeLicencia.Comercial, "Editorial Andina", [territorio], vigenteHasta ?? Hoy.AddYears(1), FormatoDigital.Epub, registro).Licencia!;
        var libro = new ArchivoDeEdicion(ClaveEnAlmacen.Nueva(), TipoDeArchivo.Epub, 1_000, Huella(Guid.NewGuid().ToString()), Base, Ana);
        return Edicion.Digital(Guid.NewGuid(), SiguienteIsbn(), Precio.Crear(precio), licencia, libro);
    }

    /// <summary>Una obra registrada <paramref name="minuto"/> minutos después de la base: a más minutos, más reciente.</summary>
    public static Obra Obra(string titulo, int minuto, params Edicion[] ediciones) => Obra(titulo, minuto, "Narrativa", ediciones);

    public static Obra Obra(string titulo, int minuto, string categoria, params Edicion[] ediciones) =>
        BabelHub.Ecommerce.Domain.Catalogo.Obra.Registrar(
            Guid.NewGuid(),
            new DatosDeObra(titulo, "Ana Quispe", "Editorial Andina", categoria),
            new PortadaDeObra(ClaveEnAlmacen.Nueva(), TipoDeArchivo.Jpeg, Huella(titulo)),
            ediciones.Length == 0 ? [Impresa()] : ediciones,
            Base.AddMinutes(minuto)).Valor;
}
