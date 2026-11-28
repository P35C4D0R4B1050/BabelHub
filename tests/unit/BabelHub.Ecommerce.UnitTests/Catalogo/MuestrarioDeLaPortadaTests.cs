using BabelHub.Ecommerce.Application.Auditoria.Interno;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.Domain.Auditoria;
using BabelHub.Ecommerce.Domain.Catalogo;
using BabelHub.Ecommerce.UnitTests.Plataforma;
using static BabelHub.Ecommerce.UnitTests.Catalogo.ObrasDeLaPortada;

namespace BabelHub.Ecommerce.UnitTests.Catalogo;

public sealed class MuestrarioDeLaPortadaTests
{
    private sealed class LecturasDeLaPortadaDoble : ILecturasDeLaPortada
    {
        public List<Obra> Obras { get; } = [];

        public List<CategoriaOfrecible> Categorias { get; } = [];

        public bool Caido { get; set; }

        /// <summary>Nunca responde y no atiende su token: la espera la corta el caso de uso.</summary>
        public bool Colgado { get; set; }

        public async Task<IReadOnlyList<Obra>> ObrasOfreciblesMasRecientes(DateOnly hoyEnLima, int cantidad, CancellationToken cancelacion = default)
        {
            await Fallar(cancelacion);
            return Obras.OrderByDescending(o => o.CreadaEn).ToList();
        }

        public async Task<IReadOnlyList<CategoriaOfrecible>> CategoriasConObrasOfrecibles(DateOnly hoyEnLima, CancellationToken cancelacion = default)
        {
            await Fallar(cancelacion);
            return Categorias;
        }

        private async Task Fallar(CancellationToken cancelacion)
        {
            cancelacion.ThrowIfCancellationRequested();
            if (Caido)
            {
                throw new InvalidOperationException("La base no responde.");
            }

            if (Colgado)
            {
                await new TaskCompletionSource().Task;
            }
        }
    }

    private sealed class RegistroDeFallasEspia : IRegistroDeFallasDeLaPortada
    {
        public List<string> Motivos { get; } = [];

        public void Registrar(string motivo) => Motivos.Add(motivo);
    }

    private sealed class Entorno
    {
        public Entorno(PlazosDeLaPortada? plazos = null)
        {
            Muestrario = new MuestrarioDeLaPortadaDeLaAplicacion(Lecturas, new ResolutorDeDisponibilidad(Inventario, Memoria, Reloj), Fallas, Reloj, plazos ?? PlazosAmplios);
        }

        public RelojFijo Reloj { get; } = new(Base.AddDays(13));

        public LecturasDeLaPortadaDoble Lecturas { get; } = new();

        public InventarioDelCatalogoDoble Inventario { get; } = new();

        public MemoriaDeDisponibilidadDoble Memoria { get; } = new();

        public RegistroDeFallasEspia Fallas { get; } = new();

        public MuestrarioDeLaPortadaDeLaAplicacion Muestrario { get; }

        public Obra Sembrar(Obra obra)
        {
            Lecturas.Obras.Add(obra);
            return obra;
        }

        public void ConStock(Obra obra, int vendible = 3) => Inventario.ConStock(obra.Ediciones.Single(e => !e.EsDigital).Id, vendible);
    }

    // Solo es corto el plazo que la prueba quiere ver vencer: el otro, y los de las demás pruebas, son amplios para que un equipo cargado no los venza.
    private static readonly PlazosDeLaPortada PlazosAmplios = new(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(60));

    private static readonly PlazosDeLaPortada DisponibilidadCorta = PlazosAmplios with { Disponibilidad = TimeSpan.FromMilliseconds(100) };

    private static readonly PlazosDeLaPortada CatalogoCorto = PlazosAmplios with { Catalogo = TimeSpan.FromMilliseconds(100) };

    private static string[] Titulos(IEnumerable<ResumenDeObra> obras) => obras.Select(o => o.Titulo).ToArray();

