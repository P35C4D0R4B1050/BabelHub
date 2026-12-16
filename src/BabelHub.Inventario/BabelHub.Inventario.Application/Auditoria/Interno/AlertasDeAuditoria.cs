using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Domain.Auditoria;
using AlertaAgrupada = BabelHub.Inventario.Domain.Auditoria.AlertaDeSeguridad;

namespace BabelHub.Inventario.Application.Auditoria.Interno;

/// <summary>
/// Los motivos del catálogo cerrado de alertas (D06): un motivo que no está aquí no se guarda con su código (un texto libre de una excepción filtraría
/// datos). Cada motivo declara su clase y si se puede enviar por correo: la alerta originada por el propio correo no se envía por correo (AUD-29).
/// </summary>
public static class MotivosDeAlerta
{
    /// <summary>Alerta de seguridad: más de 10 accesos denegados en 5 minutos (SEG-09).</summary>
    public const string AccesosDenegados = "accesos-denegados";

    /// <summary>Alerta de seguridad: más de 20 ingresos fallidos en 5 minutos (SEG-09).</summary>
    public const string IngresosFallidos = "ingresos-fallidos";

    public const string AuditoriaNoDisponible = MotivosDeAlertaDeAuditoria.AuditoriaNoDisponible;
    public const string CredencialDeServicioAnteriorEnUso = "credencial-de-servicio-anterior-en-uso";
    public const string DependenciaNoNecesariaFallida = "dependencia-no-necesaria-fallida";
    public const string TrabajoDeFondoDetenido = "trabajo-de-fondo-detenido";
    public const string MemoriaDeContadoresAlta = "memoria-de-contadores-alta";
    public const string VerificadorDeCredencialesSinClaves = "verificador-de-credenciales-sin-claves";
    public const string RevocacionDeSesionesPendiente = "revocacion-de-sesiones-pendiente";

    /// <summary>No se pudo guardar un rechazo en el acumulado de límites (la protección sigue, AUD-28).</summary>
    public const string AcumuladoDeLimitesNoDisponible = "acumulado-de-limites-no-disponible";

    /// <summary>Identidad no respondió el conteo de ingresos fallidos: el límite sigue protegiendo con el conteo local (T10).</summary>
    public const string ConteoDeIngresosNoDisponible = "conteo-de-ingresos-no-disponible";

    /// <summary>Un motivo que ningún catálogo conoce: se conserva la alerta con este código en vez de perderla (el código original no se guarda).</summary>
    public const string MotivoNoCatalogado = "motivo-de-alerta-no-catalogado";

    /// <summary>El correo de las alertas falló: <b>no se envía por correo</b> (bucle) y se reintenta (AUD-40).</summary>
    public const string CorreoDeAlertasNoDisponible = "correo-de-alertas-no-disponible";

    /// <summary>Pasaron 24 horas sin una depuración diaria exitosa (AUD-31).</summary>
    public const string DepuracionDiariaSinExito = "depuracion-diaria-sin-exito";

    /// <summary>Pasaron 24 horas sin entregar la baja de un titular al Inventario (AUD-32, IDE-64).</summary>
    public const string BajaDeTitularSinEntregar = "baja-de-titular-sin-entregar";

    /// <summary>Un traslado vinculado sigue sin aprobar a las 48 horas (TRA-22).</summary>
    public const string TrasladoVinculadoSinAprobar = "traslado-vinculado-sin-aprobar";

    /// <summary>Un aviso de traslado del buzón no llegó al E-commerce: más de 24 horas sin entregarse (TRA-10).</summary>
    public const string AvisoDeTrasladoNoEntregado = "aviso-de-traslado-no-entregado";

    /// <summary>El estado de un traslado de pedido lleva 24 horas sin entregarse al E-commerce (TRA-11); la alerta sale una vez.</summary>
    public const string EstadoDeTrasladoSinEntregar = "estado-de-traslado-sin-entregar";

    /// <summary>El E-commerce rechazó un mensaje del buzón de traslados con un error permanente (400, 404, 409 o 422) o la carga guardada no es válida: no se reintenta.</summary>
    public const string EntregaDeTrasladoConErrorPermanente = "entrega-de-traslado-con-error-permanente";

