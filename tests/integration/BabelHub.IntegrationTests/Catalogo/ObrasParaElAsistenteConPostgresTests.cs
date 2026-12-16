using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.Domain.Catalogo;
using BabelHub.Ecommerce.Infrastructure.Catalogo;
using BabelHub.IntegrationTests.Plataforma;
using Microsoft.Extensions.DependencyInjection;
using static BabelHub.IntegrationTests.Catalogo.RepositoriosDelCatalogoPostgresTests;

namespace BabelHub.IntegrationTests.Catalogo;

/// <summary>
/// El catálogo compacto del asistente contra PostgreSQL real (<c>asistente-compra-ia</c> T03, D03; ASI-01, ASI-10, ASI-23): solo las obras activas con alguna edición que el catálogo ofrece hoy —ni dadas de baja, ni retiradas, ni con
/// la licencia vencida o sin Perú—, con su descripción, por título y con tope; una baja se refleja en la lectura siguiente.
/// </summary>
[Collection(ColeccionPostgresDelCatalogo.Nombre)]
public sealed class ObrasParaElAsistenteConPostgresTests(PostgresDelCatalogoFixture bd) : IAsyncLifetime
{
    private static readonly DateOnly Hoy = new(2026, 12, 16);

    private static readonly DateTimeOffset Base = new(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(-5));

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

