using BabelHub.Ecommerce.Api.Carrito;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Api.Web.Errores;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary>Lo que pinta la administración de usuarios: el resultado de la última acción (un usuario y, solo al crear o restablecer, la contraseña temporal que se muestra <b>una vez</b>) o el motivo de su rechazo. Todo texto sale como dato, nunca como HTML.</summary>
public sealed class UsuariosVista : ModeloBaseDePagina
{
    public string? Mensaje { get; set; }

    public bool EsError { get; set; }

    public UsuarioAdministrado? Usuario { get; set; }

    public string? ContrasenaTemporal { get; set; }

    public DateTimeOffset? ContrasenaVenceEn { get; set; }

    /// <summary>La página de cuentas que se muestra (sin buscar, el personal por correo); <see langword="null"/> si no se pidió o no se pudo leer.</summary>
    public PaginaDeUsuarios? Lista { get; set; }

    public bool ListaNoDisponible { get; set; }

    /// <summary>La lista que no se pudo leer era una búsqueda: se dice «servicio no disponible» sin mostrar ninguna cuenta (BUS-17, BUS-28).</summary>
    public bool BusquedaNoDisponible { get; set; }

    /// <summary>El buscador común (BUS-01), que se envía por <c>POST</c> (BUS-13); <see langword="null"/> donde no se muestra la lista.</summary>
    public BuscadorVista? Buscador { get; set; }

    /// <summary>Lo buscado: solo viaja dentro de los formularios de esta página (BUS-13).</summary>
    public CriteriosDeUsuarios Criterios { get; set; } = new();
}

/// <summary>
/// La búsqueda de la lista de usuarios tal como llega en un formulario (<c>web-busqueda-en-listas</c> BUS-12, BUS-13). Vive solo dentro de la solicitud: no va a la dirección, a cookies, al servidor ni a registros (nunca se imprime).
/// </summary>
public sealed record CriteriosDeUsuarios(string? Texto = null, string? Rol = null, string? Estado = null, string? Sucursal = null, string? Despues = null)
{
    /// <summary>El prefijo con el que los formularios de las acciones llevan la búsqueda, para no chocar con sus propios campos.</summary>
    public const string PrefijoEnLasAcciones = "buscar_";

    public static readonly IReadOnlyList<string> Campos = ["q", "rol", "estado", "sucursal", "despues"];

    public bool HayCriterio => Texto is not null || Rol is not null || Estado is not null || Sucursal is not null;

    public static CriteriosDeUsuarios De(IReadOnlyDictionary<string, string> campos, string prefijo = "")
    {
        ArgumentNullException.ThrowIfNull(campos);
        string? Valor(string campo) => campos.TryGetValue(prefijo + campo, out var escrito) && !string.IsNullOrWhiteSpace(escrito) ? escrito.Trim() : null;
        return new CriteriosDeUsuarios(Valor("q"), Valor("rol"), Valor("estado"), Valor("sucursal"), Valor("despues"));
    }

    /// <summary>Los campos ocultos que conservan la búsqueda en un formulario; con <paramref name="conPagina"/>, también la página en la que se está.</summary>
    public IEnumerable<(string Campo, string Valor)> Ocultos(string prefijo = "", bool conPagina = true) =>
        new[] { ("q", Texto), ("rol", Rol), ("estado", Estado), ("sucursal", Sucursal), ("despues", conPagina ? Despues : null) }
            .Where(c => c.Item2 is not null)
            .Select(c => (prefijo + c.Item1, c.Item2!));

    public override string ToString() => nameof(CriteriosDeUsuarios);
}

/// <summary>
/// Los usuarios y roles (T30; WEB-35, AC-WEB-29): crear un usuario del personal con su contraseña temporal, cambiar su rol y sucursal, desactivarlo o reactivarlo y restablecer su contraseña o su segundo factor, <b>solo para la administración central</b> (la decide Identidad, <see cref="IAdministracionDeUsuarios"/>; otro rol recibe «sin permiso»).
/// <b>Presentación pura</b>: cada acción es un <c>POST</c> con esquema estricto; la contraseña temporal se muestra una sola vez en la respuesta (<c>no-store</c>) y no se guarda ni se registra.
/// La búsqueda y la paginación son un <c>POST</c> a la misma ruta (<c>web-busqueda-en-listas</c> BUS-13): lo escrito solo viaja en los formularios, ninguna acción declara campos conservables al vencer la sesión y la auditoría de la consulta es de Identidad (BUS-27).
/// </summary>
[Area("Admin")]
public sealed class UsuariosController(IAdministracionDeUsuarios usuarios, IPreferenciaDeSucursal sucursales, ContextoDePagina pagina) : Controller
{
    public const string Ruta = "/administracion/usuarios";

