using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Domain.Pagos;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.UnitTests.Plataforma;
using BabelHub.Ecommerce.UnitTests.Soporte;
using DomMedioDePago = BabelHub.Ecommerce.Domain.Pagos.MedioDePago;

namespace BabelHub.Ecommerce.UnitTests.Pagos;

/// <summary>El repositorio de pagos en memoria: guarda copias (como una base), respeta el índice único del intento activo y se restaura al revertir la unidad de trabajo.</summary>
internal sealed class RepositorioDePagosEnMemoria : IRepositorioDePagos, IInstantanea
{
    private Dictionary<Guid, IntencionDePago> _intenciones = [];
    private Dictionary<Guid, IntentoDeCobro> _intentos = [];
    private Dictionary<Guid, Compensacion> _compensaciones = [];
    private List<AvisoACarrito> _avisosACarrito = [];
    private List<AvisoDePago> _avisosDePago = [];

    public IReadOnlyCollection<IntencionDePago> Intenciones => _intenciones.Values;

    public IReadOnlyCollection<IntentoDeCobro> Intentos => _intentos.Values;

    /// <summary>Cuántas intenciones se leyeron con <c>FOR UPDATE</c>.</summary>
    public int LecturasConBloqueo { get; private set; }

    public int Operaciones { get; private set; }

    /// <summary>El orden de los bloqueos, compartido con la cuenta del pagador (marca de cancelación y luego intención).</summary>
    public List<string>? Orden { get; set; }

    public bool BloqueoNoDisponible { get; set; }

    public void Sembrar(IntencionDePago intencion) => _intenciones[intencion.Id] = intencion.Copiar();

    public Task<IntencionDePago?> ObtenerIntencion(Guid pedidoId, bool paraActualizar, CancellationToken cancelacion = default)
    {
        Operaciones++;
        if (paraActualizar)
        {
            if (BloqueoNoDisponible)
            {
                throw new TimeoutException("lock_timeout");
            }

            LecturasConBloqueo++;
            Orden?.Add("intencion-con-bloqueo");
        }

        return Task.FromResult(_intenciones.TryGetValue(pedidoId, out var i) ? i.Copiar() : null);
    }

    public Task AgregarIntencion(IntencionDePago intencion, CancellationToken cancelacion = default)
    {
        Operaciones++;
        _intenciones.Add(intencion.Id, intencion.Copiar());
        return Task.CompletedTask;
    }

    /// <summary>Cuántas veces se guardó una intención.</summary>
    public int GuardadosDeIntenciones { get; private set; }

    /// <summary>Hace fallar el guardado de la intención número N (para probar la reversión).</summary>
    public int? GuardarIntencionLanzaEnLaLlamada { get; set; }

    public Task GuardarIntencion(IntencionDePago intencion, CancellationToken cancelacion = default)
    {
        Operaciones++;
        GuardadosDeIntenciones++;
        if (GuardarIntencionLanzaEnLaLlamada == GuardadosDeIntenciones)
        {
            throw new InvalidOperationException("La base no responde.");
        }

        _intenciones[intencion.Id] = intencion.Copiar();
        return Task.CompletedTask;
    }

    public Task<IntentoDeCobro?> ObtenerIntento(Guid intentoId, CancellationToken cancelacion = default)
    {
        Operaciones++;
        return Task.FromResult(_intentos.TryGetValue(intentoId, out var i) ? i.Copiar() : null);
    }

    public Task<IntentoDeCobro?> ObtenerUltimoIntento(Guid intencionId, CancellationToken cancelacion = default)
    {
        Operaciones++;
        return Task.FromResult(_intentos.Values.Where(i => i.IntencionId == intencionId).OrderByDescending(i => i.IniciadoEn).FirstOrDefault() is { } u ? u.Copiar() : null);
    }

    public Task<IntentoDeCobro?> ObtenerIntentoActivo(Guid intencionId, CancellationToken cancelacion = default)
    {
        Operaciones++;
        return Task.FromResult(_intentos.Values.FirstOrDefault(i => i.IntencionId == intencionId && i.EsActivo) is { } a ? a.Copiar() : null);
    }

