using System.Globalization;
using BabelHub.Ecommerce.Api.Controllers;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Api.Web.Errores;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Api.Web.Formato;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;
using EstadoDelCatalogo = BabelHub.Ecommerce.Application.Catalogo.EstadoDeDisponibilidad;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary>Una edición de la lista o de la página de una obra, lista para pintar: precio, estado con texto, licencia y los avisos de la administración.</summary>
public sealed record EdicionDeAdministracionVista(
    Guid EdicionId,
    bool EsDigital,
    string Isbn,
    string IsbnIngresado,
    decimal Precio,
    string PrecioTexto,
    string Estado,
    string? MotivoDeRetiro,
    string? MotivoDeNoDisponible,
    bool Activa,
    bool RegistroPendienteEnElInventario,
    bool AgotadaEnLaRed,
    string? LicenciaTexto,
    string? LicenciaTipo,
    string? Titular,
    string? Territorios,
    string? VigenteHasta,
    string? FormatoDeLicencia,
    string? ArchivoTexto);

/// <summary>Los campos de la licencia de una edición digital con su prefijo de nombre, para pintar el formulario (alta y edición).</summary>
public sealed record CamposDeLicenciaVista(string Prefijo, string Tipo, string Formato, string? Titular, string? Territorios, string? Vigencia);

public sealed record ObraDeAdministracionVista(Guid ObraId, string Titulo, string Autor, string Editorial, string Categoria, string PortadaHuella, long Version, bool DadaDeBaja, EdicionDeAdministracionVista? Impresa, EdicionDeAdministracionVista? Digital, string? Descripcion = null);

/// <summary>La lista de obras de la administración: búsqueda, páginas y el estado que reemplaza a la tabla si hace falta.</summary>
public sealed class ListaDeObrasVista : ModeloBaseDePagina
{
    /// <summary>El buscador común (BUS-01): por título, autor o ISBN, con los filtros por categoría, formato y dadas de baja.</summary>
    public required BuscadorVista Buscador { get; set; }

    public IReadOnlyList<ObraDeAdministracionVista> Obras { get; set; } = [];

    public int Total { get; set; }

    public int Pagina { get; set; } = 1;

    public int TotalDePaginas { get; set; } = 1;

    public EstadoVista? Estado { get; set; }

    public string? Aviso { get; set; }
}

/// <summary>El formulario de una obra nueva.</summary>
public sealed class NuevaObraVista : ModeloBaseDePagina;

/// <summary>La página de una obra: sus datos, sus ediciones con sus acciones y los formularios de edición.</summary>
public sealed class ObraDeAdministracionPagina : ModeloBaseDePagina
{
    public ObraDeAdministracionVista Obra { get; set; } = null!;
}

public sealed record FilaDeIngresoVista(Guid? IngresoSolicitadoId, string Cantidad, string? Referencia, string Fecha, string Usuario, string Estado, string EstadoIcono, bool EsPendiente, bool Viejo);

/// <summary>La pantalla de ingresos de una edición impresa: el formulario con su token firmado y el historial con sus acciones.</summary>
public sealed class IngresosDeLaEdicionVista : ModeloBaseDePagina
{
    public Guid EdicionId { get; set; }

    public Guid ObraId { get; set; }

    public string TituloDeLaObra { get; set; } = string.Empty;

    public string Isbn { get; set; } = string.Empty;

    public string Token { get; set; } = string.Empty;

    public string TokenVenceEn { get; set; } = string.Empty;

    public bool AgotadaEnLaRed { get; set; }

    public int? VendibleEnLaRed { get; set; }

    public bool InventarioNoRespondio { get; set; }

    public bool HayPendiente { get; set; }

    public IReadOnlyList<FilaDeIngresoVista> Ingresos { get; set; } = [];

    /// <summary>El buscador común (BUS-01) del historial: solo el filtro por estado.</summary>
    public required BuscadorVista Buscador { get; set; }

    /// <summary>El filtro necesita lo que registró el Inventario y no respondió: no se muestra una lista parcial como completa (BUS-17).</summary>
    public bool FiltroNoDisponible { get; set; }
}