    private const string SinPermiso = "No tienes permiso para administrar usuarios.";

    private const string ConsultaIlegible = "No pudimos leer lo que enviaste. Revisa los datos.";

    private static readonly IReadOnlyList<(RolDeCuenta Rol, string Texto)> Roles =
    [
        (RolDeCuenta.Cliente, "Cliente"),
        (RolDeCuenta.EncargadoDeSucursal, "Encargado de sucursal"),
        (RolDeCuenta.Logistica, "Personal de logística"),
        (RolDeCuenta.AdministradorCentral, "Administración central"),
    ];

    private static readonly IReadOnlyList<(string Clave, string Texto, bool Activo)> Estados = [("activo", "Activo", true), ("desactivado", "Desactivado", false)];

    private static readonly string[] CamposDeBusqueda = [.. CriteriosDeUsuarios.Campos, BuscadorVista.CampoDeQuitar];

    private static readonly string[] BusquedaEnLasAcciones = [.. CriteriosDeUsuarios.Campos.Select(c => CriteriosDeUsuarios.PrefijoEnLasAcciones + c)];

    [HttpGet(Ruta)]
    public async Task<IActionResult> Index(CancellationToken cancelacion)
    {
        if (await EntradasHttpDelCarrito.RechazarConsulta(HttpContext) is not null)
        {
            return await Pintar(new UsuariosVista { Mensaje = "La consulta no es válida.", EsError = true }, StatusCodes.Status400BadRequest, null, cancelacion);
        }

        return await Pintar(new UsuariosVista(), StatusCodes.Status200OK, new CriteriosDeUsuarios(), cancelacion);
    }

    /// <summary>Buscar, filtrar, quitar filtros y paginar. Reenviar el formulario es una búsqueda nueva.</summary>
    [HttpPost(Ruta)]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> Buscar(CancellationToken cancelacion)
    {
        if (HttpContext.ActorDeLaSolicitud() is null)
        {
            return HttpContext.RedirigirAlIngreso();
        }

        var (campos, _) = await EntradasHttpDeAdministracion.Leer(HttpContext, CamposDeBusqueda, cancelacion);
        var quitar = campos?.GetValueOrDefault(BuscadorVista.CampoDeQuitar);
        if (campos is null || quitar is not (null or BuscadorVista.TodosLosFiltros or "rol" or "estado" or "sucursal"))
        {
            return await Pintar(new UsuariosVista { Mensaje = ConsultaIlegible, EsError = true }, StatusCodes.Status400BadRequest, null, cancelacion);
        }

        var criterios = CriteriosDeUsuarios.De(campos);
        criterios = quitar switch
        {
            BuscadorVista.TodosLosFiltros => new CriteriosDeUsuarios(criterios.Texto),
            "rol" => criterios with { Rol = null, Despues = null },
            "estado" => criterios with { Estado = null, Despues = null },
            "sucursal" => criterios with { Sucursal = null, Despues = null },
            _ => criterios,
        };
        return await Pintar(new UsuariosVista(), StatusCodes.Status200OK, criterios, cancelacion);
    }

    [HttpPost(Ruta + "/crear")]
    public Task<IActionResult> Crear(CancellationToken cancelacion) =>
        Operar(["nombre", "correo", "rol", "sucursal"], async (admin, campos, token) =>
        {
            if (!TryRol(campos.GetValueOrDefault("rol"), out var rol) || !TryCodigoDeSucursal(campos.GetValueOrDefault("sucursal"), out var sucursal) || campos.GetValueOrDefault("nombre") is not { Length: > 0 and <= 120 } nombre || campos.GetValueOrDefault("correo") is not { Length: > 0 and <= 254 } correo)
            {
                return Invalido();
            }

            var creado = await usuarios.Crear(admin, nombre, correo, rol, sucursal, token);
            return creado.EsExito ? Entregada(creado.Valor, "Creamos el usuario. Entrégale la contraseña temporal: solo se muestra ahora.") : creado.Error;
        }, cancelacion);

