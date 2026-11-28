using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.IntegrationTests.Gestion;

internal sealed partial class PantallasFalsas
{
    /// <summary>Todo responde «sin permiso», como cuando lo rechaza el caso de uso o el Inventario.</summary>
    public static PantallasFalsas QueTodoLoRechazan()
    {
        static Resultado<T> No<T>() => Resultado<T>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Prohibido, "fuera-de-sucursal"));
        return new PantallasFalsas
        {
            Resumen = _ => No<ResumenDeSucursalEnPantalla>(),
            Inventario = _ => No<InventarioEnPantalla>(),
            Formulario = (_, _) => No<FormularioDeAjusteEnPantalla>(),
            Registro = _ => No<ResultadoDeAjusteEnPantalla>(),
            Historial = _ => No<HistorialDeAjustesEnPantalla>(),
            DeSucursal = _ => No<TrasladosDeSucursalEnPantalla>(),
            DeLaRed = _ => No<TrasladosDeLaRedEnPantalla>(),
            Preparacion = _ => No<SolicitudDeTrasladoEnPantalla>(),
            Solicitud = _ => No<EscrituraEnPantalla<TrasladoSolicitado>>(),
            Accion = _ => No<ResultadoDeAccionDeTraslado>(),
            Sucursales = No<ListadoDeSucursales>,
            ParaEditar = _ => No<BloqueDePantalla<SucursalParaEditar>>(),
            Recepcion = No<BloqueDePantalla<RecepcionEnPantalla>>,
            Guardado = _ => No<EscrituraEnPantalla<SucursalGuardada>>(),
            Rutas = No<ListadoDeRutas>,
            Ruta = _ => No<EscrituraEnPantalla<RutaDefinida>>(),
        };
    }

    /// <summary>Todas las lecturas responden con un dato de muestra.</summary>
    public static PantallasFalsas ConDatos()
    {
        static Resultado<T> Si<T>(T valor) => Resultado<T>.Exito(valor);
        IReadOnlyList<OpcionDeSucursal> red = [new("lima", "Lima"), new("cusco", "Cusco")];
        var libro = Muestras.Libro();
        var traslado = MuestrasDeTraslados.Fila(
            42, EstadoDeTrasladoDeGestion.Solicitado, Muestras.Ayacucho, Muestras.Lima, acciones: [AccionDeTraslado.Aprobar, AccionDeTraslado.Rechazar, AccionDeTraslado.RegistrarGuia]);
        var traslados = Muestras.Con(Muestras.Pagina<FilaDeTraslado>([traslado]));
        var existencia = new FilaDeInventario(libro, 5, 1, 4, 2, EstadoDeStockDeGestion.Normal);
        var ajuste = new FilaDeAjuste(Guid.NewGuid(), DateTimeOffset.UnixEpoch, libro, MotivoDeAjusteDeGestion.Merma, new ResponsableEnPantalla(TipoDeResponsable.QuienMira), 5, 4, "nota");
        return new PantallasFalsas
        {
            Inventario = c => Si(Muestras.Inventario(c.CodigoDeSucursal, existencia)),
            Formulario = (_, _) => Si(new FormularioDeAjusteEnPantalla(
                Muestras.Ayacucho, libro, Muestras.Con(new ExistenciaEnPantalla(true, new TotalesDeStock(5, 1, 4))), [MotivoDeAjusteDeGestion.Merma], "envio")),
            Historial = _ => Si(new HistorialDeAjustesEnPantalla(Muestras.Ayacucho, true, Muestras.Con(Muestras.Pagina<FilaDeAjuste>([ajuste])))),
            DeSucursal = _ => Si(new TrasladosDeSucursalEnPantalla(Muestras.Ayacucho, traslados, traslados with { })),
            DeLaRed = _ => Si(new TrasladosDeLaRedEnPantalla(Muestras.Con(red), traslados)),
            Preparacion = p => Si(new SolicitudDeTrasladoEnPantalla(
                p.SucursalDeLaPantalla is null ? null : Muestras.Ayacucho, p.SucursalDeLaPantalla is null ? Muestras.Con(red) : null, EstadoDeLaBusqueda.Completa, [libro], null, p.Destino, null)),
            Sucursales = () => Si(new ListadoDeSucursales(
                Muestras.Con<IReadOnlyList<FilaDeSucursal>>(
                [
                    new FilaDeSucursal("lima", "Lima", "Lima", true, Muestras.Con(new EncargadoEnPantalla(null)), Muestras.Con(new TotalesDeStock(1, 0, 1)), Muestras.Con(0)),
                ]),
                new TotalDeLaRed(Muestras.Con(new TotalesDeStock(1, 0, 1)), Muestras.Con(0)))),
            ParaEditar = c => Si(Muestras.Con(new SucursalParaEditar(c, "Lima", "Lima", null))),
            Recepcion = () => Si(Muestras.Con(new RecepcionEnPantalla(red, "lima"))),
            Rutas = () => Si(new ListadoDeRutas(Muestras.Con<IReadOnlyList<FilaDeRuta>>([new FilaDeRuta(Muestras.Lima, Muestras.Ayacucho, 2)]), Muestras.Con(red))),
        };
    }
}