    private async Task<Obra> Guardar(string titulo, string? descripcion = null, params Edicion[] ediciones)
    {
        var obra = Obra.Registrar(
            Guid.NewGuid(),
            new DatosDeObra(titulo, "Ana Autora", "Editorial Andina", "Narrativa", descripcion),
            new PortadaDeObra(ClaveEnAlmacen.Nueva(), TipoDeArchivo.Jpeg, Huella()),
            ediciones.Length == 0 ? [Impresa()] : ediciones,
            Base).Valor;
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

    private async Task<string[]> Titulos(DateOnly? hoy = null, int tope = IObrasParaElAsistente.TopeDeObras) =>
        (await _lecturas.ObrasOfrecidas(hoy ?? Hoy, tope)).Select(o => o.Titulo).ToArray();

    [Fact]
    [Trait("Criterio", "AC-ASI-01")]
    public async Task Solo_trae_las_obras_que_el_catalogo_ofrece_hoy_con_sus_datos_y_sin_precio_ni_disponibilidad()
    {
        var enVenta = await Guardar("En venta", "Una novela sobre el río.");
        var dadaDeBaja = await Guardar("Dada de baja");
        await Cambiar(dadaDeBaja, o => o.DarDeBaja(Base.AddDays(1)));
        await Guardar("Vencida", null, DigitalHasta(Hoy.AddDays(-1)));
        await Guardar("Sin Peru", null, Digital(territorios: ["CL"]));
        var retirada = await Guardar("Retirada", null, Digital());
        await Cambiar(retirada, o => o.RetirarEdicionDigital(o.Ediciones[0].Id, "Fin de contrato", Base.AddDays(1)));
        var deBaja = Impresa();
        var conUnaDeBaja = await Guardar("Con una de baja", null, deBaja, DigitalHasta(Hoy));
        await Cambiar(conUnaDeBaja, o => o.DarDeBajaEdicion(deBaja.Id, Base.AddDays(1)));
        await Guardar("Dominio público", null, DigitalHasta(null));

        var obras = await _lecturas.ObrasOfrecidas(Hoy, IObrasParaElAsistente.TopeDeObras);

        Assert.Equal(["Con una de baja", "Dominio público", "En venta"], obras.Select(o => o.Titulo));
        var leida = obras.Single(o => o.Titulo == "En venta");
        Assert.Equal(new ObraParaElAsistente(enVenta.Id, "En venta", "Ana Autora", "Narrativa", "Una novela sobre el río."), leida);
        Assert.Null(obras.Single(o => o.Titulo == "Dominio público").Descripcion);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-22")]
    public async Task Una_baja_o_una_licencia_que_vence_se_reflejan_en_la_lectura_siguiente()
    {
        var obra = await Guardar("Mixta", null, DigitalHasta(Hoy));
        var otra = await Guardar("Impresa");

        Assert.Equal(["Impresa", "Mixta"], await Titulos());
        Assert.Equal(["Impresa"], await Titulos(Hoy.AddDays(1)));
        await Cambiar(otra, o => o.DarDeBaja(Base.AddDays(1)));
        Assert.Equal(["Mixta"], await Titulos());
        await Cambiar(obra, o => o.DarDeBaja(Base.AddDays(1)));
        Assert.Empty(await Titulos());
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-01")]
    public async Task Ordena_por_titulo_sin_tildes_ni_mayusculas_y_respeta_el_tope()
    {
        await Guardar("Zorro");
        await Guardar("beta");
        await Guardar("Álamo");
        await Guardar("Casa");

        Assert.Equal(["Álamo", "beta", "Casa", "Zorro"], await Titulos());
        Assert.Equal(["Álamo", "beta"], await Titulos(tope: 2));
    }
}

/// <summary>
/// El contrato compuesto (<c>AgregarCatalogo</c>) con los permisos reales del esquema: <see cref="IObrasParaElAsistente"/> queda registrado, lee sin sesión y <b>nunca llama al Inventario</b> (ASI-10, regla 12).
/// </summary>
[Collection(ColeccionDeLaApiDelCatalogo.Nombre)]
public sealed class ObrasParaElAsistenteCompuestoTests(PostgresDelCatalogoYAuditoriaFixture bd, AlmacenDeObjetosFixture almacen) : IAsyncLifetime
{
    private CatalogoApiHost _host = null!;

    public async Task InitializeAsync()
    {
        await bd.Limpiar();
        _host = await CatalogoApiHost.Crear(bd, almacen.Cliente);
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    [Trait("Criterio", "AC-ASI-01")]
    public async Task ListarOfrecidas_LeeConLosPermisosDelEsquemaYNoConsultaAlInventario()
    {
        await bd.Ejecutar(
            """
            INSERT INTO catalogo.obras (id, titulo, autor, editorial, categoria, portada_clave, portada_huella, portada_tipo, estado, dada_de_baja_en, version, creada_en, descripcion)
                VALUES ('a0000000-0000-0000-0000-000000000001', 'Ofrecida', 'Autora', 'Editorial', 'Narrativa', repeat('a', 32), decode(repeat('0a', 32), 'hex'), 'jpeg', 'activa', NULL, 1, now(), 'Sinopsis breve'),
                       ('a0000000-0000-0000-0000-000000000002', 'De baja', 'Autora', 'Editorial', 'Narrativa', repeat('b', 32), decode(repeat('0b', 32), 'hex'), 'jpeg', 'baja', now(), 1, now(), NULL);
            INSERT INTO catalogo.ediciones (id, obra_id, tipo, isbn13, isbn_ingresado, precio, estado, dada_de_baja_en)
                VALUES ('a0000000-0000-0000-0000-000000000011', 'a0000000-0000-0000-0000-000000000001', 'impresa', '9786120000014', '9786120000014', 40, 'activa', NULL),
                       ('a0000000-0000-0000-0000-000000000012', 'a0000000-0000-0000-0000-000000000002', 'impresa', '9786120000021', '9786120000021', 40, 'baja', now());
            """);
        using var alcance = _host.Servicios.CreateScope();

        var resultado = await alcance.ServiceProvider.GetRequiredService<IObrasParaElAsistente>().ListarOfrecidas();

        Assert.True(resultado.EsExito);
        Assert.Equal(
            [new ObraParaElAsistente(Guid.Parse("a0000000-0000-0000-0000-000000000001"), "Ofrecida", "Autora", "Narrativa", "Sinopsis breve")],
            resultado.Valor);
        Assert.Equal(0, _host.Inventario.LlamadasDeDisponibilidad);
        Assert.Equal(0, _host.Inventario.LlamadasDeListar);
    }
}
