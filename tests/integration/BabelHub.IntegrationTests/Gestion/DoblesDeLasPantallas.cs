using System.Net;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.IntegrationTests.Web;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>Los contratos de las pantallas de gestión en memoria: cada prueba fija lo que responden y revisa lo que recibieron. La composición real se prueba en su carril.</summary>
internal sealed partial class PantallasFalsas : IResumenDeSucursal, IInventarioEnPantalla, IAjustesEnPantalla
{
    public List<string> Llamadas { get; } = [];

    public Func<string, Resultado<ResumenDeSucursalEnPantalla>> Resumen { get; set; } = codigo => Resultado<ResumenDeSucursalEnPantalla>.Exito(Muestras.Resumen(codigo));

    public Func<ConsultaDeInventarioEnPantalla, Resultado<InventarioEnPantalla>> Inventario { get; set; } = c => Resultado<InventarioEnPantalla>.Exito(Muestras.Inventario(c.CodigoDeSucursal));

    public ConsultaDeInventarioEnPantalla? UltimaConsultaDeInventario { get; private set; }

    Task<Resultado<ResumenDeSucursalEnPantalla>> IResumenDeSucursal.Consultar(string codigoDeSucursal, CancellationToken cancelacion)
    {
        Llamadas.Add($"resumen:{codigoDeSucursal}");
        return Task.FromResult(Resumen(codigoDeSucursal));
    }

    Task<Resultado<InventarioEnPantalla>> IInventarioEnPantalla.Consultar(ConsultaDeInventarioEnPantalla consulta, CancellationToken cancelacion)
    {
        Llamadas.Add($"inventario:{consulta.CodigoDeSucursal}");
        UltimaConsultaDeInventario = consulta;
        return Task.FromResult(Inventario(consulta));
    }

    public Func<string, Guid, Resultado<FormularioDeAjusteEnPantalla>> Formulario { get; set; } = (_, _) => Pendiente<FormularioDeAjusteEnPantalla>();

    public Func<RegistrarAjusteEnPantallaEntrada, Resultado<ResultadoDeAjusteEnPantalla>> Registro { get; set; } = _ => Pendiente<ResultadoDeAjusteEnPantalla>();

    public Func<ConsultaDeAjustesEnPantalla, Resultado<HistorialDeAjustesEnPantalla>> Historial { get; set; } = _ => Pendiente<HistorialDeAjustesEnPantalla>();

    public ConsultaDeAjustesEnPantalla? UltimaConsultaDeAjustes { get; private set; }

    Task<Resultado<HistorialDeAjustesEnPantalla>> IAjustesEnPantalla.ConsultarHistorial(ConsultaDeAjustesEnPantalla consulta, CancellationToken cancelacion)
    {
        Llamadas.Add($"historial:{consulta.CodigoDeSucursal}");
        UltimaConsultaDeAjustes = consulta;
        return Task.FromResult(Historial(consulta));
    }

    Task<Resultado<FormularioDeAjusteEnPantalla>> IAjustesEnPantalla.PrepararFormulario(string codigoDeSucursal, Guid edicionId, CancellationToken cancelacion)
    {
        Llamadas.Add($"formulario:{codigoDeSucursal}");
        return Task.FromResult(Formulario(codigoDeSucursal, edicionId));
    }

    Task<Resultado<ResultadoDeAjusteEnPantalla>> IAjustesEnPantalla.Registrar(RegistrarAjusteEnPantallaEntrada entrada, CancellationToken cancelacion)
    {
        Llamadas.Add($"registrar:{entrada.CodigoDeSucursal}");
        return Task.FromResult(Registro(entrada));
    }

    private static Resultado<T> Pendiente<T>() => Resultado<T>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "sin-preparar"));

    public void Registrar(IServiceCollection servicios)
    {
        servicios.AddSingleton<IResumenDeSucursal>(this);
        servicios.AddSingleton<IInventarioEnPantalla>(this);
        servicios.AddSingleton<IAjustesEnPantalla>(this);
        servicios.AddSingleton<ITrasladosEnPantalla>(this);
        servicios.AddSingleton<ISucursalesEnPantalla>(this);
        servicios.AddSingleton<IRutasEnPantalla>(this);
        servicios.AddSingleton<IAlcanceDeGestion>(this);
    }
}