    /// <summary>El E-commerce rechazó la credencial de servicio del Inventario (401 o 403): los mensajes quedan fallidos para reencolarlos a mano al corregirla.</summary>
    public const string CredencialDelEcommerceRechazada = "credencial-del-ecommerce-rechazada";

    public const string RetomaDePagosFallida = "retoma-de-pagos-fallida";

    public const string ReservasConfirmadasInconsistentes = "reservas-confirmadas-inconsistentes";

    public const string ReservaConfirmadaInexistente = "reserva-confirmada-inexistente";

    public const string ReservaConfirmadaSinLiberar = "reserva-confirmada-sin-liberar";

    public const string ReintentoDeReembolsosFallido = "reintento-de-reembolsos-fallido";

    public const string RegistroDelCobroFallido = "registro-del-cobro-fallido";

    public const string ReembolsoPedidoSinRegistrar = "reembolso-pedido-sin-registrar";

    public const string PurgaDeContactoFallida = "purga-de-contacto-fallida";

    public const string ConsultaDePagoFallida = "consulta-de-pago-fallida";

    public const string ConfirmacionDeCompraFallida = "confirmacion-de-compra-fallida";

    public const string CompraAprobadaSinReferencia = "compra-aprobada-sin-referencia";

    public const string CompraAprobadaSinCompletar = "compra-aprobada-sin-completar";

    public const string CompensacionNoAplicable = "compensacion-no-aplicable";

    public const string CompensacionDeCompraFallida = "compensacion-fallida";

    public const string CobroDudosoParaConciliar = "cobro-dudoso-para-conciliar";

    public const string CierreDeIntencionesFallido = "cierre-de-intenciones-fallido";

    public const string TrabajoDePagosSinCorrer = "trabajo-de-pagos-sin-correr";

    public const string CargoDuplicadoParaConciliar = "cargo-duplicado-para-conciliar";

    public const string AvisoDePagoFallido = "aviso-de-pago-fallido";

    public const string AvisoACarritoFallido = "aviso-a-carrito-fallido";

    public const string CompraAprobadaSinPedidoALos30Dias = "compra-aprobada-sin-pedido-a-los-30-dias";

    public const string AnonimizacionDeHojasSinCorrer = "anonimizacion-de-hojas-sin-correr";

    public const string VinculacionInicialDeHojasSinCompletar = "vinculacion-inicial-de-hojas-sin-completar";

    /// <summary>Las alertas del Inventario no se pudieron leer (AUD-38): el E-commerce sigue y lo reintenta.</summary>
    public const string LecturaDeAlertasDelInventarioNoDisponible = "lectura-de-alertas-del-inventario-no-disponible";

    /// <summary>Una lectura de datos del Inventario llegó sin actor (un defecto de composición: el alcance por sucursal devolvería cero filas sin error, INV-1a).</summary>
    public const string AlcanceDeDatosSinActor = "alcance-de-datos-sin-actor";

    /// <summary>Más de 200 confirmaciones de reservas en 5 minutos (INV-2b): solo avisa.</summary>
    public const string ConfirmacionesDeReservasAnomalas = "confirmaciones-de-reservas-anomalas";

    /// <summary>Más de 200 liberaciones de reservas en 5 minutos (INV-2b): solo avisa.</summary>
    public const string LiberacionesDeReservasAnomalas = "liberaciones-de-reservas-anomalas";

    /// <summary>Muchas unidades de un libro apartadas en una sucursal en 15 minutos (SEL-47): solo avisa.</summary>
    public const string ConcentracionDeReservas = "concentracion-de-reservas";

    /// <summary>Más de 20 bajas de titular en un minuto (SEL-34, AM31): solo avisa, la baja nunca se rechaza.</summary>
    public const string BajasDeTitularAnomalas = "bajas-de-titular-anomalas";

    /// <summary>Muchas acciones bloqueadas por textos legales pendientes en una ventana de 15 minutos (WEB-47): no cuenta para SEG-09.</summary>
    public const string BloqueosPorTextosPendientes = "bloqueos-por-textos-pendientes";

    /// <summary>La cuota diaria de correo llegó al 80 % (IDE-73).</summary>
    public const string CuotaDeCorreoAlta = "cuota-de-correo-alta";

    /// <summary>El cupo de códigos de verificación y de recuperación llegó al 80 % (IDE-73).</summary>
    public const string CupoDeCodigosAlto = "cupo-de-codigos-alto";

