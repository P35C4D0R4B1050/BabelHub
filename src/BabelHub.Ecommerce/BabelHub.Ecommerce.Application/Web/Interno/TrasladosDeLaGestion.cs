using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>
/// <see cref="ITrasladosEnPantalla"/> (<c>web-paneles-de-gestion</c> PNL-14 a PNL-17, PNL-19, PNL-30). Las pantallas de una sucursal son de su encargado y las de la red, de logística y la administración central (spec §5); lo que depende del
/// traslado mismo (un tercero, un origen forjado) lo rechaza y lo registra el Inventario.
/// </summary>
internal sealed class TrasladosDeLaGestion(
    AutorizadorDeLaGestion autorizador, IClienteDeGestionDelInventario inventario, IEdicionesParaLaGestion catalogo, IListaDeSucursales sucursales) : ITrasladosEnPantalla
{
    private const int TamanoDePagina = 20;
    private const int HorasDeDemora = 48;

    public async Task<Resultado<TrasladosDeSucursalEnPantalla>> ConsultarDeSucursal(ConsultaDeTrasladosDeSucursal consulta, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var acceso = await autorizador.ExigirSobreLaSucursal(consulta.CodigoDeSucursal, cancelacion, RolesDeLaGestion.EncargadoDeSucursal).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<TrasladosDeSucursalEnPantalla>.Fallo(acceso.Error!);
        }

        var codigo = consulta.CodigoDeSucursal;
        var entrantes = inventario.ListarTraslados(
            new FiltroDeTrasladosDeGestion(consulta.Estado, CodigoDeDestino: codigo, Pagina: Math.Max(consulta.PaginaDeEntrantes, 1), Tamano: TamanoDePagina), cancelacion);
        var salientes = inventario.ListarTraslados(
            new FiltroDeTrasladosDeGestion(consulta.Estado, CodigoDeOrigen: codigo, Pagina: Math.Max(consulta.PaginaDeSalientes, 1), Tamano: TamanoDePagina), cancelacion);
        var listas = await Task.WhenAll(entrantes, salientes).ConfigureAwait(false);
        if (listas.Select(RespuestasDeLaGestion.ImpideLaPantalla).FirstOrDefault(e => e is not null) is { } impedimento)
        {
            return Resultado<TrasladosDeSucursalEnPantalla>.Fallo(impedimento);
        }

        var fila = await Filas(listas.Where(l => l.Exitosa).SelectMany(l => l.Valor.Elementos), acceso.Valor, cancelacion).ConfigureAwait(false);
        var nombre = await NombresDeLaGestion.De(sucursales, cancelacion).ConfigureAwait(false);
        return Resultado<TrasladosDeSucursalEnPantalla>.Exito(new TrasladosDeSucursalEnPantalla(
            new SucursalEnPantalla(codigo, nombre(codigo)), Pagina(listas[0], fila), Pagina(listas[1], fila)));
    }

    public async Task<Resultado<TrasladosDeLaRedEnPantalla>> ConsultarDeLaRed(ConsultaDeTrasladosDeLaRed consulta, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var acceso = await autorizador.Exigir(cancelacion, RolesDeLaGestion.PersonalDeLogistica, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<TrasladosDeLaRedEnPantalla>.Fallo(acceso.Error!);
        }

        var origen = string.IsNullOrWhiteSpace(consulta.Origen) ? null : consulta.Origen;
        var destino = string.IsNullOrWhiteSpace(consulta.Destino) ? null : consulta.Destino;
        var pagina = Math.Max(consulta.Pagina, 1);

        // Un filtro que ningún traslado puede cumplir (un código que no lo es, o «demorados» con otro estado) no se pregunta.
        var imposible = (origen is not null && !AutorizadorDeLaGestion.EsUnCodigo(origen))
            || (destino is not null && !AutorizadorDeLaGestion.EsUnCodigo(destino))
            || (consulta.SoloDemorados && consulta.Estado is { } otro && otro != EstadoDeTrasladoDeGestion.Solicitado);
        var filtro = consulta.SoloDemorados
            ? new FiltroDeTrasladosDeGestion(
                EstadoDeTrasladoDeGestion.Solicitado, CodigoDeOrigen: origen, CodigoDeDestino: destino, Vinculado: true, DemoraMinimaEnHoras: HorasDeDemora, Pagina: pagina, Tamano: TamanoDePagina)
            : new FiltroDeTrasladosDeGestion(consulta.Estado, CodigoDeOrigen: origen, CodigoDeDestino: destino, Pagina: pagina, Tamano: TamanoDePagina);
        var lista = imposible
            ? ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>.ConValor(new PaginaDeGestion<TrasladoDeGestion>([], 1, TamanoDePagina, 0))
            : await inventario.ListarTraslados(filtro, cancelacion).ConfigureAwait(false);
        if (RespuestasDeLaGestion.ImpideLaPantalla(lista) is { } impedimento)
        {
            return Resultado<TrasladosDeLaRedEnPantalla>.Fallo(impedimento);
        }

        var fila = await Filas(lista.Exitosa ? lista.Valor.Elementos : [], acceso.Valor, cancelacion).ConfigureAwait(false);
        return Resultado<TrasladosDeLaRedEnPantalla>.Exito(new TrasladosDeLaRedEnPantalla(await Opciones(cancelacion).ConfigureAwait(false), Pagina(lista, fila)));
    }

    public async Task<Resultado<SolicitudDeTrasladoEnPantalla>> PrepararSolicitud(PreparacionDeSolicitud preparacion, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(preparacion);
        var (quien, error) = await AccesoASolicitar(preparacion.SucursalDeLaPantalla, preparacion.Destino, cancelacion).ConfigureAwait(false);
        if (error is not null)
        {
            return Resultado<SolicitudDeTrasladoEnPantalla>.Fallo(error);
        }

        var propia = quien!.EsEncargado ? preparacion.SucursalDeLaPantalla : null;
        var destino = propia ?? (AutorizadorDeLaGestion.EsUnCodigo(preparacion.Destino) ? preparacion.Destino : null);
        Guid? elegida = preparacion.EdicionId is { } id && id != Guid.Empty ? id : null;

        BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>>? origenes = null;
        if (elegida is { } edicion && destino is not null)
        {
            var respuesta = await inventario.ConsultarOrigenesPosibles(edicion, destino, cancelacion).ConfigureAwait(false);
            if (respuesta.Estado == EstadoDeLlamadaAlInventario.Rechazada && respuesta.Codigo == CodigosDelInventarioEnLaGestion.EdicionNoImpresa)
            {
                origenes = BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>>.ConValor([]);
            }
            else if (RespuestasDeLaGestion.ImpideLaPantalla(respuesta) is { } impedimento)
            {
                return Resultado<SolicitudDeTrasladoEnPantalla>.Fallo(impedimento);
            }
            else
            {
                origenes = RespuestasDeLaGestion.ABloque<IReadOnlyList<OrigenDeTraslado>, IReadOnlyList<OpcionDeSucursal>>(
                    respuesta, o => [.. o.Select(s => new OpcionDeSucursal(s.Codigo, s.Nombre))]);
            }
        }

        var busqueda = EstadoDeLaBusqueda.SinTexto;
        IReadOnlyList<LibroEnPantalla> coincidencias = [];
        if (TextoDeBusqueda.Sanear(preparacion.Texto) is { } texto)
        {
            var encontradas = await LibrosDeLaGestion.Buscar(catalogo, texto, cancelacion).ConfigureAwait(false);
            busqueda = encontradas switch
            {
                null => EstadoDeLaBusqueda.NoDisponible,
                { Ediciones.Count: 0 } => EstadoDeLaBusqueda.SinCoincidencias,
                { HayMas: true } => EstadoDeLaBusqueda.Recortada,
                _ => EstadoDeLaBusqueda.Completa,
            };
            coincidencias = [.. (encontradas?.Ediciones ?? []).Select(e => new LibroEnPantalla(e.EdicionId, LibrosDeLaGestion.Ficha(e)))];
        }

        LibroEnPantalla? libro = null;
        if (elegida is { } delLibro)
        {
            libro = coincidencias.FirstOrDefault(l => l.EdicionId == delLibro)
                ?? (await LibrosDeLaGestion.Describir(catalogo, [delLibro], cancelacion).ConfigureAwait(false))(delLibro);
        }

        SucursalEnPantalla? fijo = null;
        BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>>? elegibles = null;
        if (propia is not null)
        {
            var nombre = await NombresDeLaGestion.De(sucursales, cancelacion).ConfigureAwait(false);
            fijo = new SucursalEnPantalla(propia, nombre(propia));
        }
        else
        {
            elegibles = await Opciones(cancelacion).ConfigureAwait(false);
        }

        return Resultado<SolicitudDeTrasladoEnPantalla>.Exito(new SolicitudDeTrasladoEnPantalla(fijo, elegibles, busqueda, coincidencias, libro, destino, origenes));
    }

    public async Task<Resultado<EscrituraEnPantalla<TrasladoSolicitado>>> Solicitar(SolicitarTrasladoEnPantallaEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        var (quien, error) = await AccesoASolicitar(entrada.SucursalDeLaPantalla, entrada.Destino, cancelacion).ConfigureAwait(false);
        if (error is not null)
        {
            return Resultado<EscrituraEnPantalla<TrasladoSolicitado>>.Fallo(error);
        }

        var destino = quien!.EsEncargado ? entrada.SucursalDeLaPantalla : entrada.Destino;
        List<string> faltan = [];
        if (entrada.EdicionId == Guid.Empty)
        {
            faltan.Add("edicion");
        }

        if (!AutorizadorDeLaGestion.EsUnCodigo(entrada.Origen))
        {
            faltan.Add("origen");
        }

        if (!AutorizadorDeLaGestion.EsUnCodigo(destino))
        {
            faltan.Add("destino");
        }

        if (entrada.Cantidad is null)
        {
            faltan.Add("cantidad");
        }

        if (string.IsNullOrWhiteSpace(entrada.Motivo))
        {
            faltan.Add("motivo");
        }

        if (faltan.Count > 0)
        {
            return Escrita(EscrituraEnPantalla<TrasladoSolicitado>.Rechazada(RechazosDeLaGestion.Invalido([.. faltan])));
        }

        var respuesta = await inventario
            .SolicitarTraslado(new SolicitudDeTraslado(entrada.EdicionId, entrada.Cantidad!.Value, entrada.Origen!, destino!, entrada.Motivo!.Trim()), cancelacion)
            .ConfigureAwait(false);
        if (respuesta.Exitosa)
        {
            return Escrita(EscrituraEnPantalla<TrasladoSolicitado>.Aplicada(new TrasladoSolicitado(respuesta.Valor.TrasladoId, respuesta.Valor.Numero)));
        }

        if (respuesta.EstadoHttp is 401 or 403)
        {
            return Resultado<EscrituraEnPantalla<TrasladoSolicitado>>.Fallo(RespuestasDeLaGestion.ImpideLaPantalla(respuesta)!);
        }

        return Escrita(respuesta.Estado == EstadoDeLlamadaAlInventario.NoDisponible
            ? EscrituraEnPantalla<TrasladoSolicitado>.SinConfirmar()
            : EscrituraEnPantalla<TrasladoSolicitado>.Rechazada(RechazosDeLaGestion.De(respuesta)));

        static Resultado<EscrituraEnPantalla<TrasladoSolicitado>> Escrita(EscrituraEnPantalla<TrasladoSolicitado> escritura) => Resultado<EscrituraEnPantalla<TrasladoSolicitado>>.Exito(escritura);
    }

    public async Task<Resultado<ResultadoDeAccionDeTraslado>> Actuar(AccionSobreTrasladoEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        var esGuia = entrada.Accion == AccionDeTraslado.RegistrarGuia;
        // En la pantalla de una sucursal actúa su encargado y la guía no es suya; en la de la red, la administración central y, para la guía, también logística.
        var acceso = entrada.SucursalDeLaPantalla is { } codigo
            ? await autorizador.ExigirSobreLaSucursal(codigo, cancelacion, esGuia ? [] : [RolesDeLaGestion.EncargadoDeSucursal]).ConfigureAwait(false)
            : await autorizador
                .Exigir(cancelacion, esGuia ? [RolesDeLaGestion.PersonalDeLogistica, RolesDeLaGestion.AdministradorCentral] : [RolesDeLaGestion.AdministradorCentral])
                .ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<ResultadoDeAccionDeTraslado>.Fallo(acceso.Error!);
        }

        if (entrada.TrasladoId == Guid.Empty || !Enum.IsDefined(entrada.Accion))
        {
            return Resultado<ResultadoDeAccionDeTraslado>.Fallo(AutorizadorDeLaGestion.NoEncontrado());
        }

        var motivo = entrada.Motivo?.Trim() ?? string.Empty;
        var numeroDeGuia = entrada.Guia?.Trim() ?? string.Empty;
        var falta = entrada.Accion switch
        {
            AccionDeTraslado.Rechazar or AccionDeTraslado.Cancelar when motivo.Length == 0 => "motivo",
            AccionDeTraslado.RegistrarGuia when numeroDeGuia.Length == 0 => "guia",
            _ => null,
        };
        if (falta is not null)
        {
            return Terminada(EscrituraEnPantalla<FilaDeTraslado>.Rechazada(RechazosDeLaGestion.Invalido(falta)));
        }

        var id = entrada.TrasladoId;
        var respuesta = await (entrada.Accion switch
        {
            AccionDeTraslado.Aprobar => inventario.AprobarTraslado(id, cancelacion),
            AccionDeTraslado.Rechazar => inventario.RechazarTraslado(id, motivo, cancelacion),
            AccionDeTraslado.Cancelar => inventario.CancelarTraslado(id, motivo, cancelacion),
            AccionDeTraslado.Despachar => inventario.DespacharTraslado(id, cancelacion),
            AccionDeTraslado.Recibir => inventario.RecibirTraslado(id, cancelacion),
            _ => inventario.RegistrarGuiaDeTraslado(id, numeroDeGuia, cancelacion),
        }).ConfigureAwait(false);

        if (respuesta.Exitosa)
        {
            var fila = await Filas([respuesta.Valor], acceso.Valor, cancelacion).ConfigureAwait(false);
            return Terminada(EscrituraEnPantalla<FilaDeTraslado>.Aplicada(fila(respuesta.Valor)));
        }

        if (RespuestasDeLaGestion.ImpideLaPantalla(respuesta) is { } impedimento)
        {
            return Resultado<ResultadoDeAccionDeTraslado>.Fallo(impedimento);
        }

        var escritura = respuesta.Estado == EstadoDeLlamadaAlInventario.NoDisponible
            ? EscrituraEnPantalla<FilaDeTraslado>.SinConfirmar()
            : EscrituraEnPantalla<FilaDeTraslado>.Rechazada(RechazosDeLaGestion.De(respuesta));

        // Un dato inválido o un límite no cambian el traslado; en lo demás se muestra cómo está ahora (PNL-16).
        if (escritura.Rechazo?.Causa is MotivoDeRechazoEnPantalla.DatoInvalido or MotivoDeRechazoEnPantalla.LimiteExcedido)
        {
            return Terminada(escritura);
        }

        var actual = await inventario.ConsultarTraslado(id, cancelacion).ConfigureAwait(false);
        var comoEsta = await Filas(actual.Exitosa ? [actual.Valor] : [], acceso.Valor, cancelacion).ConfigureAwait(false);
        return Terminada(escritura, RespuestasDeLaGestion.ABloque(actual, comoEsta));

        static Resultado<ResultadoDeAccionDeTraslado> Terminada(EscrituraEnPantalla<FilaDeTraslado> escritura, BloqueDePantalla<FilaDeTraslado>? estado = null) =>
            Resultado<ResultadoDeAccionDeTraslado>.Exito(new ResultadoDeAccionDeTraslado(escritura, estado));
    }

    /// <summary>Quién puede pedir un traslado desde esta pantalla: el encargado desde la suya, con su sucursal como destino (uno forjado es acceso denegado, plan §6); la administración central desde la de la red.</summary>
    private async Task<(SolicitanteDeLaGestion? Quien, ErrorDeAplicacion? Error)> AccesoASolicitar(string? sucursalDeLaPantalla, string? destino, CancellationToken cancelacion)
    {
        var acceso = sucursalDeLaPantalla is null
            ? await autorizador.Exigir(cancelacion, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false)
            : await autorizador.ExigirSobreLaSucursal(sucursalDeLaPantalla, cancelacion, RolesDeLaGestion.EncargadoDeSucursal).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return (null, acceso.Error);
        }

        return acceso.Valor.EsEncargado && !string.IsNullOrWhiteSpace(destino) && !acceso.Valor.EsSuSucursal(destino)
            ? (null, await autorizador.ProhibirLaSucursal(cancelacion).ConfigureAwait(false))
            : (acceso.Valor, null);
    }

    /// <summary>Las acciones de la tabla de permisos (spec §5) que además admite el estado; un traslado de un pedido no se rechaza ni se cancela (TRA-16, TRA-18).</summary>
    private static IReadOnlyList<AccionDeTraslado> Acciones(TrasladoDeGestion t, SolicitanteDeLaGestion quien)
    {
        var comoOrigen = quien.EsAdministracion || (quien.EsEncargado && quien.EsSuSucursal(t.CodigoDeOrigen));
        var comoDestino = quien.EsAdministracion || (quien.EsEncargado && quien.EsSuSucursal(t.CodigoDeDestino));
        var conGuia = quien.EsAdministracion || quien.Rol == RolesDeLaGestion.PersonalDeLogistica;
        var libre = t.PedidoId is null;
        var solicitado = t.Estado == EstadoDeTrasladoDeGestion.Solicitado;
        var aprobado = t.Estado == EstadoDeTrasladoDeGestion.Aprobado;
        var enTransito = t.Estado == EstadoDeTrasladoDeGestion.EnTransito;

        (AccionDeTraslado Accion, bool Ofrecida)[] tabla =
        [
            (AccionDeTraslado.Aprobar, comoOrigen && solicitado),
            (AccionDeTraslado.Rechazar, comoOrigen && solicitado && libre),
            (AccionDeTraslado.Cancelar, comoOrigen && (solicitado || aprobado) && libre),
            (AccionDeTraslado.Despachar, comoOrigen && aprobado),
            (AccionDeTraslado.Recibir, comoDestino && enTransito),
            (AccionDeTraslado.RegistrarGuia, conGuia && (aprobado || enTransito)),
        ];
        return [.. tabla.Where(a => a.Ofrecida).Select(a => a.Accion)];
    }

    private static BloqueDePantalla<PaginaEnPantalla<FilaDeTraslado>> Pagina(ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>> lista, Func<TrasladoDeGestion, FilaDeTraslado> fila) =>
        RespuestasDeLaGestion.ABloque(lista, p => new PaginaEnPantalla<FilaDeTraslado>([.. p.Elementos.Select(fila)], p.Pagina, p.Tamano, p.Total));

    private async Task<Func<TrasladoDeGestion, FilaDeTraslado>> Filas(IEnumerable<TrasladoDeGestion> traslados, SolicitanteDeLaGestion quien, CancellationToken cancelacion)
    {
        var libro = await LibrosDeLaGestion.Describir(catalogo, traslados.Select(t => t.EdicionId), cancelacion).ConfigureAwait(false);
        var nombre = await NombresDeLaGestion.De(sucursales, cancelacion).ConfigureAwait(false);
        return t => new FilaDeTraslado(
            t.TrasladoId, t.Numero, libro(t.EdicionId), t.Cantidad,
            new SucursalEnPantalla(t.CodigoDeOrigen, nombre(t.CodigoDeOrigen)), new SucursalEnPantalla(t.CodigoDeDestino, nombre(t.CodigoDeDestino)),
            t.Estado, t.SolicitadoEn, t.Motivo, t.MotivoDeCierre, t.Guia, t.PedidoId is not null, t.PedidoAnulado,
            t.PedidoId is null ? null : t.FechaEstimadaDeLlegada, Acciones(t, quien));
    }

    private async Task<BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>>> Opciones(CancellationToken cancelacion) =>
        await NombresDeLaGestion.Lista(sucursales, cancelacion).ConfigureAwait(false) is { } conocidas
            ? BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>>.ConValor([.. conocidas.Sucursales.Select(s => new OpcionDeSucursal(s.Codigo, s.Nombre))])
            : BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>>.NoDisponible();
}