/// <summary>
/// Las pantallas de la administración del catálogo (T25, T26; AC-CAT-01, AC-CAT-03, AC-CAT-05, AC-CAT-12, AC-CAT-13, AC-CAT-16, AC-CAT-17, AC-CAT-18): lista de obras, obra nueva, página de una obra con sus ediciones y la pantalla de ingresos de una impresa. Presentación pura: lee con los contratos
/// públicos <see cref="IAdministracionDelCatalogo"/>, <see cref="IIngresosDeMercaderia"/>, <see cref="IConsultaDeCatalogo"/> y <see cref="IDisponibilidadDeEdiciones"/>; las escrituras las hacen las acciones JSON de <see cref="AdministracionDelCatalogoController"/>
/// desde <c>admin-catalogo.js</c> (subida previa de archivos, cuerpo JSON y errores de campo). Quién puede qué lo decide la Aplicación con el actor verificado, nunca esta clase.
/// </summary>
[Area("Admin")]
public sealed class PantallasDelCatalogoDeAdministracionController(
    IAdministracionDelCatalogo administracion,
    IIngresosDeMercaderia ingresos,
    IConsultaDeCatalogo catalogo,
    IDisponibilidadDeEdiciones disponibilidad,
    ContextoDePagina pagina,
    OpcionesDeErrores opciones,
    IAdministracionDeUsuarios? usuarios = null) : Controller
{
    private const int TamanoDePagina = 20;

    private const string Vistas = "~/Areas/Admin/Views/Catalogo/";

    // ---------- Lista ----------

    private const string RutaDeLaLista = "/administracion/obras";

    private const string TituloDeLaLista = "Catálogo nacional";

    private static BuscadorVista BuscadorDelCatalogo(string? texto, string? categoria, string? formato, bool conBajas) => new(
        RutaDeLaLista,
        "Buscar en el catálogo",
        new CampoDeBusquedaEnPantalla("Buscar por título, autor o ISBN", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.CatalogoNacional)),
        [
            FiltroDeLista.Escrito("categoria", "Categoría", categoria, maximo: 60),
            new FiltroDeLista("formato", "Formato", formato, [new OpcionDeFiltro("impreso", "Libro impreso"), new OpcionDeFiltro("digital", "Libro digital")]),
            FiltroDeLista.Casilla("bajas", "Incluir las dadas de baja", conBajas, "1"),
        ]);

    [HttpGet(RutaDeLaLista)]
    public async Task<IActionResult> Lista(CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var vacio = BuscadorDelCatalogo(null, null, null, false);
        var vista = await pagina.Completar(new ListaDeObrasVista { Buscador = vacio }, TituloDeLaLista, AreaDeLaPagina.Admin, cancelacion);
        if (Request.Query.Any(q => q.Value.Count > 1))
        {
            vista.Aviso = "Algún filtro está repetido.";
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return View(Vistas + "Lista.cshtml", vista);
        }

        string? Valor(string clave) => Request.Query[clave].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;
        var paginaPedida = 1;
        if (Request.Query["pagina"].ToString() is { Length: > 0 } p && (!int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out paginaPedida) || paginaPedida < 1))
        {
            vista.Aviso = "La página debe ser un número positivo.";
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return View(Vistas + "Lista.cshtml", vista);
        }

        var (texto, categoria, formato, bajas) = (Valor("q"), Valor("categoria"), Valor("formato"), Valor("bajas"));
        FormatoDeEdicion? formatoPedido = formato switch { "impreso" => FormatoDeEdicion.Impresa, "digital" => FormatoDeEdicion.Digital, _ => null };
        if ((formato is not null && formatoPedido is null) || bajas is not (null or "1"))
        {
            // El área de la administración ya comprobó el rol: solo queda explicar el filtro, sin buscar (BUS-15).
            return await this.PintarBusquedaRechazada(pagina, vacio, RechazoDeBusquedaEnPantalla.FiltroDesconocido, TituloDeLaLista, cancelacion, AreaDeLaPagina.Admin);
        }

        var resultado = await administracion.ListarObras(new ListarObrasDeAdministracionEntrada(texto, bajas is not null, paginaPedida, TamanoDePagina, categoria, formatoPedido), cancelacion);
        if (!resultado.EsExito)
        {
            if (ExplicacionDelRechazo(resultado.Error!) is { } explicacion)
            {
                return await this.PintarBusquedaRechazada(pagina, vacio, explicacion, TituloDeLaLista, cancelacion, AreaDeLaPagina.Admin);
            }

            vista.Estado = EstadoDeLaFalla(resultado.Error!, "No podemos mostrar el catálogo ahora.", Request.Path + Request.QueryString, out var codigo);
            Response.StatusCode = codigo;
            return View(Vistas + "Lista.cshtml", vista);
        }

        var buscador = BuscadorDelCatalogo(texto, categoria, formato, bajas is not null);
        vista.Buscador = buscador;

        var obras = resultado.Valor.Obras;
        var agotadas = await EdicionesAgotadas(obras.SelectMany(o => o.Ediciones).Where(e => e.Formato == FormatoDeEdicion.Impresa && e.Estado == EstadoDeEdicionConsultado.Activa).Select(e => e.EdicionId).ToList(), cancelacion);
        vista.Obras = [.. obras.Select(o => AObra(o, agotadas))];
        vista.Total = resultado.Valor.Total;
        vista.Pagina = resultado.Valor.Pagina;
        vista.TotalDePaginas = Math.Max(1, (int)Math.Ceiling(resultado.Valor.Total / (double)Math.Max(1, resultado.Valor.Tamano)));
        if (resultado.Valor.Total == 0)
        {
            vista.Estado = buscador.HayCriterio
                ? EstadoVista.Vacio("Sin coincidencias", "Ninguna obra coincide con tu búsqueda y tus filtros.", "Quitar la búsqueda y los filtros", buscador.RutaSinNada)
                : EstadoVista.Vacio("Aún no hay obras", "Publica la primera obra del catálogo nacional.", "Nueva obra", "/administracion/obras/nueva");
        }

        return View(Vistas + "Lista.cshtml", vista);
    }

    /// <summary>Cómo se explica una búsqueda que el catálogo no hace (BUS-15), sin repetir lo escrito; nulo si el fallo no es de la búsqueda.</summary>
    private static string? ExplicacionDelRechazo(ErrorDeAplicacion error) =>
        error.Errores is [{ Campo: "categoria", Clave: ConstructorDeValidacion.DemasiadoLargo }]
            ? "La categoría es demasiado larga: admite hasta 60 caracteres."
            : RechazoDeBusquedaEnPantalla.Mensaje(error, "q", "categoria", "formato");

    // ---------- Obra nueva ----------

    [HttpGet("/administracion/obras/nueva")]
    public async Task<IActionResult> Nueva(CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        return View(Vistas + "Nueva.cshtml", await pagina.Completar(new NuevaObraVista(), "Nueva obra", AreaDeLaPagina.Admin, cancelacion));
    }

    // ---------- Una obra ----------

    [HttpGet("/administracion/obras/{obraId:guid}")]
    public async Task<IActionResult> Obra(Guid obraId, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var resultado = await administracion.ObtenerObra(obraId, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, "Obra", "No podemos mostrar esta obra ahora.", Request.Path, cancelacion);
        }

        var agotadas = await EdicionesAgotadas(resultado.Valor.Ediciones.Where(e => e.Formato == FormatoDeEdicion.Impresa && e.Estado == EstadoDeEdicionConsultado.Activa).Select(e => e.EdicionId).ToList(), cancelacion);
        var vista = await pagina.Completar(new ObraDeAdministracionPagina { Obra = AObra(resultado.Valor, agotadas) }, resultado.Valor.Titulo, AreaDeLaPagina.Admin, cancelacion);
        return View(Vistas + "Obra.cshtml", vista);
    }

    // ---------- Ingresos de una edición impresa ----------

    [HttpGet("/administracion/ediciones/{edicionId:guid}/ingreso")]
    public async Task<IActionResult> Ingresos(Guid edicionId, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var ruta = Request.Path.Value ?? string.Empty;
        var edicion = await catalogo.ObtenerEdiciones([edicionId], cancelacion);
        if (!edicion.EsExito)
        {
            return await Falla(edicion.Error!, "Ingresos", "No podemos mostrar esta edición ahora.", ruta, cancelacion);
        }

        if (edicion.Valor.Count == 0)
        {
            return await Falla(new ErrorDeAplicacion(CategoriaDeError.NoEncontrado, "edicion-no-encontrada"), "Ingresos", "No podemos mostrar esta edición ahora.", ruta, cancelacion);
        }

        var datos = edicion.Valor[0];
        if (datos.Formato != FormatoDeEdicion.Impresa || datos.Estado != EstadoDeEdicionConsultado.Activa)
        {
            var pantalla = await pagina.Completar(new PantallaDeEstadoVista { Estado = EstadoVista.Vacio("Esta edición no recibe ingresos", "Solo una edición impresa activa recibe mercadería; una digital nunca tiene stock.", "Volver a la obra", $"/administracion/obras/{datos.ObraId}") }, "Ingresos", AreaDeLaPagina.Admin, cancelacion);
            Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return View("~/Views/Estados/Pantalla.cshtml", pantalla);
        }

        var titulo = $"Ingresos de {datos.Titulo}";
        var claveDeEstado = Request.Query["estado"].ToString() is { Length: > 0 } pedido ? pedido : null;
        EstadoDeIngresoSolicitado? estadoPedido = claveDeEstado switch
        {
            "pendiente" => EstadoDeIngresoSolicitado.Pendiente,
            "registrado" => EstadoDeIngresoSolicitado.Registrado,
            "fallido" => EstadoDeIngresoSolicitado.Fallido,
            _ => null,
        };
        if (Request.Query["estado"].Count > 1 || (claveDeEstado is not null && estadoPedido is null))
        {
            // El área de la administración ya comprobó el rol: solo queda explicar el filtro, sin buscar (BUS-15).
            return await this.PintarBusquedaRechazada(pagina, BuscadorDeIngresos(edicionId, null), RechazoDeBusquedaEnPantalla.FiltroDesconocido, titulo, cancelacion, AreaDeLaPagina.Admin);
        }

        // El rol lo comprueba la Aplicación: sin permiso, estas llamadas responden «prohibido» y se registra el acceso denegado.
        var clave = await ingresos.EmitirClave(new EmitirClaveDeIngresoEntrada(edicionId), cancelacion);
        if (!clave.EsExito)
        {
            return await Falla(clave.Error!, "Ingresos", "No podemos preparar el ingreso ahora.", ruta, cancelacion);
        }

        var historial = await ingresos.Listar(new ListarIngresosEntrada(edicionId), cancelacion);
        if (!historial.EsExito)
        {
            return await Falla(historial.Error!, "Ingresos", "No podemos mostrar los ingresos ahora.", ruta, cancelacion);
        }

        // El aviso de «hay un pendiente» sale del historial completo: un filtro nunca vuelve a ofrecer el registro (CAT-20).
        var filtrado = historial;
        if (estadoPedido is not null)
        {
            filtrado = await ingresos.Listar(new ListarIngresosEntrada(edicionId, estadoPedido), cancelacion);
            if (!filtrado.EsExito)
            {
                return await Falla(filtrado.Error!, "Ingresos", "No podemos mostrar los ingresos ahora.", ruta, cancelacion);
            }
        }

        // Lo registrado lo dice el Inventario: sin él, ese filtro no se responde con lo poco que hay aquí (BUS-17).
        var filtroNoDisponible = estadoPedido == EstadoDeIngresoSolicitado.Registrado && filtrado.Valor.InventarioNoRespondio;
        var disp = await disponibilidad.Consultar([edicionId], cancelacion);
        var estado = disp.EsExito ? disp.Valor.FirstOrDefault() : null;
        var ahora = DateTimeOffset.UtcNow;
        IReadOnlyList<IngresoDeLaLista> mostrados = filtroNoDisponible ? [] : filtrado.Valor.Ingresos;
        var nombres = await NombresDeLosAutores(mostrados.Select(i => i.UsuarioId), cancelacion);
        var vista = await pagina.Completar(
            new IngresosDeLaEdicionVista
            {
                EdicionId = edicionId,
                ObraId = datos.ObraId,
                TituloDeLaObra = datos.Titulo,
                Isbn = datos.Isbn,
                Token = clave.Valor.Token,
                TokenVenceEn = FormatoPeruano.Hora(clave.Valor.VenceEn),
                AgotadaEnLaRed = estado is { Estado: EstadoDelCatalogo.Agotada },
                VendibleEnLaRed = estado?.VendibleEnLaRed,
                InventarioNoRespondio = filtrado.Valor.InventarioNoRespondio,
                HayPendiente = historial.Valor.Ingresos.Any(i => i.Estado == EstadoDeIngresoSolicitado.Pendiente),
                Ingresos = [.. mostrados.Select(i => AFila(i, ahora, nombres))],
                Buscador = BuscadorDeIngresos(edicionId, claveDeEstado),
                FiltroNoDisponible = filtroNoDisponible,
            },
            titulo,
            AreaDeLaPagina.Admin,
            cancelacion);
        return View(Vistas + "Ingresos.cshtml", vista);
    }

    private static BuscadorVista BuscadorDeIngresos(Guid edicionId, string? estado) => new(
        $"/administracion/ediciones/{edicionId:D}/ingreso",
        "Filtrar los ingresos",
        Campo: null,
        [new FiltroDeLista("estado", "Estado", estado, [new OpcionDeFiltro("pendiente", "Pendiente"), new OpcionDeFiltro("registrado", "Registrado"), new OpcionDeFiltro("fallido", "Fallido")])]);

    // ---------- Del contrato a la vista ----------

    private async Task<HashSet<Guid>> EdicionesAgotadas(IReadOnlyList<Guid> ids, CancellationToken cancelacion)
    {
        var agotadas = new HashSet<Guid>();
        if (ids.Count == 0)
        {
            return agotadas;
        }

        foreach (var lote in ids.Chunk(50))
        {
            var resultado = await disponibilidad.Consultar(lote, cancelacion);
            if (resultado.EsExito)
            {
                // Sin dato confirmado no se afirma que esté agotada (solo «Agotada» es un cero conocido).
                agotadas.UnionWith(resultado.Valor.Where(d => d.Estado == EstadoDelCatalogo.Agotada).Select(d => d.EdicionId));
            }
        }

        return agotadas;
    }

    private static ObraDeAdministracionVista AObra(ObraDeAdministracion obra, HashSet<Guid> agotadas)
    {
        var vigentes = obra.Ediciones.Where(e => e.Estado != EstadoDeEdicionConsultado.DadaDeBaja).ToList();
        EdicionDeAdministracionVista? Una(FormatoDeEdicion formato) => vigentes.Where(e => e.Formato == formato).Select(e => AEdicion(e, agotadas.Contains(e.EdicionId))).FirstOrDefault();
        return new ObraDeAdministracionVista(obra.ObraId, obra.Titulo, obra.Autor, obra.Editorial, obra.Categoria, obra.PortadaHuella, obra.Version, obra.DadaDeBaja, Una(FormatoDeEdicion.Impresa), Una(FormatoDeEdicion.Digital), obra.Descripcion);
    }

    internal static EdicionDeAdministracionVista AEdicion(EdicionDeAdministracion e, bool agotada)
    {
        var licencia = e.Licencia;
        var estado = e.Estado switch
        {
            EstadoDeEdicionConsultado.Activa => e.MotivoDeNoDisponible is null ? "A la venta" : "No se ofrece",
            EstadoDeEdicionConsultado.RetiradaDeVenta => "Retirada de la venta",
            _ => "Dada de baja",
        };
        return new EdicionDeAdministracionVista(
            e.EdicionId,
            e.Formato == FormatoDeEdicion.Digital,
            e.Isbn,
            e.IsbnIngresado,
            e.Precio,
            FormatoPeruano.Soles(e.Precio),
            estado,
            e.MotivoDeRetiro,
            e.MotivoDeNoDisponible is { } m ? MotivoTexto(m) : null,
            e.Estado == EstadoDeEdicionConsultado.Activa,
            e.RegistroPendienteEnElInventario == true,
            agotada,
            licencia is null ? null : $"{(licencia.Tipo == TipoDeLicenciaDeEdicion.Comercial ? "Licencia comercial" : "Dominio público")} · {licencia.Titular}",
            licencia is null ? null : (licencia.Tipo == TipoDeLicenciaDeEdicion.Comercial ? "comercial" : "dominioPublico"),
            licencia?.Titular,
            licencia is null ? null : string.Join(", ", licencia.Territorios),
            licencia?.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            licencia is null ? null : (licencia.Formato == FormatoDeArchivoDigital.Epub ? "epub" : "pdf"),
            e.Archivo is null ? null : $"{e.Archivo.Tipo.ToUpperInvariant()} · {Tamano(e.Archivo.TamanoEnBytes)} · huella {e.Archivo.HuellaCorta}");
    }

    /// <summary>
    /// Los nombres de quienes registraron los ingresos (CAT-22), por el contrato público de Identidad: se recorren hasta cuatro páginas de usuarios del personal (200) hasta encontrar a todos. Es un favor a la pantalla: si Identidad no responde o
    /// falta alguien, esa fila muestra el identificador abreviado y el ingreso se ve igual.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, string>> NombresDeLosAutores(IEnumerable<Guid?> ids, CancellationToken cancelacion)
    {
        var buscados = ids.Where(i => i is { } id && id != Guid.Empty).Select(i => i!.Value).ToHashSet();
        var nombres = new Dictionary<Guid, string>();
        if (usuarios is null || buscados.Count == 0 || HttpContext.ActorDeLaSolicitud() is not { } actor)
        {
            return nombres;
        }

        try
        {
            string? despues = null;
            for (var pagina = 0; pagina < 4 && nombres.Count < buscados.Count; pagina++)
            {
                var lista = await usuarios.Listar(actor.UsuarioId, new FiltroDeUsuarios(Despues: despues, Tamano: FiltroDeUsuarios.TamanoMaximo), cancelacion);
                if (!lista.EsExito)
                {
                    break;
                }

                foreach (var usuario in lista.Valor.Usuarios.Where(u => buscados.Contains(u.UsuarioId)))
                {
                    nombres[usuario.UsuarioId] = usuario.Nombre;
                }

                despues = lista.Valor.Siguiente;
                if (despues is null)
                {
                    break;
                }
            }
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            // Sin Identidad los nombres no se muestran: el identificador abreviado basta.
        }

        return nombres;
    }

    private static FilaDeIngresoVista AFila(IngresoDeLaLista i, DateTimeOffset ahora, IReadOnlyDictionary<Guid, string> nombres)
    {
        var estado = i.Estado switch
        {
            EstadoDeIngresoSolicitado.Pendiente => ("Pendiente", "aviso"),
            EstadoDeIngresoSolicitado.Fallido => ("Fallido", "error"),
            _ => ("Registrado", "exito"),
        };
        // El nombre del autor lo resuelve Identidad (CAT-22); sin él, el identificador abreviado.
        var usuario = i.UsuarioId is { } id && id != Guid.Empty ? (nombres.TryGetValue(id, out var nombre) ? nombre : "Usuario " + id.ToString("N")[..8]) : "Sin autor";
        return new FilaDeIngresoVista(i.IngresoSolicitadoId, i.Cantidad.ToString(CultureInfo.InvariantCulture), i.Referencia, FormatoPeruano.FechaYHora(i.Instante), usuario, estado.Item1, estado.Item2, i.Estado == EstadoDeIngresoSolicitado.Pendiente, ahora - i.Instante > TimeSpan.FromHours(24));
    }

    private static string MotivoTexto(MotivoDeNoDisponibleDeEdicion motivo) => motivo switch
    {
        MotivoDeNoDisponibleDeEdicion.LicenciaVencida => "Licencia vencida",
        MotivoDeNoDisponibleDeEdicion.SinPeru => "La licencia no incluye Perú",
        MotivoDeNoDisponibleDeEdicion.RetiradaDeLaVenta => "Retirada de la venta",
        _ => "Dada de baja",
    };

    private static string Tamano(long bytes) => bytes >= 1024 * 1024 ? (bytes / 1024d / 1024d).ToString("0.#", CultureInfo.InvariantCulture) + " MB" : Math.Max(1, bytes / 1024).ToString(CultureInfo.InvariantCulture) + " KB";

    // ---------- Fallos ----------

    private EstadoVista EstadoDeLaFalla(ErrorDeAplicacion error, string parteAfectada, string rutaDeReintento, out int codigo)
    {
        if (error.Categoria is CategoriaDeError.Prohibido or CategoriaDeError.NoAutenticado)
        {
            codigo = error.Categoria == CategoriaDeError.Prohibido ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized;
            return EstadoVista.SinPermiso([new EnlaceDeSalida("Ir al inicio", "/")]);
        }

        if (error.Categoria == CategoriaDeError.NoEncontrado)
        {
            codigo = StatusCodes.Status404NotFound;
            return EstadoVista.Vacio("No encontramos lo que buscas", "Puede que ya no exista.", "Volver al catálogo", "/administracion/obras");
        }

        var traduccion = TraductorDeErrores.Traducir(ProblemasHttp.Crear(HttpContext, opciones, error), rutaDeReintento: rutaDeReintento, parteAfectada: parteAfectada);
        codigo = traduccion.EstadoHttp;
        return traduccion.Vista;
    }

    private async Task<IActionResult> Falla(ErrorDeAplicacion error, string titulo, string parteAfectada, string rutaDeReintento, CancellationToken cancelacion)
    {
        var estado = EstadoDeLaFalla(error, parteAfectada, rutaDeReintento, out var codigo);
        var modelo = await pagina.Completar(new PantallaDeEstadoVista { Estado = estado }, titulo, AreaDeLaPagina.Admin, cancelacion);
        Response.StatusCode = codigo;
        Response.Headers.CacheControl = "no-store";
        return View("~/Views/Estados/Pantalla.cshtml", modelo);
    }
}
