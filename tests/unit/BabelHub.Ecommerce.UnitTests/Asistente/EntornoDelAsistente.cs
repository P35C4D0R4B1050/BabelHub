using BabelHub.Ecommerce.Application.Asistente;
using BabelHub.Ecommerce.Application.Asistente.Interno;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Asistente;

/// <summary>El orquestador armado con dobles: catálogo de tres obras (dos polares y una de cocina), ayuda fija, gasto y límites en memoria y un proveedor guionizado.</summary>
internal sealed class EntornoDelAsistente
{
    public static readonly Guid Hatteras = Guid.Parse("11111111-1111-4111-8111-111111111111");
    public static readonly Guid Esfinge = Guid.Parse("22222222-2222-4222-8222-222222222222");
    public static readonly Guid Cocina = Guid.Parse("33333333-3333-4333-8333-333333333333");

    public EntornoDelAsistente()
    {
        Obras.Obras.AddRange(
        [
            new ObraParaElAsistente(Hatteras, "Los viajes del capitán Hatteras", "Julio Verne", "Aventura", "Una expedición polar en busca del polo norte."),
            new ObraParaElAsistente(Esfinge, "La esfinge de los hielos", "Julio Verne", "Aventura", "Una expedición polar hacia la Antártida."),
            new ObraParaElAsistente(Cocina, "Cocina de los Andes", "Gastón Acurio", "Cocina", "Recetas de la sierra."),
        ]);
        Catalogo.Obras[Hatteras] = ConsultaDeCatalogoFalsa.Obra(Hatteras, "Los viajes del capitán Hatteras", ConsultaDeCatalogoFalsa.Impresa(45.90m, ("Lima", 3), ("Cusco", 2)));
        Catalogo.Obras[Esfinge] = ConsultaDeCatalogoFalsa.Obra(Esfinge, "La esfinge de los hielos", ConsultaDeCatalogoFalsa.Impresa(39.90m), ConsultaDeCatalogoFalsa.Digital(19.90m));
        Catalogo.Obras[Cocina] = ConsultaDeCatalogoFalsa.Obra(Cocina, "Cocina de los Andes", ConsultaDeCatalogoFalsa.Digital(29.90m));
    }

    public Guid Cliente { get; } = Guid.NewGuid();

    public ActorDePrueba Actor { get; set; } = null!;

    public RelojMovil Reloj { get; } = new(new DateTimeOffset(2026, 12, 16, 15, 0, 0, TimeSpan.Zero));

    public ObrasDelCatalogoFalsas Obras { get; } = new();

    public ConsultaDeCatalogoFalsa Catalogo { get; } = new();

    public EstadoDeCuentaFalso Cuentas { get; } = new();

    public ControlDeLimitesFalso Limites { get; } = new();

    public DenegacionesEspia Denegaciones { get; } = new();

    public AlertasTecnicasEspia Alertas { get; } = new();

    public ContadorDeGastoFalso Gasto { get; } = new();

    public ProveedorGuionizado Proveedor { get; } = new();

    public DependenciasDirectas Dependencias { get; } = new();

    public List<RegistroDeConsultaAlAsistente> Registros { get; } = [];

    public OpcionesDelAsistente Opciones { get; set; } = new();

    public LimitadorDeConsultasAlModelo Limitador { get; set; } = new(5, 2);

    public AvisoDelTopeDiario AvisoDelTope { get; } = new();

    public EstadoDelCatalogoCompacto EstadoDelCatalogo { get; } = new();

    public IAsistenteDeCompra Asistente()
    {
        Actor ??= ActorDePrueba.DeCliente(Cliente);
        var flujo = new FlujoDeLaConsulta(Proveedor, Dependencias, Gasto, Denegaciones, new ArmarLasFichas(Catalogo), Opciones);
        return new ConsultarAlAsistente(
            Actor,
            Cuentas,
            Limites,
            Denegaciones,
            Alertas,
            Reloj,
            new AyudaFija(),
            Gasto,
            new RegistroEnLista(Registros),
            new CatalogoCompactoDelAsistente(Obras, Reloj, Alertas, Opciones, EstadoDelCatalogo),
            Limitador,
            AvisoDelTope,
            Opciones,
            flujo);
    }

    public Task<Resultado<RespuestaDelAsistente>> Consultar(string? consulta, string?[]? previas = null, string?[]? obras = null, bool deEstaSesion = true) =>
        Asistente().Consultar(new ConsultaAlAsistente(consulta, previas, obras, deEstaSesion));

    private sealed class RegistroEnLista(List<RegistroDeConsultaAlAsistente> lista) : IRegistroDelAsistente
    {
        public void Registrar(RegistroDeConsultaAlAsistente registro) => lista.Add(registro);
    }
}
