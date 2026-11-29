using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Pedidos;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BabelHub.Ecommerce.Infrastructure.Composicion;

/// <summary>
/// La composición del módulo Pedidos (<c>ecommerce-pedidos</c>): registra los adaptadores reales de lo que ya entregaron Plataforma y Auditoría —las reservas sobre el cliente del Inventario, los límites y la auditoría de la lectura del contacto— <b>solo si lo que necesitan ya está registrado</b>, y al final los dobles
/// provisionales de lo que falta (Biblioteca, Envíos, Identidad…) con su guarda de producción, que nombra cada puerto que siga con un doble. Se llama <b>después</b> de registrar Plataforma, Auditoría e Identidad. Los repositorios, los casos de uso y las fachadas públicas se suman con las tareas T14 a T31.
/// </summary>
public static class ComposicionDePedidos
{
    public static IServiceCollection AgregarPedidos(this IServiceCollection servicios, bool esProduccion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        if (Hay<IUnidadDeTrabajo>(servicios) && Hay<IConexionDeLaUnidadDeTrabajo>(servicios))
        {
            // El repositorio real (T28) sobre el esquema `pedidos` bajo `EjecutarComo(pedidos)`.
            servicios.TryAddScoped<AccesoAlEsquemaDePedidos>();
            servicios.TryAddScoped<IRepositorioDePedidos, RepositorioDePedidosPostgres>();
            // Va junto al de pedidos: la cancelación de una cuenta y la emisión lo usan en la misma transacción.
            servicios.TryAddScoped<IRepositorioDeDocumentos, RepositorioDeDocumentosPostgres>();
        }

        if (Hay<IClienteDelInventario>(servicios))
        {
            servicios.TryAddScoped<IReservasDelPedido, RestReservasDelPedido>();
        }

        if (Hay<IControlDeLimites>(servicios))
        {
            servicios.TryAddScoped<ILimitadorDePedidos, LimitadorDePedidosSobreLimites>();
        }

        if (Hay<IAuditoria>(servicios))
        {
            servicios.TryAddScoped<IAuditoriaDeContacto, AuditoriaDeContactoSobreAuditoria>();
        }

        // T30: la sucursal por su código, los generadores y los casos de uso de los trabajos de fondo (el anfitrión de la Api los hospeda, T32).
        // Las reglas de los datos del comprobante que Carrito pide por su puerto (ecommerce-comprobantes D04); van antes que los respaldos pendientes.
        servicios.TryAddSingleton<IReglasDelComprobante, ReglasDelComprobanteDePedidos>();
        servicios.TryAddSingleton<IGeneradorDeNumerosDePedido, AleatorioGeneradorDeNumerosDePedido>();
        servicios.TryAddSingleton<IGeneradorDeIdentificadoresDePedidos, GeneradorDeIdentificadoresDePedidos>();
        servicios.TryAddSingleton<IResolucionDeSucursal, CodigoResolucionDeSucursal>();
        servicios.TryAddScoped<AutorizadorDePedidos>();
        servicios.TryAddScoped<ControlesDeGestionDePedidos>();
        servicios.TryAddScoped<OrquestadorDeAnulaciones>();
        servicios.TryAddScoped<EntregarLineasDelPedido>();
        servicios.TryAddScoped<CompletarOperacionesEnCurso>();
        servicios.TryAddScoped<MarcarLineasNoRecogidas>();
        servicios.TryAddScoped<LiberarContactoDeIntenciones>();
        servicios.TryAddScoped<AnonimizarContactosVencidos>();
        servicios.TryAddScoped<RevisarPedidosSinEstadoFinal>();
        // Las fachadas públicas por rol y las lecturas para otros módulos (ECO-6f): delgadas traducciones a los casos de uso, sin reglas.
        servicios.TryAddScoped<ConsultasDePedidos>();
        servicios.TryAddScoped<OperarLineasDelPedido>();
        servicios.TryAddScoped<CancelarPedidoDelCliente>();
        servicios.TryAddScoped<AnularPedido>();
        servicios.TryAddScoped<ReintentarReembolsoDeAnulacion>();
        servicios.TryAddScoped<OperacionesFallidasDePedidos>();
        servicios.TryAddScoped<IPedidosDelCliente, PedidosDelClienteDeLaAplicacion>();
        servicios.TryAddScoped<IGestionDeRecojo, GestionDeRecojoDeLaAplicacion>();
        // Las cifras y los números de pedido de las pantallas de gestión (web-paneles-de-gestion T12).
        servicios.TryAddScoped<IPedidosParaPanelesDeSucursal, PanelesDeSucursalDePedidos>();
        // Las cifras de ventas y pedidos de los indicadores (ecommerce-indicadores T08, T09).
        servicios.TryAddScoped<ICifrasDeVentas, CifrasDeVentasDeLaAplicacion>();
        servicios.TryAddScoped<IGestionDeDespacho, GestionDeDespachoDeLaAplicacion>();
        servicios.TryAddScoped<IAdministracionDePedidos, AdministracionDePedidosDeLaAplicacion>();
        servicios.TryAddScoped<IPedidosParaEnvios, PedidosParaEnviosDeLaAplicacion>();
        servicios.TryAddScoped<IPedidosParaDevoluciones, PedidosParaDevolucionesDeLaAplicacion>();
        servicios.TryAddScoped<IBusquedaEnPedidos, BusquedaEnPedidosDeLaAplicacion>();
        servicios.TryAddEnumerable(ServiceDescriptor.Scoped<IProveedorDeSugerencias, ProveedorDeSugerenciasDePedidos>());
        servicios.TryAddScoped<IContactoDeEntregaDelPedido, ContactoDeEntregaDelPedidoDeLaAplicacion>();
        servicios.TryAddScoped<IProgresoDeEnvios, AvanzarLineasPorEnvio>();
        servicios.TryAddSingleton<AcotadorDeAlertasDePedidos>();
        servicios.TryAddScoped<IReceptorDeEstadosDeTraslado, RecibirEstadoDeTraslado>();
        // La compra aprobada de Pagos crea el pedido (PED-30..PED-38): sin esto el host usaría el doble «sin pedidos» de Pagos y ninguna compra dejaría un pedido.
        // Pagos registra su doble «sin pedidos» al componerse (antes que este módulo) y un TryAdd no lo pisaría: se reemplaza solo si lo que hay es ese doble.
        if (servicios.FirstOrDefault(d => d.ServiceType == typeof(IConfirmacionDeCompra) && d.ImplementationType == typeof(Pagos.ConfirmacionDeCompraSinPedidos)) is { } provisional)
        {
            servicios.Remove(provisional);
        }

        servicios.TryAddScoped<IConfirmacionDeCompra, ConfirmarCompra>();
        servicios.TryAddEnumerable(ServiceDescriptor.Scoped<IPendientesDeCuenta, ContarPendientesDePedidos>());
        servicios.TryAddScoped<IPendientesDeCuentaPorTipo, ContarPendientesDePedidos>();
        servicios.TryAddEnumerable(ServiceDescriptor.Scoped<IAplicadorDeCancelacion, AnonimizarContactoDeUnaCuenta>());
        AgregarLosComprobantes(servicios);

        return servicios.AgregarDoblesProvisionalesDePedidos(esProduccion);
    }

