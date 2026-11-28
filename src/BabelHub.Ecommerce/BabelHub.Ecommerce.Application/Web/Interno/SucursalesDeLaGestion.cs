using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>
/// <see cref="ISucursalesEnPantalla"/> (<c>web-paneles-de-gestion</c> PNL-20, PNL-21): solo la administración central. Una lista, las unidades vendidas de la red y una consulta por sucursal (como mucho 8 a la vez, plan §5); los encargados salen
/// de Identidad. El contacto de notificación solo pasa por aquí hacia el formulario: no se imprime ni se conserva.
/// </summary>
internal sealed class SucursalesDeLaGestion(AutorizadorDeLaGestion autorizador, IClienteDeGestionDelInventario inventario, IAdministracionDeUsuarios usuarios) : ISucursalesEnPantalla
{
    private const int ConsultasALaVez = 8;

    /// <summary>Tope de páginas de encargados (1 000 cuentas): un cursor que no termina no cuelga la pantalla.</summary>
    private const int MaximoDePaginas = 20;

    public async Task<Resultado<ListadoDeSucursales>> Buscar(string? texto, CancellationToken cancelacion = default)
    {
        var todas = await Consultar(cancelacion).ConfigureAwait(false);
        if (!todas.EsExito)
        {
            return todas;
        }

        var lectura = TextoBuscado.Leer(texto);
        if (lectura.DemasiadoLargo)
        {
            return Resultado<ListadoDeSucursales>.Fallo(RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoLargo));
        }