/// <summary>Datos de muestra de las pantallas.</summary>
internal static class Muestras
{
    public static readonly SucursalEnPantalla Ayacucho = new("ayacucho", "Ayacucho");

    public static readonly SucursalEnPantalla Lima = new("lima", "Lima");

    public static LibroEnPantalla Libro(string titulo = "La catedral", string isbn = "9786124000015", bool baja = false) =>
        new(Guid.NewGuid(), new FichaEnPantalla(titulo, "Autora de muestra", isbn, baja));

    public static BloqueDePantalla<T> Con<T>(T valor) => BloqueDePantalla<T>.ConValor(valor);

    public static GrupoDeAlertas<T> Grupo<T>(params T[] elementos) => new(elementos, 0);

    public static PaginaEnPantalla<T> Pagina<T>(IReadOnlyList<T> elementos, int pagina = 1, int? total = null) => new(elementos, pagina, 20, total ?? elementos.Count);

    public static ResumenDeSucursalEnPantalla Resumen(string codigo = "ayacucho") => new(
        new SucursalEnPantalla(codigo, "Ayacucho"),
        Con(new TotalesDeStock(20, 3, 17)),
        Con(5),
        Con(3),
        Con(3),
        Con(Grupo<AlertaDeTraslado>()),
        Con(Grupo<AlertaDeTraslado>()),
        Con(Grupo<AlertaDeTraslado>()),
        Con(Grupo<AlertaDeStock>()),
        Con(Grupo<AlertaDeStock>()));

    public static InventarioEnPantalla Inventario(string codigo, params FilaDeInventario[] filas) =>
        new(new SucursalEnPantalla(codigo, "Ayacucho"), EstadoDeLaBusqueda.SinTexto, Con(Pagina<FilaDeInventario>(filas)));
}

/// <summary>El anfitrión de gestión con las pantallas falsas y la sesión de un rol.</summary>
internal static class AnfitrionDeGestion
{
    public static Task<AnfitrionWeb> Iniciar(PantallasFalsas pantallas, RolWeb rol = RolWeb.Encargado, Action<IServiceCollection>? servicios = null, SesionesWebDePrueba? sesiones = null) =>
        AnfitrionConSesion.Iniciar(
            sesiones ?? new SesionesWebDePrueba().ConSesionValida(rol, rol == RolWeb.Encargado ? IdentificadorDeSucursal.DesdeCodigo("ayacucho") : null),
            HostWeb.Gestion,
            servicios: s =>
            {
                s.AddSingleton<IDesafioDelIngreso>(new DesafioDePrueba());
                pantallas.Registrar(s);
                servicios?.Invoke(s);
            });

    /// <summary>Un <c>GET</c> de un navegador con la sesión de gestión; el HTML se entrega sin entidades.</summary>
    public static async Task<(HttpStatusCode Estado, string Html, HttpResponseMessage Respuesta)> Pedir(AnfitrionWeb anfitrion, string ruta)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        solicitud.Headers.TryAddWithoutValidation("Cookie", AnfitrionConSesion.Cookie(HostWeb.Gestion));
        var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        return (respuesta.StatusCode, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()), respuesta);
    }

    /// <summary>Un formulario enviado sin guiones: con el token antifalsificación en el cuerpo.</summary>
    public static async Task<(HttpStatusCode Estado, string Html, HttpResponseMessage Respuesta)> Enviar(AnfitrionWeb anfitrion, string ruta, params (string Campo, string Valor)[] campos)
    {
        using var solicitud = await AnfitrionConSesion.Post(anfitrion, ruta, AnfitrionConSesion.Cookie(HostWeb.Gestion));
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        solicitud.Content = new FormUrlEncodedContent(campos.Select(c => new KeyValuePair<string, string>(c.Campo, c.Valor)));
        var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        return (respuesta.StatusCode, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()), respuesta);
    }

    /// <summary>El contenido principal de la página (sin cabecera, menú ni pie).</summary>
    public static string Principal(string html)
    {
        var inicio = html.IndexOf("<main", StringComparison.Ordinal);
        var fin = html.LastIndexOf("</main>", StringComparison.Ordinal);
        return inicio < 0 || fin < inicio ? html : html[inicio..fin];
    }
}
