using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.IntegrationTests.Gestion;

internal sealed partial class PantallasFalsas : ISucursalesEnPantalla, IRutasEnPantalla, IAlcanceDeGestion
{
    /// <summary>Lo que responde la comprobación de alcance (nulo: permitido). No cuenta como llamada de datos.</summary>
    public ErrorDeAplicacion? Negado { get; set; }

    /// <summary>Niega solo la sucursal que la prueba diga (un parámetro que fuerza otra).</summary>
    public string? SucursalAjena { get; set; }

    public List<(PantallaDeGestion Pantalla, string? Codigo, string? Destino)> Alcances { get; } = [];

    Task<ErrorDeAplicacion?> IAlcanceDeGestion.Comprobar(PantallaDeGestion pantalla, string? codigoDeSucursal, string? destino, CancellationToken cancelacion)
    {
        Alcances.Add((pantalla, codigoDeSucursal, destino));
        return Task.FromResult(SucursalAjena is not null && codigoDeSucursal == SucursalAjena ? new ErrorDeAplicacion(CategoriaDeError.Prohibido, "fuera-de-sucursal") : Negado);
    }

    public Func<Resultado<ListadoDeSucursales>> Sucursales { get; set; } = Pendiente<ListadoDeSucursales>;

    public Func<string, Resultado<BloqueDePantalla<SucursalParaEditar>>> ParaEditar { get; set; } = _ => Pendiente<BloqueDePantalla<SucursalParaEditar>>();

    public Func<Resultado<BloqueDePantalla<RecepcionEnPantalla>>> Recepcion { get; set; } = Pendiente<BloqueDePantalla<RecepcionEnPantalla>>;

    public Func<object, Resultado<EscrituraEnPantalla<SucursalGuardada>>> Guardado { get; set; } = _ => Pendiente<EscrituraEnPantalla<SucursalGuardada>>();

    public Func<Resultado<ListadoDeRutas>> Rutas { get; set; } = Pendiente<ListadoDeRutas>;

    public Func<DefinirRutaEnPantallaEntrada, Resultado<EscrituraEnPantalla<RutaDefinida>>> Ruta { get; set; } = _ => Pendiente<EscrituraEnPantalla<RutaDefinida>>();

    public object? UltimoGuardado { get; private set; }

    public DefinirRutaEnPantallaEntrada? UltimaRuta { get; private set; }

    private Task<Resultado<T>> Responder<T>(string llamada, Resultado<T> resultado)
    {
        Llamadas.Add(llamada);
        return Task.FromResult(resultado);
    }

    private Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> Guardar(string llamada, object entrada)
    {
        UltimoGuardado = entrada;
        return Responder(llamada, Guardado(entrada));
    }

    Task<Resultado<ListadoDeSucursales>> ISucursalesEnPantalla.Consultar(CancellationToken cancelacion) => Responder("sucursales", Sucursales());

    public string? TextoDeSucursales { get; private set; }

    Task<Resultado<ListadoDeSucursales>> ISucursalesEnPantalla.Buscar(string? texto, CancellationToken cancelacion)
    {
        TextoDeSucursales = texto;
        return Responder("buscar-sucursales", Sucursales());
    }

    public ConsultaDeRutas? UltimaBusquedaDeRutas { get; private set; }

    Task<Resultado<ListadoDeRutas>> IRutasEnPantalla.Buscar(ConsultaDeRutas consulta, CancellationToken cancelacion)
    {
        UltimaBusquedaDeRutas = consulta;
        return Responder("buscar-rutas", Rutas());
    }

    Task<Resultado<BloqueDePantalla<SucursalParaEditar>>> ISucursalesEnPantalla.ConsultarParaEditar(string codigoDeSucursal, CancellationToken cancelacion) =>
        Responder($"para-editar:{codigoDeSucursal}", ParaEditar(codigoDeSucursal));

    Task<Resultado<BloqueDePantalla<RecepcionEnPantalla>>> ISucursalesEnPantalla.ConsultarRecepcion(CancellationToken cancelacion) => Responder("recepcion", Recepcion());

    Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> ISucursalesEnPantalla.Registrar(RegistrarSucursalEnPantallaEntrada entrada, CancellationToken cancelacion) => Guardar("registrar-sucursal", entrada);

    Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> ISucursalesEnPantalla.Editar(EditarSucursalEnPantallaEntrada entrada, CancellationToken cancelacion) => Guardar("editar-sucursal", entrada);

    Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> ISucursalesEnPantalla.DesignarRecepcion(string codigoDeSucursal, CancellationToken cancelacion) => Guardar("designar", codigoDeSucursal);

    Task<Resultado<ListadoDeRutas>> IRutasEnPantalla.Consultar(CancellationToken cancelacion) => Responder("rutas", Rutas());

    Task<Resultado<EscrituraEnPantalla<RutaDefinida>>> IRutasEnPantalla.Definir(DefinirRutaEnPantallaEntrada entrada, CancellationToken cancelacion)
    {
        UltimaRuta = entrada;
        return Responder("definir-ruta", Ruta(entrada));
    }
}
