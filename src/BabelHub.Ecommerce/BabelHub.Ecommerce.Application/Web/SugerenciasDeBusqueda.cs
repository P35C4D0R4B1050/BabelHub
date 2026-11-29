using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web;

/// <summary>Las claves de las listas con búsqueda o filtros (<c>web-busqueda-en-listas</c> spec §5); por qué datos busca cada una y qué sugiere lo fija <c>ListaBuscable</c> (Dominio de <c>Web</c>).</summary>
public static class ClavesDeListas
{
    public const string CatalogoDeLaTienda = "catalogo-de-la-tienda";
    public const string MisPedidos = "mis-pedidos";
    public const string MiBiblioteca = "mi-biblioteca";
    public const string MisDevoluciones = "mis-devoluciones";
    public const string MisHojas = "mis-hojas";
    public const string MisSolicitudesSobreDatos = "mis-solicitudes-sobre-datos";
    public const string PedidosDeRecojo = "pedidos-de-recojo";
    public const string DevolucionesDeLaSucursal = "devoluciones-de-la-sucursal";
    public const string Envios = "envios";
    public const string PedidosADomicilio = "pedidos-a-domicilio";
    public const string Pedidos = "pedidos";
    public const string OperacionesFallidas = "operaciones-fallidas";
    public const string DevolucionesYReportes = "devoluciones-y-reportes";
    public const string Reembolsos = "reembolsos";
    public const string Hojas = "hojas-de-reclamacion";
    public const string SolicitudesSobreDatos = "solicitudes-sobre-datos";
    public const string Usuarios = "usuarios";
    public const string AyudasDeLaBiblioteca = "ayudas-de-la-biblioteca";
    public const string BibliotecaDeUnCliente = "biblioteca-de-un-cliente";
    public const string CatalogoNacional = "catalogo-nacional";
    public const string IngresosDeUnaEdicion = "ingresos-de-una-edicion";
    public const string CostosDeEnvio = "costos-de-envio";
    public const string Alertas = "alertas-de-seguridad";
    public const string InventarioDeSucursal = "inventario-de-sucursal";
    public const string HistorialDeAjustes = "historial-de-ajustes";
    public const string TrasladosDeSucursal = "traslados-de-la-sucursal";
    public const string TrasladosDeLaRed = "traslados-de-la-red";
    public const string Sucursales = "sucursales";
    public const string Rutas = "rutas";
}

/// <summary>Una petición de sugerencias tal como llega de la dirección: la lista, lo escrito y, si la pantalla es de una sucursal o de la biblioteca de un cliente, cuál.</summary>
public sealed record ConsultaDeSugerencias(string? Lista, string? Texto, string? SucursalDeLaPantalla = null, Guid? CuentaDeLaPantalla = null)
{
    public override string ToString() => $"{nameof(ConsultaDeSugerencias)} {{ Lista = {Lista} }}";
}

/// <summary>
/// El cupo propio de las sugerencias (BUS-22): 20 por minuto de la persona con sesión o, sin ella, del origen. Se reserva antes de cualquier otra comprobación, también en una petición que después se corta antes de llegar a las sugerencias.
/// </summary>
public interface ICupoDeSugerencias
{
    /// <summary>Reserva una petición: devuelve el rechazo (límite excedido o servicio no disponible) o nada si puede seguir.</summary>
    Task<ErrorDeAplicacion?> Reservar(CancellationToken cancelacion = default);
}

/// <summary>
/// Las sugerencias de una lista (BUS-07, BUS-08, BUS-19 a BUS-21), con el cupo ya reservado por <see cref="ICupoDeSugerencias"/>: comprueba la lista y lo escrito (de 3 a 100 caracteres), deja que el dueño compruebe el acceso y devuelve hasta 8,
/// primero las que empiezan por lo escrito. Solo los tipos por los que la lista busca; nunca datos de personas.
/// </summary>
public interface ISugerenciasDeBusqueda
{
    Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(ConsultaDeSugerencias consulta, CancellationToken cancelacion = default);
}