    public Task<ResultadoDeAgregarIntento> AgregarIntento(IntentoDeCobro intento, CancellationToken cancelacion = default)
    {
        Operaciones++;
        if (_intentos.ContainsKey(intento.Id))
        {
            return Task.FromResult(ResultadoDeAgregarIntento.ClaveRepetida);
        }

        if (_intentos.Values.Any(i => i.IntencionId == intento.IntencionId && i.EsActivo))
        {
            return Task.FromResult(ResultadoDeAgregarIntento.IntentoActivoExistente);
        }

        _intentos[intento.Id] = intento.Copiar();
        return Task.FromResult(ResultadoDeAgregarIntento.Agregado);
    }

    public Task GuardarIntento(IntentoDeCobro intento, CancellationToken cancelacion = default)
    {
        Operaciones++;
        _intentos[intento.Id] = intento.Copiar();
        return Task.CompletedTask;
    }

    public IReadOnlyCollection<Compensacion> Compensaciones => _compensaciones.Values;

    public Task<Compensacion?> ObtenerCompensacion(Guid intentoId, CancellationToken cancelacion = default)
    {
        Operaciones++;
        return Task.FromResult(_compensaciones.TryGetValue(intentoId, out var c) ? c.Copiar() : null);
    }

    public Task<bool> AgregarCompensacion(Compensacion compensacion, CancellationToken cancelacion = default)
    {
        Operaciones++;
        return Task.FromResult(_compensaciones.TryAdd(compensacion.IntentoId, compensacion.Copiar()));
    }

    public Task GuardarCompensacion(Compensacion compensacion, CancellationToken cancelacion = default)
    {
        Operaciones++;
        _compensaciones[compensacion.IntentoId] = compensacion.Copiar();
        return Task.CompletedTask;
    }

    public IReadOnlyCollection<AvisoACarrito> AvisosACarrito => _avisosACarrito;

    public IReadOnlyCollection<AvisoDePago> AvisosDePago => _avisosDePago;

    /// <summary>Hace fallar la inserción de los avisos (para probar que la transición se revierte entera).</summary>
    public bool FallaAlAgregarAvisos { get; set; }

    public Task<bool> AgregarAvisoACarrito(AvisoACarrito aviso, CancellationToken cancelacion = default)
    {
        Operaciones++;
        if (FallaAlAgregarAvisos)
        {
            throw new InvalidOperationException("La base no acepta el aviso.");
        }

        if (_avisosACarrito.Any(a => a.Clave == aviso.Clave))
        {
            return Task.FromResult(false);
        }

        _avisosACarrito.Add(aviso.Copiar());
        return Task.FromResult(true);
    }