    /// <summary>
    /// Registra los cinco trabajos de fondo de Pedidos y el servicio que los corre (T32). <paramref name="alcanceDeSistema"/> lo da la Api: fija el actor «sistema» alrededor de cada corrida (la Infraestructura no lo fija).
    /// El servicio hospedado lo añade la Api solo en el modo normal. Se llama <b>después</b> de <see cref="AgregarPedidos"/>.
    /// </summary>
    public static IServiceCollection AgregarTrabajosDeFondoDePedidos(this IServiceCollection servicios, Func<IServiceProvider, AlcanceDeSistemaDePedidos> alcanceDeSistema)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(alcanceDeSistema);
        // Los trabajos de los comprobantes, solo los que quedaron compuestos.
        var conNotas = Hay<EmitirNotasDeAnulacion>(servicios);
        var conCierres = Hay<CerrarAnonimizacionesPendientes>(servicios);
        var conDepuracion = Hay<DepurarComprobantesVencidos>(servicios);
        servicios.TryAddSingleton(sp =>
        {
            var fabrica = sp.GetRequiredService<IServiceScopeFactory>();
            var registro = sp.GetRequiredService<IRegistroDeTrabajosDeFondo>();
            var alcance = alcanceDeSistema(sp);
            var alertas = new AlertasTecnicasPorCorrida(fabrica);
            var reloj = sp.GetRequiredService<IReloj>();
            return new ServicioDeTrabajosDePedidos(
            [
                .. TrabajosDePedidos.Todos(fabrica, registro, alcance, alertas, reloj),
                .. TrabajosDeComprobantes.Todos(fabrica, registro, alcance, alertas, reloj, conNotas, conCierres, conDepuracion),
            ]);
        });
        return servicios;
    }

    /// <summary>
    /// Los comprobantes (<c>ecommerce-comprobantes</c> T09, T10): se componen solo con su repositorio, la auditoría y la configuración; lo que además depende de Pagos, de Identidad o del registro de supresiones, solo con ellos. Se registran antes que los
    /// respaldos pendientes, que no los pisan. La configuración del comercio se valida al arrancar (CPB-25).
    /// </summary>
    private static void AgregarLosComprobantes(IServiceCollection servicios)
    {
        if (!(Hay<IRepositorioDeDocumentos>(servicios) && Hay<IAuditoria>(servicios) && Hay<IConfiguration>(servicios)))
        {
            return;
        }

        servicios.TryAddSingleton(sp =>
        {
            var entorno = sp.GetService<IHostEnvironment>();
            return OpcionesDelComercio.Cargar(sp.GetRequiredService<IConfiguration>(), permitirHttp: entorno is not null && (entorno.IsDevelopment() || entorno.IsEnvironment("Test")));
        });
        servicios.TryAddSingleton<IEmisorDeLosComprobantes>(sp => sp.GetRequiredService<OpcionesDelComercio>());
        servicios.TryAddSingleton<IDireccionDeVerificacion>(sp => sp.GetRequiredService<OpcionesDelComercio>());
        servicios.ValidarElComercioAlArrancar();
        servicios.TryAddSingleton<IGeneradorDeCodigosDeVerificacion, AleatorioGeneradorDeCodigosDeVerificacion>();
        servicios.TryAddScoped<IEmisionDeComprobantes, EmisionDeComprobantes>();
        servicios.TryAddScoped<ConsultasDeComprobantes>();
        servicios.TryAddScoped<ConsultaDeNotasPendientes>();
        servicios.TryAddScoped<DepurarComprobantesVencidos>();
        servicios.TryAddSingleton<AlcanceComoSistema>();
        servicios.TryAddScoped<PasoDeRestauracionDeComprobantes>();
        servicios.TryAddScoped<ReaplicarAnonimizacionDeComprobante>();
        servicios.TryAddSingleton<IAplicadorDeAnonimizacionDeComprobante, AplicadorDeAnonimizacionEnAlcance>();
        servicios.TryAddEnumerable(ServiceDescriptor.Singleton<IPasoDeRestauracion, PasoDeRestauracionDeComprobantesEnAlcance>());
        if (Hay<IReembolsosCompletados>(servicios))
        {
            servicios.TryAddScoped<EmitirNotasDeAnulacion>();
        }

        if (Hay<IRegistroDeSupresiones>(servicios))
        {
            servicios.TryAddScoped<CierreDeAnonimizaciones>();
            servicios.TryAddScoped<CerrarAnonimizacionesPendientes>();
            if (Hay<ILecturaDeSolicitudesDeDatos>(servicios))
            {
                servicios.TryAddScoped<AnonimizarComprobanteAPedido>();
                servicios.TryAddScoped<IComprobantesDelPedido, ComprobantesDelPedido>();
            }
        }
    }

    private static bool Hay<T>(IServiceCollection servicios) => servicios.Any(d => d.ServiceType == typeof(T));
}
