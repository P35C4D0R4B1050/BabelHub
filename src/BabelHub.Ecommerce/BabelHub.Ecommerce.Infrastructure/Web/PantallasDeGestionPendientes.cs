using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BabelHub.Ecommerce.Infrastructure.Web;

/// <summary>
/// Los casos de uso de composición de las pantallas de gestión mientras no existan (<c>web-paneles-de-gestion</c> T14 a T16): <b>fallan cerrado</b> como «servicio no disponible», sin comprobar permisos porque no muestran ni cambian nada.
/// No se componen en producción.
/// </summary>
internal sealed class PantallasDeGestionPendientes : IResumenDeSucursal, IInventarioEnPantalla, IAjustesEnPantalla, ITrasladosEnPantalla, ISucursalesEnPantalla, IRutasEnPantalla
{
    private static Task<Resultado<T>> Pendiente<T>() => Task.FromResult(Resultado<T>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "contrato-pendiente")));

    Task<Resultado<string>> IResumenDeSucursal.ObtenerSucursalPropia(CancellationToken cancelacion) => Pendiente<string>();

    Task<Resultado<ResumenDeSucursalEnPantalla>> IResumenDeSucursal.Consultar(string codigoDeSucursal, CancellationToken cancelacion) => Pendiente<ResumenDeSucursalEnPantalla>();

    Task<Resultado<InventarioEnPantalla>> IInventarioEnPantalla.Consultar(ConsultaDeInventarioEnPantalla consulta, CancellationToken cancelacion) => Pendiente<InventarioEnPantalla>();

    Task<Resultado<HistorialDeAjustesEnPantalla>> IAjustesEnPantalla.ConsultarHistorial(ConsultaDeAjustesEnPantalla consulta, CancellationToken cancelacion) => Pendiente<HistorialDeAjustesEnPantalla>();

    Task<Resultado<FormularioDeAjusteEnPantalla>> IAjustesEnPantalla.PrepararFormulario(string codigoDeSucursal, Guid edicionId, CancellationToken cancelacion) => Pendiente<FormularioDeAjusteEnPantalla>();

    Task<Resultado<ResultadoDeAjusteEnPantalla>> IAjustesEnPantalla.Registrar(RegistrarAjusteEnPantallaEntrada entrada, CancellationToken cancelacion) => Pendiente<ResultadoDeAjusteEnPantalla>();

    Task<Resultado<TrasladosDeSucursalEnPantalla>> ITrasladosEnPantalla.ConsultarDeSucursal(ConsultaDeTrasladosDeSucursal consulta, CancellationToken cancelacion) => Pendiente<TrasladosDeSucursalEnPantalla>();

    Task<Resultado<TrasladosDeLaRedEnPantalla>> ITrasladosEnPantalla.ConsultarDeLaRed(ConsultaDeTrasladosDeLaRed consulta, CancellationToken cancelacion) => Pendiente<TrasladosDeLaRedEnPantalla>();

    Task<Resultado<SolicitudDeTrasladoEnPantalla>> ITrasladosEnPantalla.PrepararSolicitud(PreparacionDeSolicitud preparacion, CancellationToken cancelacion) => Pendiente<SolicitudDeTrasladoEnPantalla>();

    Task<Resultado<EscrituraEnPantalla<TrasladoSolicitado>>> ITrasladosEnPantalla.Solicitar(SolicitarTrasladoEnPantallaEntrada entrada, CancellationToken cancelacion) => Pendiente<EscrituraEnPantalla<TrasladoSolicitado>>();

    Task<Resultado<ResultadoDeAccionDeTraslado>> ITrasladosEnPantalla.Actuar(AccionSobreTrasladoEntrada entrada, CancellationToken cancelacion) => Pendiente<ResultadoDeAccionDeTraslado>();

    Task<Resultado<ListadoDeSucursales>> ISucursalesEnPantalla.Consultar(CancellationToken cancelacion) => Pendiente<ListadoDeSucursales>();

    Task<Resultado<BloqueDePantalla<SucursalParaEditar>>> ISucursalesEnPantalla.ConsultarParaEditar(string codigoDeSucursal, CancellationToken cancelacion) => Pendiente<BloqueDePantalla<SucursalParaEditar>>();

    Task<Resultado<BloqueDePantalla<RecepcionEnPantalla>>> ISucursalesEnPantalla.ConsultarRecepcion(CancellationToken cancelacion) => Pendiente<BloqueDePantalla<RecepcionEnPantalla>>();

    Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> ISucursalesEnPantalla.Registrar(RegistrarSucursalEnPantallaEntrada entrada, CancellationToken cancelacion) => Pendiente<EscrituraEnPantalla<SucursalGuardada>>();

    Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> ISucursalesEnPantalla.Editar(EditarSucursalEnPantallaEntrada entrada, CancellationToken cancelacion) => Pendiente<EscrituraEnPantalla<SucursalGuardada>>();

    Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> ISucursalesEnPantalla.DesignarRecepcion(string codigoDeSucursal, CancellationToken cancelacion) => Pendiente<EscrituraEnPantalla<SucursalGuardada>>();

    Task<Resultado<ListadoDeRutas>> IRutasEnPantalla.Consultar(CancellationToken cancelacion) => Pendiente<ListadoDeRutas>();

    Task<Resultado<EscrituraEnPantalla<RutaDefinida>>> IRutasEnPantalla.Definir(DefinirRutaEnPantallaEntrada entrada, CancellationToken cancelacion) => Pendiente<EscrituraEnPantalla<RutaDefinida>>();
}

/// <summary>El respaldo de las pantallas de gestión; no pisa a una implementación ya registrada.</summary>
public static class PantallasDeGestionPendientesExtensiones
{
    public static IServiceCollection AgregarPantallasDeGestionPendientes(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        servicios.TryAddSingleton<IResumenDeSucursal, PantallasDeGestionPendientes>();
        servicios.TryAddSingleton<IInventarioEnPantalla, PantallasDeGestionPendientes>();
        servicios.TryAddSingleton<IAjustesEnPantalla, PantallasDeGestionPendientes>();
        servicios.TryAddSingleton<ITrasladosEnPantalla, PantallasDeGestionPendientes>();
        servicios.TryAddSingleton<ISucursalesEnPantalla, PantallasDeGestionPendientes>();
        servicios.TryAddSingleton<IRutasEnPantalla, PantallasDeGestionPendientes>();
        return servicios;
    }
}