    public Task<bool> AgregarAvisoDePago(AvisoDePago aviso, CancellationToken cancelacion = default)
    {
        Operaciones++;
        if (FallaAlAgregarAvisos)
        {
            throw new InvalidOperationException("La base no acepta el aviso.");
        }

        if (_avisosDePago.Any(a => a.Clave == aviso.Clave))
        {
            return Task.FromResult(false);
        }

        _avisosDePago.Add(aviso.Copiar());
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<AvisoACarrito>> ListarAvisosACarritoDeLaIntencion(Guid intencionId, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<AvisoACarrito>>(_avisosACarrito.Where(a => a.IntencionId == intencionId).Select(a => a.Copiar()).ToArray());

    public Task<IReadOnlyList<AvisoDePago>> ListarAvisosDePagoListos(DateTimeOffset ahora, int limite, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<AvisoDePago>>(_avisosDePago.Where(a => a.EstaListo(ahora)).OrderBy(a => a.CreadoEn).Select(a => a.Copiar()).Take(limite).ToArray());

    public Task<IReadOnlyList<AvisoDePago>> ListarAvisosDePagoDeLaIntencion(Guid intencionId, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<AvisoDePago>>(_avisosDePago.Where(a => a.IntencionId == intencionId).Select(a => a.Copiar()).ToArray());

    public Task<IReadOnlyList<Guid>> ListarIntencionesAprobadas(int limite, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(_intenciones.Values.Where(i => i.Estado == EstadoDeIntencion.Aprobada).OrderBy(i => i.AprobadoEn).Select(i => i.Id).Take(limite).ToArray());

    public Task<IReadOnlyList<IntencionDePago>> ListarIntencionesDeLaCuenta(Guid cuentaId, bool paraActualizar, CancellationToken cancelacion = default)
    {
        if (paraActualizar)
        {
            LecturasConBloqueo++;
        }

        return Task.FromResult<IReadOnlyList<IntencionDePago>>(_intenciones.Values.Where(i => i.CuentaId == cuentaId).Select(i => i.Copiar()).ToArray());
    }

    public Task<int> ContarIntencionesEnCursoDeLaCuenta(Guid cuentaId, CancellationToken cancelacion = default) =>
        Task.FromResult(_intenciones.Values.Count(i => i.CuentaId == cuentaId && i.Estado is EstadoDeIntencion.ConCobro or EstadoDeIntencion.Aprobada));

    public Task<IReadOnlyList<Guid>> ListarIntencionesAbiertasVencidas(DateTimeOffset ahora, int limite, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(_intenciones.Values
            .Where(i => i.Estado == EstadoDeIntencion.Abierta && (ahora >= i.VenceEn || (i.TieneImpresos && PlazosDelPago.ReservaExpirada(i.ReservaExpiraEn, ahora))))
            .OrderBy(i => i.VenceEn).Select(i => i.Id).Take(limite).ToArray());

    public Task<IReadOnlyList<Guid>> ListarIntencionesConDatosVencidos(DateTimeOffset ahora, int limite, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(_intenciones.Values.Where(i => i.ContactoVencido(ahora) || i.ComprobanteVencido(ahora)).OrderBy(i => i.CreadaEn).Select(i => i.Id).Take(limite).ToArray());

    public Task<IReadOnlyList<IntencionDePago>> ListarIntencionesCerradasParaDepurar(DateTimeOffset corte, int limite, CancellationToken cancelacion = default)
    {
        LecturasConBloqueo++;
        return Task.FromResult<IReadOnlyList<IntencionDePago>>(_intenciones.Values
            .Where(i => i.CuentaId is not null && i.Estado is EstadoDeIntencion.Completada or EstadoDeIntencion.Compensada or EstadoDeIntencion.CerradaSinCobro && i.CerradaEn <= corte)
            .OrderBy(i => i.CerradaEn).Select(i => i.Copiar()).Take(limite).ToArray());
    }

    public Task<IReadOnlyList<Compensacion>> ListarCompensacionesSinTerminar(int limite, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<Compensacion>>(_compensaciones.Values.Where(c => !c.EstaTerminada).OrderBy(c => c.IniciadaEn).Select(c => c.Copiar()).Take(limite).ToArray());

    public Task<IReadOnlyList<Guid>> ListarIntentosParaConsultar(DateTimeOffset ahora, int limite, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(_intentos.Values.Where(i => i.Estado is EstadoDeIntento.Iniciado or EstadoDeIntento.PendienteDeConfirmacion || i.EsConciliable(ahora)).OrderBy(i => i.IniciadoEn).Select(i => i.Id).Take(limite).ToArray());

    public Task<(IReadOnlyList<IntentoDeCobro> Intentos, int Total)> ListarIntentosPorConciliar(int pagina, int tamano, CancellationToken cancelacion = default)
    {
        Operaciones++;
        var todos = _intentos.Values.Where(i => i.Estado == EstadoDeIntento.PorConciliar).OrderBy(i => i.ResueltoEn).ThenBy(i => i.Id).ToArray();
        return Task.FromResult(((IReadOnlyList<IntentoDeCobro>)todos.Skip((pagina - 1) * tamano).Take(tamano).Select(i => i.Copiar()).ToArray(), todos.Length));
    }

    public Task<IReadOnlyList<Guid>> ListarIntencionesConAvisosACarritoListos(DateTimeOffset ahora, int limite, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(_avisosACarrito.Where(a => a.EstaListo(ahora)).OrderBy(a => a.CreadoEn).Select(a => a.IntencionId).Distinct().Take(limite).ToArray());

    public Task GuardarAvisoACarrito(AvisoACarrito aviso, CancellationToken cancelacion = default)
    {
        Operaciones++;
        var indice = _avisosACarrito.FindIndex(a => a.Id == aviso.Id);
        _avisosACarrito[indice] = aviso.Copiar();
        return Task.CompletedTask;
    }

    public Task GuardarAvisoDePago(AvisoDePago aviso, CancellationToken cancelacion = default)
    {
        Operaciones++;
        var indice = _avisosDePago.FindIndex(a => a.Id == aviso.Id);
        _avisosDePago[indice] = aviso.Copiar();
        return Task.CompletedTask;
    }

    public Task<int> PurgarAvisosAnterioresA(DateTimeOffset corte, int limite, CancellationToken cancelacion = default)
    {
        Operaciones++;
        var viejosDePago = _avisosDePago.Where(a => a.CreadoEn < corte).OrderBy(a => a.CreadoEn).Take(limite).ToList();
        var viejosACarrito = _avisosACarrito.Where(a => a.CreadoEn < corte).OrderBy(a => a.CreadoEn).Take(limite).ToList();
        _avisosDePago.RemoveAll(viejosDePago.Contains);
        _avisosACarrito.RemoveAll(viejosACarrito.Contains);
        return Task.FromResult(viejosDePago.Count + viejosACarrito.Count);
    }

    public object Capturar() => (
        _intenciones.ToDictionary(p => p.Key, p => p.Value.Copiar()),
        _intentos.ToDictionary(p => p.Key, p => p.Value.Copiar()),
        _compensaciones.ToDictionary(p => p.Key, p => p.Value.Copiar()),
        _avisosACarrito.Select(a => a.Copiar()).ToList(),
        _avisosDePago.Select(a => a.Copiar()).ToList());

    public void Restaurar(object instantanea)
    {
        var (intenciones, intentos, compensaciones, avisosACarrito, avisosDePago) = ((Dictionary<Guid, IntencionDePago>, Dictionary<Guid, IntentoDeCobro>, Dictionary<Guid, Compensacion>, List<AvisoACarrito>, List<AvisoDePago>))instantanea;
        _intenciones = intenciones;
        _intentos = intentos;
        _compensaciones = compensaciones;
        _avisosACarrito = avisosACarrito;
        _avisosDePago = avisosDePago;
    }
}

/// <summary>Constructores de lo que Carrito entrega a Pagos para las pruebas del módulo.</summary>
internal static class InstantaneasDeCompraDePrueba
{
    public static readonly Guid Cuenta = IntencionesDePrueba.Cuenta;

    public static readonly Guid Pedido = IntencionesDePrueba.PedidoId;

    /// <summary>Una compra mixta a domicilio: 2 impresos de S/ 50, 1 digital de S/ 25 y envío S/ 15 = S/ 140.</summary>
    public static InstantaneaDeCompra Mixta(string huella = "huella-a", decimal envio = 15m, Guid? cuenta = null, Guid? pedido = null)
    {
        var lineas = new[]
        {
            new LineaDeInstantanea(IntencionesDePrueba.LineaImpresa, Guid.Parse("44444444-4444-4444-4444-444444444441"), false, "La ciudad y los perros", "9780306406157", 2, 50m, 100m, "AYA-01", false, null),
            new LineaDeInstantanea(IntencionesDePrueba.LineaDigital, Guid.Parse("44444444-4444-4444-4444-444444444442"), true, "Rayuela", "9780306406164", 1, 25m, 25m, null, null, null),
        };
        return new InstantaneaDeCompra(
            pedido ?? Pedido,
            cuenta ?? Cuenta,
            TipoDeEntregaDeCompra.Domicilio,
            null,
            "AYA",
            125m,
            envio,
            125m + envio,
            new ContactoDeCompra("Ana Pérez Quispe", "987654321", "Av. Los Olivos 123, Ayacucho", "AYA", "Huamanga", "Ayacucho", "05001"),
            Aceptaciones(),
            lineas,
            huella,
            [new EnvioDeSucursalDeCompra("ayacucho", "Sucursal Ayacucho", envio)]);
    }

    public static InstantaneaDeCompra SoloDigital(string huella = "huella-d", Guid? cuenta = null, Guid? pedido = null) =>
        new(
            pedido ?? Pedido,
            cuenta ?? Cuenta,
            TipoDeEntregaDeCompra.Digital,
            null,
            null,
            25m,
            0m,
            25m,
            null,
            Aceptaciones(),
            [new LineaDeInstantanea(IntencionesDePrueba.LineaDigital, Guid.Parse("44444444-4444-4444-4444-444444444442"), true, "Rayuela", "9780306406164", 1, 25m, 25m, null, null, null)],
            huella);

    private static IReadOnlyList<AceptacionDeCompra> Aceptaciones() =>
    [
        new(TextoLegalDeCompra.Terminos, "2026-11", IntencionesDePrueba.Inicio.AddMinutes(-5)),
        new(TextoLegalDeCompra.Privacidad, "2026-11", IntencionesDePrueba.Inicio.AddMinutes(-5)),
        new(TextoLegalDeCompra.ReembolsoDigital, "2026-11", IntencionesDePrueba.Inicio.AddMinutes(-5)),
    ];
}

/// <summary>Todo lo que necesitan los casos de uso de Pagos, ya cableado.</summary>
internal sealed class EntornoDePagos
{
    public EntornoDePagos(DateTimeOffset? ahora = null)
    {
        Reloj = new RelojFijo(ahora ?? IntencionesDePrueba.Inicio);
        Repositorio = new RepositorioDePagosEnMemoria();
        Reembolsos = new RepositorioDeReembolsosEnMemoria(Repositorio);
        Procesador = new ProcesadorDeEntradasDoble();
        Unidad = new UnidadDeTrabajoReversible(Repositorio, Reembolsos, Procesador);
        Denegaciones = new DenegacionesDelCatalogoEspia();
        Creador = new IntencionesDePagoDeLaAplicacion(Repositorio, Unidad, Reloj, Denegaciones);
        Actor = ActorDePrueba.DeCliente(InstantaneasDeCompraDePrueba.Cuenta);
        Checkout = new CheckoutDeCarritoDoble();
        Firmador = new FirmadorDeClavesDeIntento(new OpcionesDeClavesDeIntento(System.Text.Encoding.UTF8.GetBytes("clave-de-intentos-de-prueba-de-32-bytes-o-mas")));
        Autorizador = new AutorizadorDePagos(Actor, Denegaciones);
        EmitirClave = new EmitirClaveDeIntento(Autorizador, Repositorio, Unidad, Checkout, Firmador, Reloj, OpcionesDelCobro.PorDefecto);
        Orden = [];
        Repositorio.Orden = Orden;
        Cuenta = new CuentaDelPagadorDoble(Unidad, Orden);
        Posesion = new PosesionDeEdicionesDoble();
        Reservas = new ReservasDelPagoDoble(Unidad, Reloj);
        LimitesDeCobro = new LimitesDeCobroDoble();
        Auditoria = new AuditoriaDelCatalogoEspia();
        RegistrarIntento = new RegistrarIntento(Autorizador, Repositorio, Unidad, Cuenta, Posesion, Reservas, Checkout, new LimitadorDeCobros(LimitesDeCobro), Auditoria, Reloj);
        Pasarela = new PasarelaDePagoDoble(Unidad);
        Confirmador = new ConfirmadorDeCompraDoble(Unidad);
        Avisador = new AvisadorACarritoDoble(Unidad);
        Alertas = new AlertasTecnicasEspia();
        Cobrar = CrearIniciarCobro(new OpcionesDelCobro(TimeSpan.FromMilliseconds(300)));
    }

    public List<string> Orden { get; }

    public CuentaDelPagadorDoble Cuenta { get; }

    public PosesionDeEdicionesDoble Posesion { get; }

    public ReservasDelPagoDoble Reservas { get; }

    public LimitesDeCobroDoble LimitesDeCobro { get; }

    public AuditoriaDelCatalogoEspia Auditoria { get; }

    public RegistrarIntento RegistrarIntento { get; }

    public PasarelaDePagoDoble Pasarela { get; }

    public ConfirmadorDeCompraDoble Confirmador { get; }

    public AvisadorACarritoDoble Avisador { get; }

    public AlertasTecnicasEspia Alertas { get; }

    public ICasoDeUso<CobrarEntrada, ResultadoDelCobroDelCliente> Cobrar { get; private set; }

    /// <summary>El orquestador con otras opciones (por ejemplo, la pasarela que exige el correo del titular).</summary>
    public IniciarCobro CrearIniciarCobro(OpcionesDelCobro opciones) =>
        new(Autorizador, Firmador, Repositorio, Unidad, RegistrarIntento, Pasarela, Cuenta, new ExtenderReservaDelPago(Repositorio, Unidad, Cuenta, Reservas), Confirmador, Avisador, Auditoria, Alertas, Reloj, opciones);

    public ActorDePrueba Actor { get; }

    public CheckoutDeCarritoDoble Checkout { get; }

    public FirmadorDeClavesDeIntento Firmador { get; }

    public AutorizadorDePagos Autorizador { get; }

    public ICasoDeUso<EmitirClaveDeIntentoEntrada, ClaveDeIntentoEmitida> EmitirClave { get; }

    public RelojFijo Reloj { get; }

    public RepositorioDePagosEnMemoria Repositorio { get; }

    public RepositorioDeReembolsosEnMemoria Reembolsos { get; }

    public ProcesadorDeEntradasDoble Procesador { get; }

    public UnidadDeTrabajoReversible Unidad { get; }

    public DenegacionesDelCatalogoEspia Denegaciones { get; }

    public ICreadorDeIntencionesDePago Creador { get; }

    /// <summary>La reserva de la compra con impresos: 15 minutos desde el inicio.</summary>
    public DateTimeOffset ReservaExpiraEn => Reloj.Ahora.AddMinutes(15);

    /// <summary>Crea la intención mixta y devuelve el resultado.</summary>
    public async Task<ResultadoDeCrearIntencion> CrearMixta(string huella = "huella-a") =>
        await Creador.Crear(InstantaneasDeCompraDePrueba.Cuenta, InstantaneasDeCompraDePrueba.Mixta(huella), huella, ReservaExpiraEn);
}

internal static class EntornoDePagosExtensiones
{
    /// <summary>Una entrada de registro con una clave nueva (o la dada), para el medio elegido.</summary>
    public static EntradaDeRegistroDeIntento Entrada(this EntornoDePagos e, Guid? intentoId = null, DomMedioDePago medio = DomMedioDePago.Yape, string huella = "huella-a", long total = 14_000) =>
        new(InstantaneasDeCompraDePrueba.Cuenta, InstantaneasDeCompraDePrueba.Pedido, new DatosDeLaClaveDeIntento(intentoId ?? Guid.NewGuid(), InstantaneasDeCompraDePrueba.Pedido, InstantaneasDeCompraDePrueba.Cuenta, huella, total, e.Reloj.Ahora.AddMinutes(30)), medio);

    /// <summary>La intención mixta creada, con el reloj a los 30 segundos del inicio (como cuando el cliente aprieta pagar).</summary>
    public static async Task<EntornoDePagos> ConIntencionLista()
    {
        var e = new EntornoDePagos();
        await e.CrearMixta();
        e.Reloj.Ahora = IntencionesDePrueba.Inicio.AddSeconds(30);
        return e;
    }
}

internal static class EmisionDeClavesDePrueba
{
    /// <summary>Una clave firmada con el total y la huella que el cliente vio antes de que el carrito cambiara en otra pestaña.</summary>
    public static Task<string> EmitirClaveConTotalViejo(this EntornoDePagos e) =>
        Task.FromResult(e.Firmador.Emitir(new DatosDeLaClaveDeIntento(Guid.NewGuid(), InstantaneasDeCompraDePrueba.Pedido, InstantaneasDeCompraDePrueba.Cuenta, "huella-a", 14_000, e.Reloj.Ahora.AddMinutes(30))));
}
