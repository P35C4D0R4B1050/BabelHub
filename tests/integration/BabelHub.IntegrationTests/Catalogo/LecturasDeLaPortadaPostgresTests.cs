using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.Domain.Catalogo;
using BabelHub.Ecommerce.Infrastructure.Catalogo;
using static BabelHub.IntegrationTests.Catalogo.RepositoriosDelCatalogoPostgresTests;

namespace BabelHub.IntegrationTests.Catalogo;

/// <summary>Las lecturas de la portada contra PostgreSQL real (<c>web-muestrario-de-portada</c> T03): solo obras ofrecibles, de la más reciente a la más antigua con tope, y las categorías agrupadas.</summary>
[Collection(ColeccionPostgresDelCatalogo.Nombre)]
public sealed class LecturasDeLaPortadaPostgresTests(PostgresDelCatalogoFixture bd) : IAsyncLifetime
{
    private static readonly DateOnly Hoy = new(2026, 11, 14);

    private static readonly DateTimeOffset Base = new(2026, 11, 1, 10, 0, 0, TimeSpan.FromHours(-5));

    private readonly LecturasDelCatalogoPostgres _lecturas = new(bd.AccesoAlEsquema);

    public Task InitializeAsync() => bd.Limpiar();

    public Task DisposeAsync() => Task.CompletedTask;

    private static Edicion DigitalHasta(DateOnly? hasta) =>
        Edicion.Digital(
            Guid.NewGuid(),
            Isbn.Crear(IsbnNumero()),
            Precio.Crear(20m),
            LicenciaDigital.Rehidratar(hasta is null ? TipoDeLicencia.DominioPublico : TipoDeLicencia.Comercial, "Editorial Andina", ["PE"], hasta, FormatoDigital.Epub),
            new ArchivoDeEdicion(ClaveEnAlmacen.Nueva(), TipoDeArchivo.Epub, 1_000, Huella(), Base, Guid.NewGuid()));

    private async Task<Obra> Guardar(string titulo, int minuto, string categoria = "Narrativa", params Edicion[] ediciones)
    {
        var obra = Obra.Registrar(
            Guid.NewGuid(),
            new DatosDeObra(titulo, "Ana", "Editorial Andina", categoria),
            new PortadaDeObra(ClaveEnAlmacen.Nueva(), TipoDeArchivo.Jpeg, Huella()),
            ediciones.Length == 0 ? [Impresa()] : ediciones,
            Base.AddMinutes(minuto)).Valor;
        Assert.Equal(ResultadoDeEscrituraDeObra.Escrita, await bd.Obras.Agregar(obra));
        return obra;
    }

    private async Task Cambiar(Obra obra, Action<Obra> cambio)
    {
        var cargada = (await bd.Obras.Obtener(obra.Id, false))!;
        var versionLeida = cargada.Version;
        cambio(cargada);
        Assert.Equal(ResultadoDeEscrituraDeObra.Escrita, await bd.Obras.Guardar(cargada, versionLeida));
    }

    private async Task<string[]> Titulos(DateOnly? hoy = null, int cantidad = 50) =>
        (await _lecturas.ObrasOfreciblesMasRecientes(hoy ?? Hoy, cantidad)).Select(o => o.Titulo).ToArray();

    [Fact]
    [Trait("Criterio", "AC-MUE-01")]
    public async Task Solo_trae_las_obras_ofrecibles_hoy()
    {
        await Guardar("En venta", 1);
        var dadaDeBaja = await Guardar("Dada de baja", 2);
        await Cambiar(dadaDeBaja, o => o.DarDeBaja(Base.AddDays(1)));
        await Guardar("Vencida", 3, "Narrativa", DigitalHasta(Hoy.AddDays(-1)));
        await Guardar("Sin Peru", 4, "Narrativa", Digital(territorios: ["CL"]));
        var retirada = await Guardar("Retirada", 5, "Narrativa", Digital());
        await Cambiar(retirada, o => o.RetirarEdicionDigital(o.Ediciones[0].Id, "Fin de contrato", Base.AddDays(1)));
        var deBaja = Impresa();
        var conUnaDeBaja = await Guardar("Con una de baja", 6, "Narrativa", deBaja, DigitalHasta(Hoy));
        await Cambiar(conUnaDeBaja, o => o.DarDeBajaEdicion(deBaja.Id, Base.AddDays(1)));
        await Guardar("Dominio público", 7, "Narrativa", DigitalHasta(null));

        var obras = await _lecturas.ObrasOfreciblesMasRecientes(Hoy, 50);

        Assert.Equal(["Dominio público", "Con una de baja", "En venta"], obras.Select(o => o.Titulo));
        // Cada obra llega con todas sus ediciones (también las que no se ofrecen): quien reparte decide con las reglas del Dominio.
        Assert.Equal(2, obras[1].Ediciones.Count);
        Assert.Equal(obras.Select(o => o.Titulo), obras.Where(o => SerieDeLaPortada.EsOfrecible(o, Hoy)).Select(o => o.Titulo));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-09")]
    public async Task La_licencia_vencida_y_la_baja_se_reflejan_en_la_lectura_siguiente()
    {
        var obra = await Guardar("Mixta", 1, "Narrativa", DigitalHasta(Hoy));

        Assert.Equal(["Mixta"], await Titulos());
        Assert.Empty(await Titulos(Hoy.AddDays(1)));
        await Cambiar(obra, o => o.DarDeBaja(Base.AddDays(1)));
        Assert.Empty(await Titulos());
        Assert.Empty(await _lecturas.CategoriasConObrasOfrecibles(Hoy));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-02")]
    public async Task Ordena_por_registro_con_empate_por_titulo_sin_tildes_y_respeta_el_tope()
    {
        for (var n = 1; n <= 52; n++)
        {
            await Guardar($"Libro {n:D2}", n);
        }

        await Guardar("Beta", 60);
        await Guardar("álamo", 60);

        var titulos = await Titulos();

        Assert.Equal(50, titulos.Length);
        Assert.Equal(["álamo", "Beta", "Libro 52", "Libro 51"], titulos.Take(4));
        Assert.Equal("Libro 05", titulos[^1]);
        Assert.Equal(["álamo"], await Titulos(cantidad: 1));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-04")]
    public async Task Las_categorias_agrupan_sin_tildes_ni_mayusculas_con_el_nombre_de_la_obra_mas_reciente_y_cuentan_solo_ofrecibles()
    {
        await Guardar("Uno", 1, "poesia");
        await Guardar("Dos", 2, "Poesía");
        await Guardar("Tres", 3, "Ensayo");
        await Guardar("Cuatro", 4, "Historia", DigitalHasta(Hoy.AddDays(-1)));
        var baja = await Guardar("Cinco", 5, "Ensayo");
        await Cambiar(baja, o => o.DarDeBaja(Base.AddDays(1)));

        var categorias = await _lecturas.CategoriasConObrasOfrecibles(Hoy);

        Assert.Equal(
            [new CategoriaOfrecible("Ensayo", 1), new CategoriaOfrecible("Poesía", 2)],
            categorias.OrderBy(c => c.Nombre, StringComparer.Ordinal));
    }
}