    [HttpPost(Ruta + "/rol")]
    public Task<IActionResult> CambiarElRol(CancellationToken cancelacion) =>
        Operar(["usuarioId", "rol", "sucursal"], async (admin, campos, token) =>
        {
            if (!EntradasHttpDelCarrito.TryGuid(campos, "usuarioId", out var id) || !TryRol(campos.GetValueOrDefault("rol"), out var rol) || !TryCodigoDeSucursal(campos.GetValueOrDefault("sucursal"), out var sucursal))
            {
                return Invalido();
            }

            var cambiado = await usuarios.CambiarElRol(admin, id, rol, sucursal, token);
            return cambiado.EsExito ? Listo(cambiado.Valor, "Cambiamos el rol. Sus sesiones se cierran al renovarse.") : cambiado.Error;
        }, cancelacion);

    [HttpPost(Ruta + "/desactivar")]
    public Task<IActionResult> Desactivar(CancellationToken cancelacion) => SobreUnUsuario((admin, id, token) => usuarios.Desactivar(admin, id, token), "Desactivamos el usuario y cerramos sus sesiones.", cancelacion);

    [HttpPost(Ruta + "/reactivar")]
    public Task<IActionResult> Reactivar(CancellationToken cancelacion) => SobreUnUsuario((admin, id, token) => usuarios.Reactivar(admin, id, token), "Reactivamos el usuario.", cancelacion);

    [HttpPost(Ruta + "/contrasena")]
    public Task<IActionResult> RestablecerLaContrasena(CancellationToken cancelacion) =>
        Operar(["usuarioId"], async (admin, campos, token) =>
        {
            if (!EntradasHttpDelCarrito.TryGuid(campos, "usuarioId", out var id))
            {
                return Invalido();
            }

            var entregada = await usuarios.RestablecerLaContrasena(admin, id, token);
            return entregada.EsExito ? Entregada(entregada.Valor, "Restablecimos la contraseña. Entrégale la temporal: solo se muestra ahora.") : entregada.Error;
        }, cancelacion);

    [HttpPost(Ruta + "/segundo-factor")]
    public Task<IActionResult> RestablecerElSegundoFactor(CancellationToken cancelacion) =>
        Operar(["usuarioId"], async (admin, campos, token) =>
        {
            if (!EntradasHttpDelCarrito.TryGuid(campos, "usuarioId", out var id))
            {
                return Invalido();
            }

            var resultado = await usuarios.RestablecerElSegundoFactor(admin, id, token);
            return resultado.EsExito ? new UsuariosVista { Mensaje = "Restablecimos su segundo factor: deberá configurarlo al ingresar." } : resultado.Error;
        }, cancelacion);

    // ---------- Piezas ----------

    private Task<IActionResult> SobreUnUsuario(Func<Guid, Guid, CancellationToken, Task<Resultado<UsuarioAdministrado>>> operacion, string mensaje, CancellationToken cancelacion) =>
        Operar(["usuarioId"], async (admin, campos, token) =>
        {
            if (!EntradasHttpDelCarrito.TryGuid(campos, "usuarioId", out var id))
            {
                return Invalido();
            }

            var resultado = await operacion(admin, id, token);
            return resultado.EsExito ? Listo(resultado.Valor, mensaje) : resultado.Error;
        }, cancelacion);

    private static OneOf<UsuariosVista, ErrorDeAplicacion?> Invalido() => new ErrorDeAplicacion(CategoriaDeError.Validacion, "validacion-fallida");

    private static OneOf<UsuariosVista, ErrorDeAplicacion?> Listo(UsuarioAdministrado usuario, string mensaje) => new UsuariosVista { Usuario = usuario, Mensaje = mensaje };

    private static OneOf<UsuariosVista, ErrorDeAplicacion?> Entregada(ContrasenaTemporalEntregada entregada, string mensaje) =>
        new UsuariosVista { Usuario = entregada.Usuario, Mensaje = mensaje, ContrasenaTemporal = entregada.ContrasenaTemporal.Revelar(), ContrasenaVenceEn = entregada.VenceEn };

