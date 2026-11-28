using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

// Lo común a la composición de las pantallas de gestión (web-paneles-de-gestion T14 a T16, plan §5 y §6): quién puede qué, cómo se lee una respuesta del Inventario y de dónde salen los títulos.

/// <summary>Los roles de la gestión. La Aplicación no referencia <c>Shared</c> (regla 6): una prueba de arquitectura compara estos valores con <c>RolesDeUsuario</c> y falla si divergen.</summary>
internal static class RolesDeLaGestion
{
    public const string EncargadoDeSucursal = "encargado-de-sucursal";
    public const string PersonalDeLogistica = "personal-de-logistica";
    public const string AdministradorCentral = "administrador-central";
}

internal static class ClavesDeLaGestion
{
    public const string NoAutenticado = "no-autenticado";
    public const string Prohibido = "prohibido";
    public const string NoEncontrado = "no-encontrado";
    public const string ServicioNoDisponible = "servicio-no-disponible";
}

internal sealed record SolicitanteDeLaGestion(string Rol, Guid UsuarioId, Guid? SucursalId)
{
    public bool EsEncargado => Rol == RolesDeLaGestion.EncargadoDeSucursal;

    public bool EsAdministracion => Rol == RolesDeLaGestion.AdministradorCentral;

    /// <summary>Si el código es el de la sucursal de su credencial (D20); un código que no se puede resolver no es de nadie.</summary>
    public bool EsSuSucursal(string? codigo) => IdentificadorDeSucursal.DesdeCodigo(codigo) is { } id && SucursalId == id;
}

/// <summary>
/// La autorización de las pantallas de gestión, <b>antes de llamar a nadie</b> (PNL-03): sin sesión es «no autenticado»; un rol que la tabla de permisos no admite o un encargado fuera de su sucursal es «prohibido», y cada intento deja
/// <b>un solo</b> acceso denegado, sin el valor pedido. Lo que solo el Inventario sabe (un traslado entre terceros) lo rechaza y lo registra él.
/// </summary>
internal sealed class AutorizadorDeLaGestion(IActorActual actores, IDenegacionDeAcceso denegaciones)
{
    private const string SinSesion = "sin-sesion";
    private const string FueraDeRol = "fuera-de-rol";
    private const string FueraDeSucursal = "fuera-de-sucursal";

    public static ErrorDeAplicacion NoEncontrado() => new(CategoriaDeError.NoEncontrado, ClavesDeLaGestion.NoEncontrado);

    public async Task<Resultado<SolicitanteDeLaGestion>> Exigir(CancellationToken cancelacion, params string[] roles)
    {
        var actor = actores.Actual;
        if (actor is null or { Tipo: TipoDeActor.Anonimo })
        {
            await Denegar(SinSesion, "ECO-NO-AUTENTICADO", cancelacion).ConfigureAwait(false);
            return Resultado<SolicitanteDeLaGestion>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoAutenticado, ClavesDeLaGestion.NoAutenticado));
        }

        if (actor is { Tipo: TipoDeActor.Usuario, UsuarioId: { } usuario, Rol: { } rol } && roles.Contains(rol, StringComparer.Ordinal))
        {
            return Resultado<SolicitanteDeLaGestion>.Exito(new SolicitanteDeLaGestion(rol, usuario, actor.SucursalId));
        }

        return Resultado<SolicitanteDeLaGestion>.Fallo(await Prohibir(FueraDeRol, cancelacion).ConfigureAwait(false));
    }

    /// <summary>
    /// El rol y, para el encargado, que la sucursal sea la suya. A la administración central, un código que no tiene la forma de uno de sucursal le da «no encontrado» (es un recurso que no existe, no un acceso denegado).
    /// </summary>
    public async Task<Resultado<SolicitanteDeLaGestion>> ExigirSobreLaSucursal(string? codigoDeSucursal, CancellationToken cancelacion, params string[] roles)
    {
        var quien = await Exigir(cancelacion, roles).ConfigureAwait(false);
        if (!quien.EsExito)
        {
            return quien;
        }

        if (quien.Valor.EsEncargado && !quien.Valor.EsSuSucursal(codigoDeSucursal))
        {
            return Resultado<SolicitanteDeLaGestion>.Fallo(await ProhibirLaSucursal(cancelacion).ConfigureAwait(false));
        }

        return EsUnCodigo(codigoDeSucursal) ? quien : Resultado<SolicitanteDeLaGestion>.Fallo(NoEncontrado());
    }

    /// <summary>
    /// La forma exacta de un código de sucursal que el Inventario admite (de 2 a 20 letras minúsculas, dígitos o guiones). <see cref="IdentificadorDeSucursal"/> ignora las mayúsculas, y con un código así el Inventario respondería con un acceso
    /// denegado por cada consulta: se trata como una sucursal que no existe y no se llama a nadie.
    /// </summary>
    public static bool EsUnCodigo(string? codigo) =>
        codigo is { Length: >= 2 and <= 20 } && codigo.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');

    /// <summary>El encargado nombró una sucursal que no es la suya donde la tabla exige la suya (también un destino forjado).</summary>
    public Task<ErrorDeAplicacion> ProhibirLaSucursal(CancellationToken cancelacion) => Prohibir(FueraDeSucursal, cancelacion);

    private async Task<ErrorDeAplicacion> Prohibir(string motivo, CancellationToken cancelacion)
    {
        await Denegar(motivo, "ECO-PROHIBIDO", cancelacion).ConfigureAwait(false);
        return new ErrorDeAplicacion(CategoriaDeError.Prohibido, ClavesDeLaGestion.Prohibido);
    }

    private Task Denegar(string motivo, string codigo, CancellationToken cancelacion) =>
        denegaciones.Registrar(new DenegacionDeAcceso(motivo, ruta: null) { CodigoDeError = codigo }, cancelacion);
}