    [Fact]
    [Trait("Criterio", "AC-MUE-16")]
    public async Task Obtener_SinObrasOfrecibles_EsVacioSinPreguntarAlInventario()
    {
        var e = new Entorno();

        var muestrario = await e.Muestrario.Obtener();

        Assert.Equal(EstadoDelMuestrario.Vacio, muestrario.Estado);
        Assert.Null(muestrario.Destacado);
        Assert.Empty(muestrario.Colecciones);
        Assert.Empty(e.Inventario.LotesConsultados);
        Assert.Empty(e.Fallas.Motivos);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-15")]
    public async Task Obtener_SesentaObras_ExaminaCincuentaConUnaSolaConsulta()
    {
        var e = new Entorno();
        for (var posicion = 1; posicion <= 60; posicion++)
        {
            var obra = e.Sembrar(posicion == 55 ? Obra($"Libro {posicion}", 100 - posicion, Digital()) : Obra($"Libro {posicion}", 100 - posicion));
            if (posicion == 2)
            {
                e.ConStock(obra);
            }
        }

        var muestrario = await e.Muestrario.Obtener();

        Assert.Equal(["Libro 2"], Titulos(muestrario.DisponiblesAlInstante));
        Assert.Equal(SerieDeLaPortada.MaximoDeObras, Assert.Single(e.Inventario.LotesConsultados).Count);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-15")]
    public async Task Obtener_CincuentaImpresasSinStock_HaceUnaSolaConsultaAunqueLaSeccionQuedeVacia()
    {
        var e = new Entorno();
        for (var n = 1; n <= 50; n++)
        {
            e.ConStock(e.Sembrar(Obra($"Libro {n}", n)), 0);
        }

        var muestrario = await e.Muestrario.Obtener();

        Assert.Empty(muestrario.DisponiblesAlInstante);
        Assert.Single(e.Inventario.LotesConsultados);
        Assert.Empty(e.Fallas.Motivos);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-08")]
    public async Task Obtener_InventarioCaidoConDatoDeCincoMinutos_MuestraElAvisoDeDesactualizadaYNoCuentaParaAlInstante()
    {
        var e = new Entorno();
        var impresa = e.Sembrar(Obra("Impresa", 2));
        e.Sembrar(Obra("Digital", 1, Digital()));
        var edicion = impresa.Ediciones[0].Id;
        e.Memoria.Guardar(new EntradaDeDisponibilidad(edicion, 3, [], e.Reloj.Ahora.AddMinutes(-5)));
        e.Inventario.Caido = true;

        var muestrario = await e.Muestrario.Obtener();

        var disponibilidad = muestrario.Destacado!.Ediciones.Single().Disponibilidad;
        Assert.Equal(EstadoDeDisponibilidad.Disponible, disponibilidad.Estado);
        Assert.Equal(FrescuraDeLaDisponibilidad.PuedeEstarDesactualizada, disponibilidad.Frescura);
        Assert.Equal(["Digital"], Titulos(muestrario.DisponiblesAlInstante));
        Assert.Equal([MotivosDeFallaDeLaPortada.SinDisponibilidad], e.Fallas.Motivos);
    }

    [Theory]
    [Trait("Criterio", "AC-MUE-08")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Obtener_InventarioCaidoOColgadoSinDatoReciente_NoSePuedeConfirmar(bool colgado)
    {
        var e = new Entorno(DisponibilidadCorta);
        e.Sembrar(Obra("Impresa", 2));
        e.Sembrar(Obra("Digital", 1, Digital()));
        e.Inventario.Caido = !colgado;
        e.Inventario.EsperaElToken = colgado;

        var muestrario = await e.Muestrario.Obtener().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(EstadoDelMuestrario.Disponible, muestrario.Estado);
        Assert.Equal(EstadoDeDisponibilidad.NoSePuedeConfirmar, muestrario.Destacado!.Ediciones.Single().Disponibilidad.Estado);
        Assert.Equal(["Digital"], Titulos(muestrario.DisponiblesAlInstante));
        Assert.Equal([MotivosDeFallaDeLaPortada.SinDisponibilidad], e.Fallas.Motivos);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-08")]
    public async Task Obtener_ConLaRespuestaReutilizadaDentroDeSuVigencia_CuentaComoActualSinConsultar()
    {
        var e = new Entorno();
        var impresa = e.Sembrar(Obra("Impresa", 1));
        e.Memoria.Guardar(new EntradaDeDisponibilidad(impresa.Ediciones[0].Id, 2, [], e.Reloj.Ahora.AddSeconds(-20)));
        e.Inventario.Caido = true;

        var muestrario = await e.Muestrario.Obtener();

        Assert.Equal(["Impresa"], Titulos(muestrario.DisponiblesAlInstante));
        Assert.Empty(e.Inventario.LotesConsultados);
        Assert.Empty(e.Fallas.Motivos);
    }

    [Theory]
    [Trait("Criterio", "AC-MUE-17")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Obtener_CatalogoCaidoOMasLentoQueSuPlazo_EsNoDisponibleYSeRegistra(bool colgado)
    {
        var e = new Entorno(CatalogoCorto);
        e.Sembrar(Obra("Impresa", 1));
        e.Lecturas.Caido = !colgado;
        e.Lecturas.Colgado = colgado;

        var muestrario = await e.Muestrario.Obtener().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(EstadoDelMuestrario.NoDisponible, muestrario.Estado);
        Assert.Null(muestrario.Destacado);
        Assert.Empty(muestrario.Estante);
        Assert.Equal([MotivosDeFallaDeLaPortada.SinCatalogo], e.Fallas.Motivos);
        Assert.Empty(e.Inventario.LotesConsultados);
    }

    [Fact]
    public async Task Obtener_SiElVisitanteCancela_NoEsUnaFallaDeLaPortada()
    {
        var e = new Entorno();
        e.Sembrar(Obra("Impresa", 1));
        using var cancelado = new CancellationTokenSource();
        await cancelado.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => e.Muestrario.Obtener(cancelado.Token));

        Assert.Empty(e.Fallas.Motivos);
    }

    [Fact]
    public void PlazosPorOmision_SonUnSegundoParaElCatalogoYMedioSegundoParaLaDisponibilidad()
    {
        Assert.Equal(TimeSpan.FromSeconds(1), PlazosDeLaPortada.PorOmision.Catalogo);
        Assert.Equal(TimeSpan.FromMilliseconds(500), PlazosDeLaPortada.PorOmision.Disponibilidad);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-09")]
    public async Task Obtener_UnaEdicionQueNoSeOfrece_NoViajaNiAunqueSeaMasBarata()
    {
        var e = new Entorno();
        e.Sembrar(Obra("Mixta", 1, Impresa(50m), Digital(10m, vigenteHasta: Hoy.AddDays(-1))));

        var muestrario = await e.Muestrario.Obtener();

        var edicion = Assert.Single(muestrario.Destacado!.Ediciones);
        Assert.Equal(FormatoDeEdicion.Impresa, edicion.Formato);
        Assert.Equal(50m, edicion.Precio);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-04")]
    public async Task Obtener_LasColecciones_VanEnOrdenAlfabeticoSinImportarTildesNiMayusculas()
    {
        var e = new Entorno();
        e.Sembrar(Obra("Uno", 1));
        e.Lecturas.Categorias.AddRange([new CategoriaOfrecible("poesía", 1), new CategoriaOfrecible("Ensayo", 2), new CategoriaOfrecible("Álgebra", 3)]);

        var muestrario = await e.Muestrario.Obtener();

        Assert.Equal([new ColeccionDeLaPortada("Álgebra", 3), new ColeccionDeLaPortada("Ensayo", 2), new ColeccionDeLaPortada("poesía", 1)], muestrario.Colecciones);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-17")]
    public void LosMotivosDeFallaDeLaPortada_EstanCatalogadosComoAlertasTecnicas()
    {
        var catalogo = CatalogoDeAlertasDeAuditoria.Crear();
        var codigos = typeof(MotivosDeFallaDeLaPortada).GetFields().Select(f => (string)f.GetRawConstantValue()!).ToList();

        Assert.Equal(["portada-sin-catalogo", "portada-sin-disponibilidad"], codigos.Order(StringComparer.Ordinal));
        Assert.All(codigos, codigo =>
        {
            Assert.True(catalogo.Contiene(codigo));
            Assert.Equal(ClaseDeAlerta.Tecnica, catalogo.Obtener(codigo).Clase);
            Assert.True(catalogo.Obtener(codigo).EnviablePorCorreo);
        });
    }
}
