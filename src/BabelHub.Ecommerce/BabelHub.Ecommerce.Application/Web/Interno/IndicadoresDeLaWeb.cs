using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Web;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>Lo que comparten los cálculos de una consulta: el periodo, la sucursal (nula en la red) y la lista de sucursales (nula si no respondió).</summary>
internal sealed record AmbitoDeCalculo(PeriodoDeIndicadores Periodo, string? Sucursal, IReadOnlyList<SucursalPublica>? Red)
{
    public string? Nombre(string codigo) => Red?.FirstOrDefault(s => string.Equals(s.Codigo, codigo, StringComparison.OrdinalIgnoreCase))?.Nombre;

    public SucursalEnPantalla EnPantalla(string codigo) => new(codigo, Nombre(codigo));

    /// <summary>Las sucursales con fila: la pedida o, en la red, todas las conocidas (con ceros si no tienen movimiento) más las que traigan cifras.</summary>
    public IReadOnlyList<string> Filas(IEnumerable<string?> conCifras) =>
        Sucursal is { } una
            ? [una]
            : [.. (Red?.Select(s => s.Codigo) ?? []).Concat(conCifras.OfType<string>()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}

/// <summary>
/// <see cref="IIndicadores"/> (<c>ecommerce-indicadores</c> D01): comprueba rol y sucursal <b>antes de llamar a nadie</b> (un solo acceso denegado, KPI-02) y compone los seis grupos a la vez, cada uno en su propio ámbito de dependencias y con
/// su plazo: el que no responde queda no disponible, sin ceros ni cifras parciales, y los demás se ven (KPI-12, KPI-23). Es el único consumidor de las cifras de Pagos: para un encargado nada sale de aquí sin que Pedidos se lo reconozca a su
/// sucursal. Ningún identificador de pedido ni de línea llega a la pantalla (KPI-17).
/// </summary>
internal sealed partial class IndicadoresDeLaWeb(
    AutorizadorDeLaGestion autorizador,
    IClienteDelInventario sucursales,
    IClienteDeGestionDelInventario inventario,
    ICifrasDeCobros cobrosAprobados,
    ICifrasDeReembolsos reembolsosCompletados,
    ICifrasDeVentas cifrasDeVentas,
    IConsultaDeCatalogo catalogo,
    IAlcanceDeCalculo alcance,
    OpcionesDeIndicadores opciones,
    IReloj reloj,
    IAuditoria auditoria,
    TimeProvider? temporizador = null) : IIndicadores
{
    private const int ConsultasALaVez = 8;
    private const int EdicionesPorConsulta = 50;

    /// <summary>La lista de sucursales espera como mucho una quinta parte del plazo: el resto queda para los grupos.</summary>
    private const int ParteDelPlazoParaLaLista = 5;

    public async Task<Resultado<IndicadoresEnPantalla>> Consultar(ConsultaDeIndicadores consulta, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        using var pagina = PlazoDeLaPagina(cancelacion);
        var preparado = await Preparar(consulta.SucursalDeLaPantalla, consulta.Sucursal, consulta.Periodo, pagina.Token, cancelacion).ConfigureAwait(false);
        if (!preparado.EsExito)
        {
            return Resultado<IndicadoresEnPantalla>.Fallo(preparado.Error!);
        }

        var (ambito, esAdministracion) = preparado.Valor;
        var calculadoEn = reloj.Ahora;
        var ventas = Grupo((c, t) => c.Ventas(ambito, t), leeLaBase: true, pagina.Token, cancelacion);
        var pedidos = Grupo((c, t) => c.PedidosPorEstado(ambito, t), leeLaBase: true, pagina.Token, cancelacion);
        var titulos = Grupo((c, t) => c.Titulos(ambito, t), leeLaBase: true, pagina.Token, cancelacion);
        var stock = Grupo((c, t) => c.Stock(ambito, t), leeLaBase: false, pagina.Token, cancelacion);
        var traslados = Grupo((c, t) => c.Traslados(ambito, t), leeLaBase: false, pagina.Token, cancelacion);
        var reembolsos = Grupo((c, t) => c.Reembolsos(ambito, t), leeLaBase: true, pagina.Token, cancelacion);
        await Task.WhenAll(ventas, pedidos, titulos, stock, traslados, reembolsos).ConfigureAwait(false);

        var impedimento = (await ventas).SinPermiso ?? (await pedidos).SinPermiso ?? (await titulos).SinPermiso ?? (await stock).SinPermiso ?? (await traslados).SinPermiso ?? (await reembolsos).SinPermiso;
        if (impedimento is not null)
        {
            return Resultado<IndicadoresEnPantalla>.Fallo(impedimento);
        }

        var pantalla = new IndicadoresEnPantalla(
            new PeriodoEnPantalla(ambito.Periodo.Dias, ambito.Periodo.Desde, ambito.Periodo.Hasta),
            calculadoEn,
            ambito.Sucursal is { } pedida ? ambito.EnPantalla(pedida) : null,
            esAdministracion ? Elegibles(ambito, (await ventas).Bloque, (await reembolsos).Bloque) : null,
            ambito.Red is null,
            (await ventas).Bloque,
            (await pedidos).Bloque,
            (await titulos).Bloque,
            (await stock).Bloque,
            (await traslados).Bloque,
            (await reembolsos).Bloque);

        // Sin la lista no se sabe si la sucursal pedida existe: sin ninguna cifra suya se trata como no disponible, nunca como una sucursal sin movimiento (plan §8).
        return Resultado<IndicadoresEnPantalla>.Exito(
            SucursalSinConfirmar(ambito, esAdministracion) && !HayCifras(pantalla.Ventas, pantalla.Pedidos, pantalla.Reembolsos) ? SinCifras(pantalla) : pantalla);
    }

    /// <summary>El permiso, el periodo y la sucursal, en ese orden; y la lista de sucursales, que puede faltar (KPI-02, KPI-21, KPI-22).</summary>
    private async Task<Resultado<(AmbitoDeCalculo Ambito, bool EsAdministracion)>> Preparar(
        string? sucursalDeLaPantalla, string? sucursalPedida, string? periodoPedido, CancellationToken pagina, CancellationToken cancelacion)
    {
        var acceso = sucursalDeLaPantalla is null
            ? await autorizador.Exigir(cancelacion, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false)
            : await autorizador.ExigirSobreLaSucursal(sucursalDeLaPantalla, cancelacion, RolesDeLaGestion.EncargadoDeSucursal).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Fallo(acceso.Error!);
        }

        // Una sucursal distinta de la propia se rechaza, nunca se sustituye en silencio.
        if (sucursalDeLaPantalla is not null && !string.IsNullOrEmpty(sucursalPedida) && sucursalPedida != sucursalDeLaPantalla)
        {
            return Fallo(await autorizador.ProhibirLaSucursal(cancelacion).ConfigureAwait(false));
        }

        if (PeriodoDeIndicadores.Crear(periodoPedido, reloj.Ahora) is not { } periodo)
        {
            return Fallo(Invalido("periodo"));
        }

        var sucursal = sucursalDeLaPantalla ?? (string.IsNullOrEmpty(sucursalPedida) ? null : sucursalPedida);
        if (sucursal is not null && !AutorizadorDeLaGestion.EsUnCodigo(sucursal))
        {
            return Fallo(Invalido("sucursal"));
        }

        var red = await ListaDeSucursales(pagina, cancelacion).ConfigureAwait(false);
        if (sucursalDeLaPantalla is null && sucursal is not null && red is not null && red.All(s => s.Codigo != sucursal))
        {
            return Fallo(Invalido("sucursal"));
        }

        return Resultado<(AmbitoDeCalculo, bool)>.Exito((new AmbitoDeCalculo(periodo, sucursal, red), sucursalDeLaPantalla is null));

        static Resultado<(AmbitoDeCalculo, bool)> Fallo(ErrorDeAplicacion error) => Resultado<(AmbitoDeCalculo, bool)>.Fallo(error);
    }

    private static ErrorDeAplicacion Invalido(string campo) =>
        new(CategoriaDeError.Validacion, "validacion-fallida", [new ErrorDeCampo(campo, ConstructorDeValidacion.FormatoInvalido)]);

    /// <summary>Un plazo que cuenta con <see cref="TimeProvider"/> (en las pruebas, un reloj manual) y que también corta la cancelación de quien pidió.</summary>
    private sealed class PlazoConReloj : IDisposable
    {
        private readonly CancellationTokenSource _vencimiento;
        private readonly CancellationTokenSource _enlazado;

        public PlazoConReloj(TimeSpan duracion, TimeProvider temporizador, CancellationToken cancelacion)
        {
            _vencimiento = new CancellationTokenSource(duracion, temporizador);
            _enlazado = CancellationTokenSource.CreateLinkedTokenSource(cancelacion, _vencimiento.Token);
        }

        public CancellationToken Token => _enlazado.Token;

        public void Dispose()
        {
            _enlazado.Dispose();
            _vencimiento.Dispose();
        }
    }

    /// <summary>El plazo único de la consulta o la descarga, que empieza antes de pedir la lista.</summary>
    private PlazoConReloj PlazoDeLaPagina(CancellationToken cancelacion) => new(opciones.PlazoPorGrupo, temporizador ?? TimeProvider.System, cancelacion);

    private async Task<IReadOnlyList<SucursalPublica>?> ListaDeSucursales(CancellationToken pagina, CancellationToken cancelacion)
    {
        using var plazo = new PlazoConReloj(opciones.PlazoPorGrupo / ParteDelPlazoParaLaLista, temporizador ?? TimeProvider.System, pagina);
        try
        {
            var lista = await sucursales.ListarSucursales(plazo.Token).WaitAsync(plazo.Token).ConfigureAwait(false);
            return lista.Exitosa ? lista.Valor : null;
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            return null;
        }
    }

    // ---------- El cálculo de un grupo, aislado ----------

    private sealed record GrupoCalculado<T>(BloqueDePantalla<T> Bloque, ErrorDeAplicacion? SinPermiso = null);

    /// <summary>Por qué un grupo no tiene cifras: el fallo de un módulo o del Inventario.</summary>
    private sealed class GrupoSinCifras : Exception
    {
        public GrupoSinCifras()
        {
        }

        public GrupoSinCifras(ErrorDeAplicacion error) => SinPermiso = error.Categoria is CategoriaDeError.NoAutenticado or CategoriaDeError.Prohibido ? error : null;

        public GrupoSinCifras(ResultadoDelInventario respuesta)
        {
            SinPermiso = respuesta.EstadoHttp is 401 or 403 ? RespuestasDeLaGestion.ImpideLaPantalla(respuesta) : null;
            Espera = respuesta.Estado == EstadoDeLlamadaAlInventario.LimiteExcedido ? respuesta.Limite?.EsperaEnSegundos ?? 60 : null;
        }

        public ErrorDeAplicacion? SinPermiso { get; }

        public int? Espera { get; }
    }

    private static T Exigir<T>(Resultado<T> resultado) => resultado.EsExito ? resultado.Valor : throw new GrupoSinCifras(resultado.Error!);

    private static T Exigir<T>(ResultadoDelInventario<T> respuesta)
        where T : notnull => respuesta.Exitosa ? respuesta.Valor : throw new GrupoSinCifras(respuesta);

    private async Task<GrupoCalculado<T>> Grupo<T>(Func<IndicadoresDeLaWeb, CancellationToken, Task<T>> calculo, bool leeLaBase, CancellationToken plazo, CancellationToken cancelacion)
    {
        Task<T>? enCurso = null;
        try
        {
            enCurso = alcance.Calcular(calculo, leeLaBase, plazo);
            // Al vencer el plazo se deja de esperar aunque algo no atienda la cancelación (D03).
            return new GrupoCalculado<T>(BloqueDePantalla<T>.ConValor(await enCurso.WaitAsync(plazo).ConfigureAwait(false)));
        }
        catch (GrupoSinCifras sin)
        {
            return new GrupoCalculado<T>(sin.Espera is { } espera ? BloqueDePantalla<T>.Limitado(espera) : BloqueDePantalla<T>.NoDisponible(), sin.SinPermiso);
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            // Una fuente que falla, el plazo vencido o un dato inválido: sin cifras.
            _ = enCurso?.ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            return new GrupoCalculado<T>(BloqueDePantalla<T>.NoDisponible());
        }
    }

    // ---------- Los seis grupos ----------

    private async Task<VentasDeLosCobros> VentasDelPeriodo(AmbitoDeCalculo ambito, CancellationToken cancelacion)
    {
        var cobros = Exigir(await cobrosAprobados.Aprobados(ambito.Periodo.DesdeElInstante, ambito.Periodo.HastaElInstante, cancelacion).ConfigureAwait(false));
        // Para un encargado los cobros de la red solo sirven para pedir las ventas de su sucursal.
        var ventas = Exigir(await cifrasDeVentas.Ventas([.. cobros.Select(c => new CobroDeUnPedido(c.PedidoId, c.AprobadoEn))], ambito.Sucursal, cancelacion).ConfigureAwait(false));
        if (ventas.PorSucursal.Any(v => v.Unidades < 0 || v.Importe < 0m) || ventas.PorEdicion.Any(v => v.Unidades < 0 || v.Importe < 0m) || ventas.Envio is < 0m)
        {
            throw new GrupoSinCifras();
        }

        return ventas;
    }

    internal async Task<VentasEnPantalla> Ventas(AmbitoDeCalculo ambito, CancellationToken cancelacion)
    {
        var ventas = await VentasDelPeriodo(ambito, cancelacion).ConfigureAwait(false);

        VentaEnPantalla Fila(FilaDeCifras fila, FormatoDeCifras formato, Func<VentaPorSucursal, bool> deLaFila)
        {
            var suyas = ventas.PorSucursal.Where(deLaFila).ToList();
            return new VentaEnPantalla(fila, formato, suyas.Sum(v => v.Unidades), suyas.Sum(v => v.Importe));
        }

        var filas = ambito.Filas(ventas.PorSucursal.Where(v => !v.EsDigital).Select(v => v.CodigoDeSucursal))
            .Select(codigo => Fila(new FilaDeCifras(TipoDeFilaDeCifras.Sucursal, ambito.EnPantalla(codigo)), FormatoDeCifras.Impreso, v => !v.EsDigital && v.CodigoDeSucursal == codigo))
            .ToList();
        IReadOnlyList<TotalPorFormato> porFormato = [];
        decimal? envio = null;
        if (ambito.Sucursal is null)
        {
            filas.Add(Fila(new FilaDeCifras(TipoDeFilaDeCifras.Digitales), FormatoDeCifras.Digital, v => v.EsDigital));
            filas.Add(Fila(new FilaDeCifras(TipoDeFilaDeCifras.SinSucursal), FormatoDeCifras.Impreso, v => !v.EsDigital && v.CodigoDeSucursal is null));
            envio = ventas.Envio ?? 0m;
            porFormato = [.. new[] { FormatoDeCifras.Impreso, FormatoDeCifras.Digital }
                .Select(f => new TotalPorFormato(f, filas.Where(v => v.Formato == f).Sum(v => v.Unidades), filas.Where(v => v.Formato == f).Sum(v => v.Importe)))];
        }

        var unidades = filas.Sum(f => f.Unidades);
        var importe = filas.Sum(f => f.Importe);
        return new VentasEnPantalla(filas, unidades, importe, envio, porFormato, unidades == 0 && importe == 0m && (envio ?? 0m) == 0m);
    }

    internal async Task<PedidosPorEstadoEnPantalla> PedidosPorEstado(AmbitoDeCalculo ambito, CancellationToken cancelacion)
    {
        var estados = Exigir(await cifrasDeVentas.PedidosPorEstado(ambito.Periodo.DesdeElInstante, ambito.Periodo.HastaElInstante, ambito.Sucursal, cancelacion).ConfigureAwait(false));
        if (estados.Any(e => e.Pedidos < 0))
        {
            throw new GrupoSinCifras();
        }

        var filas = Enum.GetValues<EstadoVisibleDelPedido>().Select(estado => new PedidosEnEstadoEnPantalla(estado, estados.Where(e => e.Estado == estado).Sum(e => e.Pedidos))).ToList();
        var total = filas.Sum(f => f.Pedidos);
        return new PedidosPorEstadoEnPantalla(filas, total, total == 0);
    }

    internal async Task<TitulosMasVendidosEnPantalla> Titulos(AmbitoDeCalculo ambito, CancellationToken cancelacion)
    {
        var ventas = await VentasDelPeriodo(ambito, cancelacion).ConfigureAwait(false);
        var obras = new Dictionary<Guid, Guid>();
        foreach (var lote in ventas.PorEdicion.Select(v => v.EdicionId).Distinct().Chunk(EdicionesPorConsulta))
        {
            foreach (var edicion in Exigir(await catalogo.ObtenerEdiciones(lote, cancelacion).ConfigureAwait(false)))
            {
                obras[edicion.EdicionId] = edicion.ObraId;
            }
        }

        // Una edición que el catálogo ya no conoce cuenta por sí sola, con el título copiado en su venta.
        var ranking = RankingDeTitulos.DeLasVentas(ventas.PorEdicion.Select(v =>
            new VentaDeUnaObra(obras.GetValueOrDefault(v.EdicionId, v.EdicionId), v.Titulo, v.Unidades, v.Importe, v.VentaMasReciente)));
        return new TitulosMasVendidosEnPantalla([.. ranking.Select(p => new TituloMasVendidoEnPantalla(p.Puesto, p.Titulo, p.Unidades, p.Importe))], ranking.Count == 0);
    }

    internal async Task<StockEnCifras> Stock(AmbitoDeCalculo ambito, CancellationToken cancelacion)
    {
        // El stock de la red es la suma de todas sus sucursales: sin la lista no se sabe cuáles son.
        IReadOnlyList<string> codigos = ambito.Sucursal is { } una ? [una] : ambito.Red is { } red ? [.. red.Select(s => s.Codigo).Order(StringComparer.Ordinal)] : throw new GrupoSinCifras();
        if (!codigos.All(AutorizadorDeLaGestion.EsUnCodigo))
        {
            throw new GrupoSinCifras();
        }

        using var turnos = new SemaphoreSlim(ConsultasALaVez);

        async Task<ResultadoDelInventario<FuenteConTotales>> Una(string codigo)
        {
            await turnos.WaitAsync(cancelacion).ConfigureAwait(false);
            try
            {
                return await inventario.ConsultarFuente(codigo, cancelacion).ConfigureAwait(false);
            }
            finally
            {
                turnos.Release();
            }
        }

        var respuestas = await Task.WhenAll(codigos.Select(Una)).ConfigureAwait(false);
        // El contacto de notificación se descarta aquí: solo salen las cifras.
        var filas = respuestas.Select((r, i) =>
        {
            var fuente = Exigir(r);
            return new StockDeSucursalEnPantalla(
                new SucursalEnPantalla(codigos[i], ambito.Nombre(codigos[i]) ?? fuente.Nombre), new TotalesDeStock(fuente.Fisico, fuente.Reservado, fuente.Vendible));
        }).ToList();
        return new StockEnCifras(filas, new TotalesDeStock(filas.Sum(f => f.Stock.Fisico), filas.Sum(f => f.Stock.Reservado), filas.Sum(f => f.Stock.Vendible)));
    }

    internal async Task<TrasladosEnCifras> Traslados(AmbitoDeCalculo ambito, CancellationToken cancelacion)
    {
        var resumen = Exigir(await inventario.ConsultarResumenDeTraslados(ambito.Periodo.DesdeElInstante, ambito.Periodo.HastaElInstante, ambito.Sucursal, cancelacion).ConfigureAwait(false));
        var estados = Enum.GetValues<EstadoDeTrasladoDeGestion>();
        var porSucursal = ambito.Filas(resumen.Select(f => f.CodigoDeFuente))
            .SelectMany(codigo => estados.Select(estado =>
            {
                var suyas = resumen.Where(f => f.CodigoDeFuente == codigo && f.Estado == estado).ToList();
                return new TrasladosDeSucursalEnCifras(ambito.EnPantalla(codigo), estado, suyas.Sum(f => f.ComoOrigen), suyas.Sum(f => f.ComoDestino));
            }))
            .ToList();

        // En la red cada traslado se cuenta por su origen; en una sucursal, los de su origen o destino (nunca son el mismo).
        var porEstado = estados.Select(estado => new TrasladosEnEstadoEnPantalla(
            estado, resumen.Where(f => f.Estado == estado).Sum(f => ambito.Sucursal is null ? f.ComoOrigen : f.ComoOrigen + f.ComoDestino))).ToList();
        return new TrasladosEnCifras(porEstado, porSucursal, porEstado.All(e => e.Traslados == 0));
    }

    internal async Task<ReembolsosEnCifras> Reembolsos(AmbitoDeCalculo ambito, CancellationToken cancelacion)
    {
        var completados = Exigir(await reembolsosCompletados.Completados(ambito.Periodo.DesdeElInstante, ambito.Periodo.HastaElInstante, cancelacion).ConfigureAwait(false));
        var lineas = new List<LineaDeUnReembolso>();
        foreach (var lote in completados.Where(r => !r.EsCompensacion).SelectMany(r => r.Lineas).Select(l => l.LineaId).Distinct().Chunk(ICifrasDeVentas.LineasPorLote))
        {
            // Para un encargado Pedidos solo reconoce las líneas de su sucursal: lo demás se descarta.
            lineas.AddRange(Exigir(await cifrasDeVentas.ClasificarLineas(lote, ambito.Sucursal, cancelacion).ConfigureAwait(false))
                .Select(l => new LineaDeUnReembolso(l.LineaId, l.CodigoDeSucursal, l.EsDigital)));
        }

        ReembolsoARepartir[] aRepartir = [.. completados.Select(r => new ReembolsoARepartir(r.EsCompensacion, r.Importe, r.Envio, [.. r.Lineas.Select(l => new ImporteDeLinea(l.LineaId, l.Monto))]))];
        var reparto = ambito.Sucursal is { } pedida ? RepartoDeReembolsos.DeUnaSucursal(pedida, aRepartir, lineas) : RepartoDeReembolsos.DeLaRed(aRepartir, lineas);

        ReembolsosDeUnaFila Fila(FilaDeCifras fila, TipoDeFilaRepartida tipo, string? codigo = null)
        {
            var suya = reparto.Filas.FirstOrDefault(f => f.Tipo == tipo && f.CodigoDeSucursal == codigo);
            return new ReembolsosDeUnaFila(fila, suya?.Reembolsos ?? 0, suya?.Importe ?? 0m);
        }

        var filas = ambito.Filas(reparto.Filas.Select(f => f.CodigoDeSucursal))
            .Select(codigo => Fila(new FilaDeCifras(TipoDeFilaDeCifras.Sucursal, ambito.EnPantalla(codigo)), TipoDeFilaRepartida.Sucursal, codigo))
            .ToList();
        if (ambito.Sucursal is null)
        {
            filas.Add(Fila(new FilaDeCifras(TipoDeFilaDeCifras.Digitales), TipoDeFilaRepartida.Digitales));
            filas.Add(Fila(new FilaDeCifras(TipoDeFilaDeCifras.SinSucursal), TipoDeFilaRepartida.SinSucursal));
            filas.Add(Fila(new FilaDeCifras(TipoDeFilaDeCifras.Envio), TipoDeFilaRepartida.Envio));
            filas.Add(Fila(new FilaDeCifras(TipoDeFilaDeCifras.SinPedido), TipoDeFilaRepartida.SinPedido));
        }

        return new ReembolsosEnCifras(filas, reparto.Reembolsos, reparto.Importe, reparto.FilasPuedenRepetir, reparto.Reembolsos == 0);
    }

    // ---------- La pantalla ----------

    /// <summary>Entre qué sucursales elige la administración central: las de la lista o, sin ella, las que tienen cifras (KPI-21).</summary>
    private static IReadOnlyList<OpcionDeSucursal> Elegibles(AmbitoDeCalculo ambito, BloqueDePantalla<VentasEnPantalla> ventas, BloqueDePantalla<ReembolsosEnCifras> reembolsos)
    {
        if (ambito.Red is { } red)
        {
            return [.. red.Select(s => new OpcionDeSucursal(s.Codigo, s.Nombre))];
        }

        var conCifras = (ventas.Disponible ? ventas.Valor.Filas.Where(f => f.Unidades > 0).Select(f => f.Fila.Sucursal?.Codigo) : [])
            .Concat(reembolsos.Disponible ? reembolsos.Valor.Filas.Where(f => f.Reembolsos > 0).Select(f => f.Fila.Sucursal?.Codigo) : []);
        return [.. conCifras.OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(c => new OpcionDeSucursal(c, c))];
    }

    /// <summary>La administración central pidió una sucursal y falta la lista: nada dice todavía que exista.</summary>
    private static bool SucursalSinConfirmar(AmbitoDeCalculo ambito, bool esAdministracion) => esAdministracion && ambito.Sucursal is not null && ambito.Red is null;

    /// <summary>Lo que confirma una sucursal sin lista: alguna venta, pedido o reembolso suyo (KPI-21).</summary>
    private static bool HayCifras(BloqueDePantalla<VentasEnPantalla> ventas, BloqueDePantalla<PedidosPorEstadoEnPantalla> pedidos, BloqueDePantalla<ReembolsosEnCifras> reembolsos) =>
        (ventas.Disponible && !ventas.Valor.SinMovimiento) || (pedidos.Disponible && !pedidos.Valor.SinMovimiento) || (reembolsos.Disponible && !reembolsos.Valor.SinMovimiento);

    private static IndicadoresEnPantalla SinCifras(IndicadoresEnPantalla p) => p with
    {
        Ventas = BloqueDePantalla<VentasEnPantalla>.NoDisponible(),
        Pedidos = BloqueDePantalla<PedidosPorEstadoEnPantalla>.NoDisponible(),
        Titulos = BloqueDePantalla<TitulosMasVendidosEnPantalla>.NoDisponible(),
        Traslados = BloqueDePantalla<TrasladosEnCifras>.NoDisponible(),
        Reembolsos = BloqueDePantalla<ReembolsosEnCifras>.NoDisponible(),
    };
}