/// <summary>Cómo se lee en una pantalla una respuesta del Inventario: qué la impide entera y qué solo deja un bloque sin dato (PNL-23).</summary>
internal static class RespuestasDeLaGestion
{
    private const int EsperaPorOmision = 60;

    /// <summary>
    /// El rechazo por el que no se debe mostrar nada: sin sesión, sin permiso (el evento ya lo dejó el Inventario) o un recurso que no existe. <see langword="null"/> si la pantalla sigue.
    /// </summary>
    public static ErrorDeAplicacion? ImpideLaPantalla(ResultadoDelInventario respuesta) =>
        respuesta.Estado != EstadoDeLlamadaAlInventario.Rechazada
            ? null
            : respuesta.EstadoHttp switch
            {
                401 => new ErrorDeAplicacion(CategoriaDeError.NoAutenticado, ClavesDeLaGestion.NoAutenticado),
                403 => new ErrorDeAplicacion(CategoriaDeError.Prohibido, ClavesDeLaGestion.Prohibido),
                404 => AutorizadorDeLaGestion.NoEncontrado(),
                _ => null,
            };

    public static BloqueDePantalla<TBloque> ABloque<T, TBloque>(ResultadoDelInventario<T> respuesta, Func<T, TBloque> convertir)
        where T : notnull =>
        respuesta.Estado switch
        {
            EstadoDeLlamadaAlInventario.Exitosa => BloqueDePantalla<TBloque>.ConValor(convertir(respuesta.Valor)),
            EstadoDeLlamadaAlInventario.LimiteExcedido => BloqueDePantalla<TBloque>.Limitado(respuesta.Limite?.EsperaEnSegundos ?? EsperaPorOmision),
            _ => BloqueDePantalla<TBloque>.NoDisponible(),
        };
}

/// <summary>
/// Las sucursales de la red para encabezados, filtros y selectores, pedidas en cada pantalla (no la lista que la interfaz reutiliza unos minutos): una recién registrada se puede elegir de inmediato (PNL-22, RNF04).
/// </summary>
internal static class SucursalesDeLaRed
{
    public static Func<string, string?> Nombres(ResultadoDelInventario<IReadOnlyList<SucursalPublica>> lista) =>
        codigo => lista.Exitosa ? lista.Valor.FirstOrDefault(s => string.Equals(s.Codigo, codigo, StringComparison.OrdinalIgnoreCase))?.Nombre : null;

    public static BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>> Opciones(ResultadoDelInventario<IReadOnlyList<SucursalPublica>> lista) =>
        RespuestasDeLaGestion.ABloque<IReadOnlyList<SucursalPublica>, IReadOnlyList<OpcionDeSucursal>>(lista, s => [.. s.Select(o => new OpcionDeSucursal(o.Codigo, o.Nombre))]);
}

/// <summary>Los títulos de las pantallas de gestión: del catálogo, en serie y por lotes; lo que no responde o no conoce queda sin ficha (PNL-07, PNL-23).</summary>
internal static class LibrosDeLaGestion
{
    public static FichaEnPantalla Ficha(EdicionParaLaGestion edicion) => new(edicion.Titulo, edicion.Autor, edicion.Isbn, edicion.DadaDeBaja);

    /// <summary>La búsqueda por título, autor o ISBN (hasta 50); <see langword="null"/> si el catálogo no responde, que no es lo mismo que no encontrar nada.</summary>
    public static async Task<BusquedaDeEdicionesParaLaGestion?> Buscar(IEdicionesParaLaGestion catalogo, string texto, CancellationToken cancelacion)
    {
        try
        {
            var resultado = await catalogo.Buscar(texto, IEdicionesParaLaGestion.MaximoDeEdiciones, cancelacion).ConfigureAwait(false);
            return resultado.EsExito ? resultado.Valor : null;
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            return null;
        }
    }

    public static async Task<Func<Guid, LibroEnPantalla>> Describir(IEdicionesParaLaGestion catalogo, IEnumerable<Guid> edicionIds, CancellationToken cancelacion)
    {
        var fichas = new Dictionary<Guid, FichaEnPantalla>();
        foreach (var lote in edicionIds.Distinct().Chunk(IEdicionesParaLaGestion.MaximoDeEdiciones))
        {
            try
            {
                var descritas = await catalogo.Describir(lote, cancelacion).ConfigureAwait(false);
                if (!descritas.EsExito)
                {
                    break;
                }

                foreach (var edicion in descritas.Valor)
                {
                    fichas[edicion.EdicionId] = Ficha(edicion);
                }
            }
            catch (Exception) when (!cancelacion.IsCancellationRequested)
            {
                // El catálogo no responde: las cifras se muestran igual y lo que falte queda sin ficha.
                break;
            }
        }

        return id => new LibroEnPantalla(id, fichas.GetValueOrDefault(id));
    }
}