    /// <summary>Alerta de seguridad: se reutilizó una renovación ya rotada y se revocó su familia (D02, IDE-14).</summary>
    public const string RenovacionReutilizada = "renovacion-reutilizada";

    /// <summary>El Notificador rechazó la plantilla o los campos del aviso de un envío (ENV-06).</summary>
    public const string EnvioAvisoRechazado = "envio-aviso-rechazado";

    /// <summary>El operador logístico devolvió un número de guía que ya pertenece a otro envío (ENV-04).</summary>
    public const string EnvioGuiaRepetida = "envio-guia-repetida";

    /// <summary>Pedidos no recibió el avance de un envío (guía generada, en reparto o entregado) en más de una hora.</summary>
    public const string EnvioProgresoSinInformar = "envio-progreso-sin-informar";

    /// <summary>Una guía de un envío cancelado quedó sin uso en el operador logístico y hay que avisarle (R05).</summary>
    public const string EnvioGuiaSinUso = "envio-guia-sin-uso";

    /// <summary>El archivo de una edición digital falta en el almacén de objetos al pedir una descarga (BIB-13); agrupada por edición y hora, sin datos del cliente.</summary>
    public const string BibliotecaArchivoFaltante = "biblioteca-archivo-faltante";

    /// <summary>Un trabajo de fondo de Pedidos falló varias veces seguidas o dejó de correr.</summary>
    public const string TrabajoDePedidosSinCorrer = "trabajo-de-pedidos-sin-correr";

    /// <summary>Pasaron 24 horas sin una depuración de contactos de pedidos con éxito (PED-39).</summary>
    public const string DepuracionDePedidosSinExito = "depuracion-de-pedidos-sin-exito";

    /// <summary>Pasaron 24 horas sin liberar el contacto de una intención de pago que Pedidos ya guardó (PED-35).</summary>
    public const string ContactoDePedidoSinLiberar = "contacto-de-pedido-sin-liberar";

    /// <summary>Una nota de anulación lleva más de 24 horas sin poder emitirse desde que se completó su reembolso (<c>ecommerce-comprobantes</c> CPB-26).</summary>
    public const string NotaDeAnulacionPendiente = "nota-de-anulacion-pendiente";

    /// <summary>La depuración de los datos de los comprobantes lleva más de 24 horas sin lograrse (<c>ecommerce-comprobantes</c> CPB-30).</summary>
    public const string DepuracionDeComprobantesSinExito = "depuracion-de-comprobantes-sin-exito";

    /// <summary>Una anonimización a pedido de un comprobante lleva más de 24 horas sin su cierre en el registro de supresiones (<c>ecommerce-comprobantes</c> CPB-31).</summary>
    public const string AnonimizacionDeComprobanteSinCierre = "anonimizacion-de-comprobante-sin-cierre";

    /// <summary>Una anulación o una entrega de pedido quedó fallida: su reanudación no pudo completarla y alguien debe revisarla.</summary>
    public const string PedidoOperacionFallida = "pedido-operacion-fallida";

    /// <summary>Al marcar líneas no recogidas, el Inventario respondió que la reserva de una línea ya estaba cerrada.</summary>
    public const string PedidoLiberacionNoRecogidoYaCerrada = "pedido-liberacion-no-recogido-ya-cerrada";

    /// <summary>Al anular un pedido, el Inventario respondió que la reserva de una línea ya estaba cerrada.</summary>
    public const string PedidoLiberacionDeAnulacionYaCerrada = "pedido-liberacion-de-anulacion-ya-cerrada";

    /// <summary>El Inventario informó el estado de un traslado de un pedido o de una línea que Pedidos no conoce.</summary>
    public const string PedidoEstadoDeTrasladoInexistente = "pedido-estado-de-traslado-de-un-pedido-o-linea-inexistente";

    /// <summary>El Inventario informó el estado de un traslado de una línea que ya estaba anulada.</summary>
    public const string PedidoEstadoDeTrasladoDeLineaAnulada = "pedido-estado-de-traslado-de-una-linea-anulada";

    /// <summary>Un trabajo de fondo de Carrito no corrió en el plazo esperado.</summary>
    public const string CarritoTrabajoSinCorrer = "carrito-trabajo-sin-correr";

    /// <summary>Hay checkouts de Carrito con el pago pendiente más tiempo del permitido.</summary>
    public const string CarritoCheckoutsConElPagoPendienteDemasiado = "carrito-checkouts-con-el-pago-pendiente-demasiado";

