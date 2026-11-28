using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.IntegrationTests.Gestion;

internal sealed partial class PantallasFalsas : ITrasladosEnPantalla
{
    public Func<ConsultaDeTrasladosDeSucursal, Resultado<TrasladosDeSucursalEnPantalla>> DeSucursal { get; set; } = _ => Pendiente<TrasladosDeSucursalEnPantalla>();

    public Func<ConsultaDeTrasladosDeLaRed, Resultado<TrasladosDeLaRedEnPantalla>> DeLaRed { get; set; } = _ => Pendiente<TrasladosDeLaRedEnPantalla>();

    public Func<PreparacionDeSolicitud, Resultado<SolicitudDeTrasladoEnPantalla>> Preparacion { get; set; } = _ => Pendiente<SolicitudDeTrasladoEnPantalla>();

    public Func<SolicitarTrasladoEnPantallaEntrada, Resultado<EscrituraEnPantalla<TrasladoSolicitado>>> Solicitud { get; set; } = _ => Pendiente<EscrituraEnPantalla<TrasladoSolicitado>>();

    public Func<AccionSobreTrasladoEntrada, Resultado<ResultadoDeAccionDeTraslado>> Accion { get; set; } = _ => Pendiente<ResultadoDeAccionDeTraslado>();

    public ConsultaDeTrasladosDeSucursal? UltimaConsultaDeSucursal { get; private set; }

    public ConsultaDeTrasladosDeLaRed? UltimaConsultaDeLaRed { get; private set; }

    public PreparacionDeSolicitud? UltimaPreparacion { get; private set; }

    public SolicitarTrasladoEnPantallaEntrada? UltimaSolicitud { get; private set; }

    public AccionSobreTrasladoEntrada? UltimaAccion { get; private set; }

    Task<Resultado<TrasladosDeSucursalEnPantalla>> ITrasladosEnPantalla.ConsultarDeSucursal(ConsultaDeTrasladosDeSucursal consulta, CancellationToken cancelacion)
    {
        Llamadas.Add($"traslados:{consulta.CodigoDeSucursal}");
        UltimaConsultaDeSucursal = consulta;
        return Task.FromResult(DeSucursal(consulta));
    }

    Task<Resultado<TrasladosDeLaRedEnPantalla>> ITrasladosEnPantalla.ConsultarDeLaRed(ConsultaDeTrasladosDeLaRed consulta, CancellationToken cancelacion)
    {
        Llamadas.Add("traslados-de-la-red");
        UltimaConsultaDeLaRed = consulta;
        return Task.FromResult(DeLaRed(consulta));
    }

    Task<Resultado<SolicitudDeTrasladoEnPantalla>> ITrasladosEnPantalla.PrepararSolicitud(PreparacionDeSolicitud preparacion, CancellationToken cancelacion)
    {
        Llamadas.Add("preparar-solicitud");
        UltimaPreparacion = preparacion;
        return Task.FromResult(Preparacion(preparacion));
    }

    Task<Resultado<EscrituraEnPantalla<TrasladoSolicitado>>> ITrasladosEnPantalla.Solicitar(SolicitarTrasladoEnPantallaEntrada entrada, CancellationToken cancelacion)
    {
        Llamadas.Add("solicitar");
        UltimaSolicitud = entrada;
        return Task.FromResult(Solicitud(entrada));
    }

    Task<Resultado<ResultadoDeAccionDeTraslado>> ITrasladosEnPantalla.Actuar(AccionSobreTrasladoEntrada entrada, CancellationToken cancelacion)
    {
        Llamadas.Add($"actuar:{entrada.Accion}");
        UltimaAccion = entrada;
        return Task.FromResult(Accion(entrada));
    }
}

internal static class MuestrasDeTraslados
{
    public static FilaDeTraslado Fila(
        long numero, EstadoDeTrasladoDeGestion estado, SucursalEnPantalla origen, SucursalEnPantalla destino, bool vinculado = false, DateOnly? llegada = null, string? guia = null, params AccionDeTraslado[] acciones) =>
        new(Guid.NewGuid(), numero, Muestras.Libro("Trilce"), 3, origen, destino, estado, new DateTimeOffset(2026, 11, 26, 14, 0, 0, TimeSpan.Zero), "Se agotó en la sala", null, guia, vinculado, false, llegada, acciones);
}
