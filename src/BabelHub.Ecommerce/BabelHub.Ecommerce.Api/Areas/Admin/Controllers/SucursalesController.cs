using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

// Lo escrito cuando vence la sesión (WEB-25). Cada modelo declara solo lo que su plantilla conserva: el contacto de notificación nunca (PNL-26).

public sealed class FormularioDeSucursalNueva
{
    [Conservar("identificador")]
    public string? Identificador { get; set; }

    [Conservar("nombre")]
    public string? Nombre { get; set; }

    [Conservar("region")]
    public string? Region { get; set; }
}

public sealed class FormularioDeSucursalEditada
{
    [Conservar("recurso")]
    public string? Recurso { get; set; }

    [Conservar("nombre")]
    public string? Nombre { get; set; }

    [Conservar("region")]
    public string? Region { get; set; }
}

public sealed class FormularioDeRecepcion
{
    [Conservar("recurso")]
    public string? Recurso { get; set; }
}

public sealed class SucursalesVista : ModeloBaseDePagina
{
    public required ListadoDeSucursales Datos { get; init; }

    public string? Aviso { get; init; }

    /// <summary>El buscador común (BUS-01): por nombre de sucursal; los totales siguen siendo los de la red.</summary>
    public required BuscadorVista Buscador { get; init; }
}

/// <summary>El alta (<see cref="Edicion"/> nula) o la edición de una sucursal.</summary>
public sealed class SucursalVista : ModeloBaseDePagina
{
    public required bool EsAlta { get; init; }

    public BloqueDePantalla<SucursalParaEditar>? Edicion { get; init; }

    public IReadOnlyDictionary<string, string> Valores { get; init; } = new Dictionary<string, string>();

    public RechazoEnPantalla? Rechazo { get; init; }

    public bool SinConfirmar { get; init; }
}

public sealed class RecepcionVista : ModeloBaseDePagina
{
    public required BloqueDePantalla<RecepcionEnPantalla> Datos { get; init; }

    public string? Elegida { get; init; }

    public RechazoEnPantalla? Rechazo { get; init; }

    public bool SinConfirmar { get; init; }
}