    /// <summary>La clave de idempotencia de una reserva de Carrito chocó con otra reserva distinta.</summary>
    public const string CarritoClaveDeReservaEnConflicto = "carrito-clave-de-reserva-en-conflicto";

    /// <summary>Carrito intentó liberar la reserva de un pedido que ya estaba confirmado (T26c).</summary>
    public const string CarritoLiberacionDeUnPedidoConfirmado = "carrito-liberacion-de-un-pedido-confirmado";

    /// <summary>La portada no pudo leer el catálogo a tiempo (web-muestrario-de-portada, MUE-17).</summary>
    public const string PortadaSinCatalogo = "portada-sin-catalogo";

    /// <summary>La portada no confirmó a tiempo la disponibilidad de alguna impresa (MUE-10, MUE-17).</summary>
    public const string PortadaSinDisponibilidad = "portada-sin-disponibilidad";

    /// <summary>El gasto estimado del día en el proveedor del asistente alcanzó el tope (asistente-compra-ia ASI-24, D08): una por día.</summary>
    public const string AsistenteTopeDeGastoAlcanzado = "asistente-tope-de-gasto-alcanzado";

    /// <summary>El catálogo compacto del asistente pasó su tope y se recortó (asistente-compra-ia D02).</summary>
    public const string AsistenteCatalogoRecortado = "asistente-catalogo-recortado";
}

/// <summary>El catálogo cerrado de motivos de alerta de los dos servicios (D06). Otros módulos publican por <see cref="IAlertas"/> con estos códigos.</summary>
public static class CatalogoDeAlertasDeAuditoria
{
    public static CatalogoDeMotivosDeAlerta Crear() => new(
    [
        new(MotivosDeAlerta.AccesosDenegados, ClaseDeAlerta.Seguridad),
        new(MotivosDeAlerta.IngresosFallidos, ClaseDeAlerta.Seguridad),
        new(MotivosDeAlerta.AuditoriaNoDisponible, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CredencialDeServicioAnteriorEnUso, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.DependenciaNoNecesariaFallida, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.TrabajoDeFondoDetenido, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.MemoriaDeContadoresAlta, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.VerificadorDeCredencialesSinClaves, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.RevocacionDeSesionesPendiente, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.AcumuladoDeLimitesNoDisponible, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.ConteoDeIngresosNoDisponible, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.MotivoNoCatalogado, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CorreoDeAlertasNoDisponible, ClaseDeAlerta.Tecnica, enviablePorCorreo: false),
        new(MotivosDeAlerta.DepuracionDiariaSinExito, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.BajaDeTitularSinEntregar, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.TrasladoVinculadoSinAprobar, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.AvisoDeTrasladoNoEntregado, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.EstadoDeTrasladoSinEntregar, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.EntregaDeTrasladoConErrorPermanente, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CredencialDelEcommerceRechazada, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.RetomaDePagosFallida, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.ReservasConfirmadasInconsistentes, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.ReservaConfirmadaInexistente, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.ReservaConfirmadaSinLiberar, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.ReintentoDeReembolsosFallido, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.RegistroDelCobroFallido, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.ReembolsoPedidoSinRegistrar, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.PurgaDeContactoFallida, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.ConsultaDePagoFallida, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.ConfirmacionDeCompraFallida, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CompraAprobadaSinReferencia, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CompraAprobadaSinCompletar, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CompensacionNoAplicable, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CompensacionDeCompraFallida, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CobroDudosoParaConciliar, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CierreDeIntencionesFallido, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.TrabajoDePagosSinCorrer, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CargoDuplicadoParaConciliar, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.AvisoDePagoFallido, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.AvisoACarritoFallido, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CompraAprobadaSinPedidoALos30Dias, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.AnonimizacionDeHojasSinCorrer, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.VinculacionInicialDeHojasSinCompletar, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.LecturaDeAlertasDelInventarioNoDisponible, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.AlcanceDeDatosSinActor, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.ConfirmacionesDeReservasAnomalas, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.LiberacionesDeReservasAnomalas, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.ConcentracionDeReservas, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.BajasDeTitularAnomalas, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.BloqueosPorTextosPendientes, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CuotaDeCorreoAlta, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CupoDeCodigosAlto, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.RenovacionReutilizada, ClaseDeAlerta.Seguridad),
        new(MotivosDeAlerta.EnvioAvisoRechazado, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.EnvioGuiaRepetida, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.EnvioProgresoSinInformar, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.EnvioGuiaSinUso, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.BibliotecaArchivoFaltante, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.TrabajoDePedidosSinCorrer, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.DepuracionDePedidosSinExito, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.ContactoDePedidoSinLiberar, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.NotaDeAnulacionPendiente, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.DepuracionDeComprobantesSinExito, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.AnonimizacionDeComprobanteSinCierre, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.PedidoOperacionFallida, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.PedidoLiberacionNoRecogidoYaCerrada, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.PedidoLiberacionDeAnulacionYaCerrada, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.PedidoEstadoDeTrasladoInexistente, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.PedidoEstadoDeTrasladoDeLineaAnulada, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CarritoTrabajoSinCorrer, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CarritoCheckoutsConElPagoPendienteDemasiado, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CarritoClaveDeReservaEnConflicto, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.CarritoLiberacionDeUnPedidoConfirmado, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.PortadaSinCatalogo, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.PortadaSinDisponibilidad, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.AsistenteTopeDeGastoAlcanzado, ClaseDeAlerta.Tecnica),
        new(MotivosDeAlerta.AsistenteCatalogoRecortado, ClaseDeAlerta.Tecnica),
    ]);
}