        return lectura.Texto is not { } buscado || !todas.Valor.Sucursales.Disponible
            ? todas
            : Resultado<ListadoDeSucursales>.Exito(todas.Valor with
            {
                Sucursales = BloqueDePantalla<IReadOnlyList<FilaDeSucursal>>.ConValor([.. todas.Valor.Sucursales.Valor.Where(s => buscado.SeEncuentraEn(s.Nombre))]),
            });
    }

    public async Task<Resultado<ListadoDeSucursales>> Consultar(CancellationToken cancelacion = default)
    {
        var acceso = await Acceso(cancelacion).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<ListadoDeSucursales>.Fallo(acceso.Error!);
        }

        var lista = inventario.ListarFuentes(cancelacion);
        var vendidas = inventario.ConsultarUnidadesVendidas(null, cancelacion);
        await Task.WhenAll(lista, vendidas).ConfigureAwait(false);
        var fuentes = await lista;
        var unidades = await vendidas;
        if ((SinPermiso(fuentes) ?? SinPermiso(unidades)) is { } impedimento)
        {
            return Resultado<ListadoDeSucursales>.Fallo(impedimento);
        }

        var unidadesDeLaRed = RespuestasDeLaGestion.ABloque(unidades, u => u.Total);
        if (!fuentes.Exitosa)
        {
            return Listado(
                RespuestasDeLaGestion.ABloque<IReadOnlyList<FuenteDeGestion>, IReadOnlyList<FilaDeSucursal>>(fuentes, _ => []),
                new TotalDeLaRed(BloqueDePantalla<TotalesDeStock>.NoDisponible(), unidadesDeLaRed));
        }

        var detalles = await ConsultarCadaUna(fuentes.Valor, cancelacion).ConfigureAwait(false);
        if (detalles.Select(SinPermiso).FirstOrDefault(e => e is not null) is { } fueraDePermiso)
        {
            return Resultado<ListadoDeSucursales>.Fallo(fueraDePermiso);
        }

        var (encargados, sinPermiso) = await Encargados(acceso.Valor.UsuarioId, cancelacion).ConfigureAwait(false);
        if (sinPermiso is not null)
        {
            return Resultado<ListadoDeSucursales>.Fallo(sinPermiso);
        }

        var filas = fuentes.Valor.Select((f, i) => new FilaDeSucursal(
            f.Codigo,
            f.Nombre,
            f.Region,
            f.EsFuenteDeRecepcion,
            encargados is null
                ? BloqueDePantalla<EncargadoEnPantalla>.NoDisponible()
                : BloqueDePantalla<EncargadoEnPantalla>.ConValor(new EncargadoEnPantalla(NombreDe(encargados, f.Codigo))),
            RespuestasDeLaGestion.ABloque(detalles[i], d => new TotalesDeStock(d.Fisico, d.Reservado, d.Vendible)),
            UnidadesDe(unidades, f.Codigo))).ToList();

        // El total de la red es la suma de las sucursales: si falta una, no hay cifra.
        var totales = filas.All(f => f.Totales.Disponible)
            ? BloqueDePantalla<TotalesDeStock>.ConValor(new TotalesDeStock(
                filas.Sum(f => f.Totales.Valor.Fisico), filas.Sum(f => f.Totales.Valor.Reservado), filas.Sum(f => f.Totales.Valor.Vendible)))
            : BloqueDePantalla<TotalesDeStock>.NoDisponible();
        return Listado(BloqueDePantalla<IReadOnlyList<FilaDeSucursal>>.ConValor(filas), new TotalDeLaRed(totales, unidadesDeLaRed));

        static Resultado<ListadoDeSucursales> Listado(BloqueDePantalla<IReadOnlyList<FilaDeSucursal>> sucursales, TotalDeLaRed total) =>
            Resultado<ListadoDeSucursales>.Exito(new ListadoDeSucursales(sucursales, total));
    }

    public async Task<Resultado<BloqueDePantalla<SucursalParaEditar>>> ConsultarParaEditar(string codigoDeSucursal, CancellationToken cancelacion = default)
    {
        var acceso = await autorizador.ExigirSobreLaSucursal(codigoDeSucursal, cancelacion, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<BloqueDePantalla<SucursalParaEditar>>.Fallo(acceso.Error!);
        }

        var fuente = await inventario.ConsultarFuente(codigoDeSucursal, cancelacion).ConfigureAwait(false);
        return RespuestasDeLaGestion.ImpideLaPantalla(fuente) is { } impedimento
            ? Resultado<BloqueDePantalla<SucursalParaEditar>>.Fallo(impedimento)
            : Resultado<BloqueDePantalla<SucursalParaEditar>>.Exito(
                RespuestasDeLaGestion.ABloque(fuente, f => new SucursalParaEditar(f.Codigo, f.Nombre, f.Region, f.ContactoDeNotificacion)));
    }

    public async Task<Resultado<BloqueDePantalla<RecepcionEnPantalla>>> ConsultarRecepcion(CancellationToken cancelacion = default)
    {
        var acceso = await Acceso(cancelacion).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<BloqueDePantalla<RecepcionEnPantalla>>.Fallo(acceso.Error!);
        }

        var fuentes = await inventario.ListarFuentes(cancelacion).ConfigureAwait(false);
        return RespuestasDeLaGestion.ImpideLaPantalla(fuentes) is { } impedimento
            ? Resultado<BloqueDePantalla<RecepcionEnPantalla>>.Fallo(impedimento)
            : Resultado<BloqueDePantalla<RecepcionEnPantalla>>.Exito(RespuestasDeLaGestion.ABloque(fuentes, lista => new RecepcionEnPantalla(
                [.. lista.Select(f => new OpcionDeSucursal(f.Codigo, f.Nombre))], lista.FirstOrDefault(f => f.EsFuenteDeRecepcion)?.Codigo)));
    }

    public async Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> Registrar(RegistrarSucursalEnPantallaEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        var acceso = await Acceso(cancelacion).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<EscrituraEnPantalla<SucursalGuardada>>.Fallo(acceso.Error!);
        }

        var codigo = entrada.Codigo?.Trim();
        List<string> faltan = [];
        if (!AutorizadorDeLaGestion.EsUnCodigo(codigo))
        {
            faltan.Add("codigo");
        }

        Exigir(faltan, entrada.Nombre, "nombre");
        Exigir(faltan, entrada.Region, "region");
        if (faltan.Count > 0)
        {
            return Escrita(EscrituraEnPantalla<SucursalGuardada>.Rechazada(RechazosDeLaGestion.Invalido([.. faltan])));
        }

        var respuesta = await inventario
            .RegistrarFuente(new FuenteARegistrar(codigo!, entrada.Nombre!.Trim(), entrada.Region!.Trim(), Opcional(entrada.ContactoDeNotificacion)), cancelacion)
            .ConfigureAwait(false);

        // En un alta no hay recurso previo: un «no encontrado» es un rechazo más, no una pantalla que no existe.
        return respuesta.EstadoHttp == 404 ? Escrita(EscrituraEnPantalla<SucursalGuardada>.Rechazada(RechazosDeLaGestion.De(respuesta))) : Terminar(respuesta, codigo!);
    }

    public async Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> Editar(EditarSucursalEnPantallaEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        var acceso = await autorizador.ExigirSobreLaSucursal(entrada.Codigo, cancelacion, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<EscrituraEnPantalla<SucursalGuardada>>.Fallo(acceso.Error!);
        }

        List<string> faltan = [];
        Exigir(faltan, entrada.Nombre, "nombre");
        Exigir(faltan, entrada.Region, "region");
        if (faltan.Count > 0)
        {
            return Escrita(EscrituraEnPantalla<SucursalGuardada>.Rechazada(RechazosDeLaGestion.Invalido([.. faltan])));
        }

        var cambios = new CambiosDeFuente(entrada.Nombre!.Trim(), entrada.Region!.Trim(), Opcional(entrada.ContactoDeNotificacion));
        return Terminar(await inventario.EditarFuente(entrada.Codigo!, cambios, cancelacion).ConfigureAwait(false), entrada.Codigo!);
    }

    public async Task<Resultado<EscrituraEnPantalla<SucursalGuardada>>> DesignarRecepcion(string codigoDeSucursal, CancellationToken cancelacion = default)
    {
        var acceso = await autorizador.ExigirSobreLaSucursal(codigoDeSucursal, cancelacion, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false);
        return acceso.EsExito
            ? Terminar(await inventario.DesignarFuenteDeRecepcion(codigoDeSucursal, cancelacion).ConfigureAwait(false), codigoDeSucursal)
            : Resultado<EscrituraEnPantalla<SucursalGuardada>>.Fallo(acceso.Error!);
    }

    private Task<Resultado<SolicitanteDeLaGestion>> Acceso(CancellationToken cancelacion) => autorizador.Exigir(cancelacion, RolesDeLaGestion.AdministradorCentral);

    /// <summary>En el listado, un «no encontrado» de una sucursal no tapa las demás: solo la sesión y el permiso impiden la pantalla.</summary>
    private static ErrorDeAplicacion? SinPermiso(ResultadoDelInventario respuesta) => respuesta.EstadoHttp is 401 or 403 ? RespuestasDeLaGestion.ImpideLaPantalla(respuesta) : null;

    private async Task<ResultadoDelInventario<FuenteConTotales>[]> ConsultarCadaUna(IReadOnlyList<FuenteDeGestion> fuentes, CancellationToken cancelacion)
    {
        using var turnos = new SemaphoreSlim(ConsultasALaVez);

        async Task<ResultadoDelInventario<FuenteConTotales>> Una(string codigo)
        {
            await turnos.WaitAsync(cancelacion).ConfigureAwait(false);
            try
            {
                // Un código que el Inventario liste fuera de la forma admitida no se puede consultar: su fila queda sin cifras.
                return AutorizadorDeLaGestion.EsUnCodigo(codigo)
                    ? await inventario.ConsultarFuente(codigo, cancelacion).ConfigureAwait(false)
                    : ResultadoDelInventario<FuenteConTotales>.SinRespuesta;
            }
            finally
            {
                turnos.Release();
            }
        }

        return await Task.WhenAll(fuentes.Select(f => Una(f.Codigo))).ConfigureAwait(false);
    }

    /// <summary>Los encargados activos, siguiendo el cursor de Identidad; <see langword="null"/> si no responde o no termina (nunca «sin encargado», PNL-23).</summary>
    private async Task<(IReadOnlyList<UsuarioAdministrado>? Encargados, ErrorDeAplicacion? SinPermiso)> Encargados(Guid administradorId, CancellationToken cancelacion)
    {
        List<UsuarioAdministrado> encargados = [];
        try
        {
            string? despues = null;
            for (var pagina = 0; pagina < MaximoDePaginas; pagina++)
            {
                var filtro = new FiltroDeUsuarios(RolDeCuenta.EncargadoDeSucursal, Activo: true, Despues: despues, Tamano: FiltroDeUsuarios.TamanoMaximo);
                var resultado = await usuarios.Listar(administradorId, filtro, cancelacion).ConfigureAwait(false);
                if (!resultado.EsExito)
                {
                    var sinPermiso = resultado.Error!.Categoria is CategoriaDeError.NoAutenticado or CategoriaDeError.Prohibido ? resultado.Error : null;
                    return (null, sinPermiso);
                }

                encargados.AddRange(resultado.Valor.Usuarios);
                despues = resultado.Valor.Siguiente;
                if (despues is null)
                {
                    return (encargados, null);
                }
            }
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            // Identidad no responde: el encargado queda no disponible.
        }

        return (null, null);
    }

    private static string? NombreDe(IReadOnlyList<UsuarioAdministrado> encargados, string codigo)
    {
        var sucursal = IdentificadorDeSucursal.DesdeCodigo(codigo);
        var nombres = encargados.Where(u => sucursal is not null && u.Sucursal == sucursal && u.Activo).Select(u => u.Nombre).ToList();
        return nombres.Count == 0 ? null : string.Join(", ", nombres);
    }

    /// <summary>Las unidades de una sucursal según la consulta de la red; si no la trae, no disponible (nunca cero por omisión).</summary>
    private static BloqueDePantalla<int> UnidadesDe(ResultadoDelInventario<UnidadesVendidasDeGestion> red, string codigo)
    {
        if (!red.Exitosa)
        {
            return RespuestasDeLaGestion.ABloque(red, _ => 0);
        }

        return red.Valor.PorFuente.FirstOrDefault(f => string.Equals(f.CodigoDeFuente, codigo, StringComparison.OrdinalIgnoreCase)) is { } suya
            ? BloqueDePantalla<int>.ConValor(suya.Unidades)
            : BloqueDePantalla<int>.NoDisponible();
    }

    private static void Exigir(List<string> faltan, string? valor, string campo)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            faltan.Add(campo);
        }
    }

    private static string? Opcional(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static Resultado<EscrituraEnPantalla<SucursalGuardada>> Escrita(EscrituraEnPantalla<SucursalGuardada> escritura) =>
        Resultado<EscrituraEnPantalla<SucursalGuardada>>.Exito(escritura);

    private static Resultado<EscrituraEnPantalla<SucursalGuardada>> Terminar(ResultadoDelInventario respuesta, string codigo)
    {
        if (respuesta.Exitosa)
        {
            return Escrita(EscrituraEnPantalla<SucursalGuardada>.Aplicada(new SucursalGuardada(codigo)));
        }

        if (RespuestasDeLaGestion.ImpideLaPantalla(respuesta) is { } impedimento)
        {
            return Resultado<EscrituraEnPantalla<SucursalGuardada>>.Fallo(impedimento);
        }

        return Escrita(respuesta.Estado == EstadoDeLlamadaAlInventario.NoDisponible
            ? EscrituraEnPantalla<SucursalGuardada>.SinConfirmar()
            : EscrituraEnPantalla<SucursalGuardada>.Rechazada(RechazosDeLaGestion.De(respuesta)));
    }
}