    private async Task<IActionResult> Operar(string[] permitidos, Func<Guid, IReadOnlyDictionary<string, string>, CancellationToken, Task<OneOf<UsuariosVista, ErrorDeAplicacion?>>> operacion, CancellationToken cancelacion)
    {
        if (HttpContext.ActorDeLaSolicitud() is not { } actor)
        {
            return HttpContext.RedirigirAlIngreso();
        }

        var (campos, error) = await EntradasHttpDeAdministracion.Leer(HttpContext, [.. permitidos, .. BusquedaEnLasAcciones], cancelacion);
        if (campos is null)
        {
            _ = error;
            return await Pintar(new UsuariosVista { Mensaje = ConsultaIlegible, EsError = true }, StatusCodes.Status400BadRequest, null, cancelacion);
        }

        // La lista que se vuelve a mostrar conserva la búsqueda que traía el formulario; Identidad la consulta y la audita como cualquier otra (BUS-27).
        var criterios = CriteriosDeUsuarios.De(campos, CriteriosDeUsuarios.PrefijoEnLasAcciones);
        OneOf<UsuariosVista, ErrorDeAplicacion?> resultado;
        try
        {
            resultado = await operacion(actor.UsuarioId, campos, cancelacion);
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            resultado = new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "servicio-no-disponible");
        }

        if (resultado.Vista is { } vista)
        {
            return await Pintar(vista, StatusCodes.Status200OK, criterios, cancelacion);
        }