/// <summary>
/// Sucursales y fuente de recepción (PNL-20, PNL-21, PNL-24, PNL-29): solo la administración central, que lo comprueba la Aplicación. El contacto de notificación se pinta solo en su formulario y no se conserva ni viaja en direcciones.
/// </summary>
[Area("Admin")]
[RequestSizeLimit(4096)]
public sealed class SucursalesController(ISucursalesEnPantalla sucursales, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeGestion(pagina, errores)
{
    private const string Lista = "/administracion/sucursales";
    private const string Nueva = Lista + "/nueva";
    private const string Editar = Lista + "/editar";
    private const string Recepcion = Lista + "/recepcion";
    private const string Vistas = "~/Areas/Admin/Views/Sucursales/";

    private static readonly Dictionary<string, string> Avisos = new(StringComparer.Ordinal)
    {
        ["registrar"] = "Sucursal registrada",
        ["editar"] = "Sucursal actualizada",
        ["recepcion"] = "Fuente de recepción designada",
    };

    private static BuscadorVista Buscador(string? texto) => new(
        Lista,
        "Buscar en las sucursales",
        new CampoDeBusquedaEnPantalla("Buscar por sucursal", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.Sucursales)),
        []);

    [HttpGet(Lista)]
    public async Task<IActionResult> Index(CancellationToken cancelacion)
    {
        var hecho = Request.Query["hecho"].ToString();
        var codigo = Request.Query["sucursal"].ToString();
        if (!LaConsultaSoloTrae("hecho", "sucursal", "q") || (hecho.Length > 0 && !Avisos.ContainsKey(hecho)))
        {
            return await DatoInvalido("consulta", Lista, cancelacion);
        }

        var texto = Request.Query["q"].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;
        var resultado = texto is null ? await sucursales.Consultar(cancelacion) : await sucursales.Buscar(texto, cancelacion);
        if (!resultado.EsExito)
        {
            return RechazoDeBusquedaEnPantalla.Mensaje(resultado.Error!, "texto") is { } mensaje
                ? await BusquedaRechazada(Buscador(null), mensaje, "Sucursales", cancelacion)
                : await Falla(resultado.Error!, Lista, cancelacion);
        }

        // El aviso nombra la sucursal solo si está en la lista: nunca se repite un texto de la dirección.
        var nombre = resultado.Valor.Sucursales is { Disponible: true } filas ? filas.Valor.FirstOrDefault(f => f.Codigo == codigo)?.Nombre : null;
        var aviso = hecho.Length == 0 ? null : Avisos[hecho] + (nombre is null ? "." : $": {nombre}.");
        return await Pantalla(Vistas + "Index.cshtml", new SucursalesVista { Datos = resultado.Valor, Aviso = aviso, Buscador = Buscador(texto) }, "Sucursales", cancelacion);
    }

    [HttpGet(Nueva)]
    public async Task<IActionResult> Alta(CancellationToken cancelacion)
    {
        if (!LaConsultaSoloTrae())
        {
            return await DatoInvalido("consulta", Nueva, cancelacion);
        }

        // La consulta más barata de la administración comprueba el permiso antes de pintar el formulario vacío (plan §5: el listado completo cuesta una llamada por sucursal).
        var permiso = await sucursales.ConsultarRecepcion(cancelacion);
        if (!permiso.EsExito)
        {
            return await Falla(permiso.Error!, Nueva, cancelacion);
        }

        var vista = new SucursalVista { EsAlta = true, Valores = await RecuperarBorrador(Nueva, null, cancelacion) };
        return await Pantalla(Vistas + "Formulario.cshtml", vista, "Nueva sucursal", cancelacion);
    }

    [HttpPost(Nueva)]
    public async Task<IActionResult> Registrar([FromForm] FormularioDeSucursalNueva? formulario, CancellationToken cancelacion)
    {
        if (await LeerFormulario(cancelacion, "identificador", "nombre", "region", "contacto") is not { } campos)
        {
            return await DatoInvalido("cuerpo", Nueva, cancelacion);
        }

        var entrada = new RegistrarSucursalEnPantallaEntrada(Escrito(campos, "identificador"), Escrito(campos, "nombre"), Escrito(campos, "region"), Escrito(campos, "contacto"));
        var resultado = await sucursales.Registrar(entrada, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, Nueva, cancelacion);
        }

        var escritura = resultado.Valor;
        if (escritura.Desenlace == DesenlaceDeEscritura.Aplicada)
        {
            return Aplicada("registrar", escritura.Valor!.Codigo);
        }

        var vista = new SucursalVista { EsAlta = true, Valores = campos, Rechazo = escritura.Rechazo, SinConfirmar = escritura.Desenlace == DesenlaceDeEscritura.SinConfirmar };
        return await Pantalla(Vistas + "Formulario.cshtml", vista, "Nueva sucursal", cancelacion, EstadoDeRechazo(vista.Rechazo));
    }

    [HttpGet(Editar)]
    public async Task<IActionResult> Edicion(CancellationToken cancelacion)
    {
        if (!LaConsultaSoloTrae("sucursal"))
        {
            return await DatoInvalido("consulta", Lista, cancelacion);
        }

        var codigo = Request.Query["sucursal"].ToString();
        if (codigo.Length == 0)
        {
            return VerOtra(Lista);
        }

        var resultado = await sucursales.ConsultarParaEditar(codigo, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, Lista, cancelacion);
        }

        var vista = new SucursalVista { EsAlta = false, Edicion = resultado.Valor, Valores = await RecuperarBorrador(Editar, codigo, cancelacion) };
        return await Pantalla(Vistas + "Formulario.cshtml", vista, "Editar sucursal", cancelacion);
    }

    [HttpPost(Editar)]
    public async Task<IActionResult> Guardar([FromForm] FormularioDeSucursalEditada? formulario, CancellationToken cancelacion)
    {
        if (await LeerFormulario(cancelacion, "recurso", "nombre", "region", "contacto") is not { } campos || Escrito(campos, "recurso") is not { } codigo)
        {
            return await DatoInvalido("cuerpo", Lista, cancelacion);
        }

        var resultado = await sucursales.Editar(new EditarSucursalEnPantallaEntrada(codigo, Escrito(campos, "nombre"), Escrito(campos, "region"), Escrito(campos, "contacto")), cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, Lista, cancelacion);
        }

        var escritura = resultado.Valor;
        if (escritura.Desenlace == DesenlaceDeEscritura.Aplicada)
        {
            return Aplicada("editar", escritura.Valor!.Codigo);
        }

        var vista = new SucursalVista
        {
            EsAlta = false,
            // Se repinta con lo escrito en esta misma respuesta, sin consultar de nuevo ni guardar el contacto.
            Edicion = BloqueDePantalla<SucursalParaEditar>.ConValor(new SucursalParaEditar(codigo, campos.GetValueOrDefault("nombre") ?? string.Empty, campos.GetValueOrDefault("region") ?? string.Empty, campos.GetValueOrDefault("contacto"))),
            Valores = campos,
            Rechazo = escritura.Rechazo,
            SinConfirmar = escritura.Desenlace == DesenlaceDeEscritura.SinConfirmar,
        };
        return await Pantalla(Vistas + "Formulario.cshtml", vista, "Editar sucursal", cancelacion, EstadoDeRechazo(vista.Rechazo));
    }

    [HttpGet(Recepcion)]
    public async Task<IActionResult> FuenteDeRecepcion(CancellationToken cancelacion)
    {
        if (!LaConsultaSoloTrae())
        {
            return await DatoInvalido("consulta", Recepcion, cancelacion);
        }

        var resultado = await sucursales.ConsultarRecepcion(cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, Recepcion, cancelacion);
        }

        var borrador = await RecuperarBorrador(Recepcion, null, cancelacion);
        var elegida = borrador.GetValueOrDefault("recurso") ?? (resultado.Valor.Disponible ? resultado.Valor.Valor.CodigoActual : null);
        return await Pantalla(Vistas + "Recepcion.cshtml", new RecepcionVista { Datos = resultado.Valor, Elegida = elegida }, "Fuente de recepción", cancelacion);
    }

    [HttpPost(Recepcion)]
    public async Task<IActionResult> Designar([FromForm] FormularioDeRecepcion? formulario, CancellationToken cancelacion)
    {
        if (await LeerFormulario(cancelacion, "recurso") is not { } campos || Escrito(campos, "recurso") is not { } codigo)
        {
            return await DatoInvalido("recurso", Recepcion, cancelacion);
        }

        var resultado = await sucursales.DesignarRecepcion(codigo, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, Recepcion, cancelacion);
        }

        var escritura = resultado.Valor;
        if (escritura.Desenlace == DesenlaceDeEscritura.Aplicada)
        {
            return Aplicada("recepcion", escritura.Valor!.Codigo);
        }

        var actual = await sucursales.ConsultarRecepcion(cancelacion);
        if (!actual.EsExito)
        {
            return await Falla(actual.Error!, Recepcion, cancelacion);
        }

        var vista = new RecepcionVista { Datos = actual.Valor, Elegida = codigo, Rechazo = escritura.Rechazo, SinConfirmar = escritura.Desenlace == DesenlaceDeEscritura.SinConfirmar };
        return await Pantalla(Vistas + "Recepcion.cshtml", vista, "Fuente de recepción", cancelacion, EstadoDeRechazo(vista.Rechazo));
    }

    private IActionResult Aplicada(string hecho, string codigo) => VerOtra($"{Lista}?hecho={hecho}&sucursal={Uri.EscapeDataString(codigo)}");

    private static string? Escrito(IReadOnlyDictionary<string, string> campos, string nombre) =>
        campos.TryGetValue(nombre, out var valor) && !string.IsNullOrWhiteSpace(valor) ? valor : null;
}