/// <summary>
/// Almacén de las alertas del servicio (el registro técnico, <c>auditoria.alertas</c>, T22 y T25): la Infraestructura lo implementa. Las operaciones
/// de escritura corren dentro de la transacción de <see cref="IUnidadDeTrabajo"/>; las alertas no son registros de auditoría y pueden cambiar.
/// </summary>
public interface IAlmacenDeAlertas
{
    /// <summary>La alerta más reciente del servicio y motivo, con bloqueo asesor por servicio y motivo en la transacción en curso: dos ocurrencias simultáneas no abren dos alertas.</summary>
    Task<AlertaAgrupada?> UltimaDelMotivoParaActualizar(ServicioDeOrigen servicio, string motivo, CancellationToken cancelacion = default);

    /// <summary>
    /// La alerta por su identificador. <b>Dentro de una unidad de trabajo toma el mismo bloqueo asesor por servicio y motivo</b> que <see cref="UltimaDelMotivoParaActualizar"/>, o <see cref="Guardar"/> actualiza
    /// por columnas (<c>ocurrencias = ocurrencias + 1</c>, <c>revisadas_hasta = GREATEST(…)</c>): marcar como revisada y sumar una ocurrencia al mismo tiempo no pueden pisarse (AUD-34, AUD-39); la
    /// prueba de concurrencia con PostgreSQL real es de AUD-4.
    /// </summary>
    Task<AlertaAgrupada?> Obtener(string id, CancellationToken cancelacion = default);

    /// <summary>Inserta la alerta o actualiza la existente (mismo identificador).</summary>
    Task Guardar(AlertaAgrupada alerta, CancellationToken cancelacion = default);

    /// <summary>
    /// Las alertas de seguridad del servicio de la más reciente a la más antigua por <c>(última ocurrencia, identificador)</c>, a partir de la posición
    /// indicada (excluida) y hasta <paramref name="maximo"/>; las técnicas no tienen pantalla.
    /// </summary>
    Task<IReadOnlyList<AlertaAgrupada>> ListarDeSeguridad(PosicionDeAlerta? despuesDe, int maximo, CancellationToken cancelacion = default);

    /// <summary>
    /// Las alertas (de seguridad y técnicas) con ocurrencia posterior a <paramref name="desde"/> (lectura del Inventario por el E-commerce, AUD-38), <b>en orden ascendente por <c>(última ocurrencia, id)</c></b> y hasta
    /// <paramref name="maximo"/>: si hay más, el lector sigue desde la última que vio (la marca avanza solo hasta ahí).
    /// </summary>
    Task<IReadOnlyList<AlertaAgrupada>> Desde(DateTimeOffset desde, int maximo, CancellationToken cancelacion = default);
}

/// <summary>La posición de una alerta en el orden de la lista: su última ocurrencia (UTC) y su identificador.</summary>
public sealed record PosicionDeAlerta(DateTimeOffset UltimaOcurrencia, string Id);