        var falla = resultado.Error!;
        var (texto, estado) = falla.Categoria switch
        {
            CategoriaDeError.Prohibido or CategoriaDeError.NoAutenticado => (SinPermiso, StatusCodes.Status403Forbidden),
            CategoriaDeError.NoEncontrado => ("No encontramos ese usuario.", StatusCodes.Status404NotFound),
            CategoriaDeError.Conflicto => ("No pudimos hacerlo porque algo cambió o el correo ya está en uso. Revisa e inténtalo de nuevo.", StatusCodes.Status409Conflict),
            CategoriaDeError.Limite => ("Hiciste demasiados intentos. Espera unos minutos.", StatusCodes.Status429TooManyRequests),
            CategoriaDeError.NoDisponible => ("No podemos atenderte ahora. Inténtalo en unos minutos.", StatusCodes.Status503ServiceUnavailable),
            _ => ("Revisa los datos: alguno falta o no es válido.", StatusCodes.Status400BadRequest),
        };
        // Tras un rechazo la lista solo se vuelve a mostrar si había una búsqueda que conservar: nunca la lista sin filtrar en su lugar.
        var conservar = criterios.HayCriterio && estado != StatusCodes.Status403Forbidden ? criterios : null;
        return await Pintar(new UsuariosVista { Mensaje = texto, EsError = true }, estado, conservar, cancelacion);
    }

    private async Task<BuscadorVista> Buscador(CriteriosDeUsuarios criterios, CancellationToken cancelacion)
    {
        var conocidas = await sucursales.Resolver(null, cancelacion);
        var deSucursal = FiltroDeLista.DeSucursal("sucursal", "Sucursal", criterios.Sucursal, [.. conocidas.Sucursales.Select(s => new OpcionDeFiltro(s.Codigo, s.Nombre))]);
        return new BuscadorVista(
            Ruta,
            "Buscar usuarios",
            new CampoDeBusquedaEnPantalla("Buscar por nombre o correo", criterios.Texto, Maximo: ReglasDeBusqueda.MaximoEnUsuarios),
            [
                new FiltroDeLista("rol", "Rol", criterios.Rol, [.. Roles.Select(r => new OpcionDeFiltro(r.Rol.ToString(), r.Texto))]),
                new FiltroDeLista("estado", "Estado", criterios.Estado, [.. Estados.Select(e => new OpcionDeFiltro(e.Clave, e.Texto))]),
                .. deSucursal.Opciones.Count > 0 ? new[] { deSucursal } : [],
            ])
        {
            PorEnvio = true,
        };
    }

    /// <summary>Pide la página a Identidad; devuelve el código con el que se pinta. Una búsqueda que no se puede hacer o auditar no muestra ninguna cuenta ni repite lo escrito (BUS-15, BUS-28).</summary>
    private async Task<int> Listar(UsuariosVista vista, Guid actor, CriteriosDeUsuarios criterios, int estado, CancellationToken cancelacion)
    {
        async Task<int> SinResultados(string? explicacion, int estadoDeLaBusqueda)
        {
            var vacio = await Buscador(new CriteriosDeUsuarios(), cancelacion);
            vista.Buscador = vacio with { Error = explicacion };
            return estado == StatusCodes.Status200OK ? estadoDeLaBusqueda : estado;
        }

        RolDeCuenta? rol = Roles.Where(r => r.Rol.ToString() == criterios.Rol).Select(r => (RolDeCuenta?)r.Rol).FirstOrDefault();
        bool? activo = Estados.Where(e => e.Clave == criterios.Estado).Select(e => (bool?)e.Activo).FirstOrDefault();
        if ((criterios.Rol is not null && rol is null) || (criterios.Estado is not null && activo is null))
        {
            return await SinResultados(RechazoDeBusquedaEnPantalla.FiltroDesconocido, StatusCodes.Status400BadRequest);
        }

        Resultado<PaginaDeUsuarios> lista;
        try
        {
            lista = await usuarios.Listar(
                actor,
                new FiltroDeUsuarios(rol, activo, Despues: criterios.Despues, Tamano: FiltroDeUsuarios.TamanoMaximo, Texto: criterios.Texto, Sucursal: criterios.Sucursal),
                cancelacion);
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            lista = Resultado<PaginaDeUsuarios>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "servicio-no-disponible"));
        }

        if (lista.EsExito)
        {
            vista.Lista = lista.Valor;
            vista.Criterios = criterios;
            vista.Buscador = await Buscador(criterios, cancelacion);
            return estado;
        }

        switch (lista.Error!.Categoria)
        {
            case CategoriaDeError.Prohibido or CategoriaDeError.NoAutenticado:
                // Sin permiso no es «no disponible»: se pinta el estado de sin permiso (AGENTS.md §6).
                vista.Mensaje = SinPermiso;
                vista.EsError = true;
                return StatusCodes.Status403Forbidden;
            case CategoriaDeError.Validacion:
                return await SinResultados(Explicacion(lista.Error), StatusCodes.Status400BadRequest);
            default:
                vista.ListaNoDisponible = true;
                vista.BusquedaNoDisponible = criterios.HayCriterio;
                if (criterios.HayCriterio)
                {
                    // Sin lo buscado: la respuesta es la misma exista o no la cuenta (BUS-28).
                    return await SinResultados(null, StatusCodes.Status503ServiceUnavailable);
                }

                // Sin búsqueda, la pantalla sigue sirviendo para las acciones.
                vista.Buscador = await Buscador(criterios, cancelacion);
                return estado;
        }
    }

    /// <summary>Por qué Identidad no buscó, sin repetir lo escrito (BUS-15).</summary>
    private static string Explicacion(ErrorDeAplicacion error) => error.Errores switch
    {
        [{ Campo: "q" }] => "El texto es demasiado largo: admite hasta 254 caracteres.",
        [{ Clave: "cliente-solo-por-correo" }] => "Los clientes no se listan: para ver una cuenta de cliente, busca su correo completo.",
        [{ Campo: "despues" }] => "Esa página ya no está disponible. Vuelve a buscar.",
        _ => RechazoDeBusquedaEnPantalla.FiltroDesconocido,
    };

    /// <param name="criterios">La búsqueda con la que se muestra la lista; <see langword="null"/> si no se muestra.</param>
    private async Task<IActionResult> Pintar(UsuariosVista vista, int estado, CriteriosDeUsuarios? criterios, CancellationToken cancelacion)
    {
        if (criterios is not null && HttpContext.ActorDeLaSolicitud() is { } actor)
        {
            estado = await Listar(vista, actor.UsuarioId, criterios, estado, cancelacion);
        }

        await pagina.Completar(vista, "Usuarios y roles", AreaDeLaPagina.Admin, cancelacion);
        Response.Headers.CacheControl = "no-store";
        Response.StatusCode = Request.EsHtmx() ? StatusCodes.Status200OK : estado;
        return View("Index", vista);
    }

    private static bool TryRol(string? texto, out RolDeCuenta rol)
    {
        rol = default;
        return texto is not null && Array.IndexOf(Enum.GetNames<RolDeCuenta>(), texto) >= 0 && Enum.TryParse(texto, ignoreCase: false, out rol);
    }

    /// <summary>La sucursal es opcional (el personal de logística y la administración central no la llevan); si viene, es el <b>código</b> de la sucursal (D20): solo se acota su largo, y Identidad la valida contra el Inventario.</summary>
    private static bool TryCodigoDeSucursal(string? texto, out string? codigo)
    {
        codigo = string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
        return codigo is null || codigo.Length <= IdentificadorDeSucursal.LargoMaximoDelCodigo;
    }

    /// <summary>Lo que devuelve una operación: la pantalla con su resultado o el error de Identidad.</summary>
    public readonly record struct OneOf<TVista, TError>(TVista? Vista, TError? Error)
        where TVista : class
    {
        public static implicit operator OneOf<TVista, TError>(TVista vista) => new(vista, default);

        public static implicit operator OneOf<TVista, TError>(TError error) => new(null, error);
    }
}
