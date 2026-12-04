namespace BabelHub.Ecommerce.Domain.Pagos;

/// <summary>
/// El estado de un intento de cobro (PAG-07, PAG-17, D23). Activos: <c>Iniciado</c>, <c>PendienteDeConfirmacion</c> y <c>Aprobado</c> (a lo más uno por intención). <c>AprobadoSobrante</c>
/// es un cobro que la pasarela aprobó cuando la intención ya no podía aceptarlo: queda fuera del índice del intento activo y solo se reembolsa.
/// </summary>
public enum EstadoDeIntento
{
    Iniciado,
    PendienteDeConfirmacion,
    Aprobado,
    Rechazado,
    Vencido,
    AprobadoSobrante,

    /// <summary>
    /// Un cobro con importe o moneda divergentes que la pasarela confirma cobrado (PAG-58, D29): no vence, no se reembolsa solo, cuenta como pendiente de la cuenta y solo la
    /// administración central lo cierra. Fuera del índice del intento activo.
    /// </summary>
    PorConciliar,

    /// <summary>Un cobro por conciliar que la administración central cerró (PAG-67), con su motivo de la lista cerrada.</summary>
    CerradoManualmente,
}

/// <summary>Por qué la administración central cerró un cobro por conciliar (lista cerrada, PAG-67): nunca texto libre.</summary>
public enum MotivoDeCierreManual
{
    /// <summary>Se reembolsó por lo que cobró la pasarela.</summary>
    Reembolsado,

    /// <summary>El reembolso ya no es posible (sin saldo o pasados 90 días).</summary>
    ReembolsoImposible,

    /// <summary>Se resolvió con el panel de la pasarela fuera del sistema.</summary>
    ConciliadoConElPanel,
}

/// <summary>Qué pasó al aplicar una aprobación de la pasarela a un intento.</summary>
public enum ResultadoDeAprobacion
{
    /// <summary>El intento activo pasó a <c>Aprobado</c>: se completa la compra.</summary>
    Aprobado,

    /// <summary>El intento ya estaba aprobado (o era sobrante) con el mismo cargo: repetir no cambia nada.</summary>
    YaAprobado,

    /// <summary>El intento ya tenía un cargo aprobado con otra referencia de la pasarela: dos cargos por el mismo intento. No se reembolsa nada solo: se alerta para conciliar (D13).</summary>
    CargoDuplicado,

    /// <summary>Era de un intento rechazado o vencido, o la intención ya no lo acepta: es un cobro sobrante que solo se reembolsa.</summary>
    Sobrante,
}

/// <summary>
/// Un intento de cobro con un medio (PAG-16): su <c>Id</c> es la clave de idempotencia y la referencia opaca que viaja a la pasarela (PAG-30). No guarda token del medio, tarjeta,
/// correo, contacto ni la respuesta cruda de la pasarela. Cada transición es condicional: un resultado tardío no deshace un aprobado ni un rechazado.
/// </summary>
public sealed class IntentoDeCobro
{
    private IntentoDeCobro(Guid id, Guid intencionId, MedioDePago medio, Importe importe, DateTimeOffset ahora)
    {
        Id = id;
        IntencionId = intencionId;
        Medio = medio;
        Importe = importe;
        IniciadoEn = ahora;
        Estado = EstadoDeIntento.Iniciado;
    }

    public Guid Id { get; }

    /// <summary>La referencia opaca que viaja a la pasarela en los metadatos: la misma clave del intento, sin nada del cliente.</summary>
    public Guid ReferenciaOpaca => Id;

    public Guid IntencionId { get; }

    public MedioDePago Medio { get; }

    public EstadoDeIntento Estado { get; private set; }

    /// <summary>El identificador del cargo en la pasarela, cuando se conoce.</summary>
    public string? ReferenciaDePasarela { get; private set; }

    /// <summary>La marca el aviso entrante de la pasarela: la consulta se adelanta (PAG-19).</summary>
    public bool ConsultaInmediata { get; private set; }

    public MotivoDeRechazo? MotivoDeRechazo { get; private set; }

    public Importe Importe { get; }

    public DateTimeOffset IniciadoEn { get; }

    public DateTimeOffset? EnviadoEn { get; private set; }

    public DateTimeOffset? ResueltoEn { get; private set; }

    public int Consultas { get; private set; }

    public DateTimeOffset? UltimaConsultaEn { get; private set; }

    /// <summary>Solo en <c>PorConciliar</c> y <c>CerradoManualmente</c>: la orden que la pasarela cobró (no es secreta, pero no sale en el texto del intento).</summary>
    public string? OrdenDeLaPasarela { get; private set; }

    /// <summary>Lo que realmente cobró la pasarela en un cobro por conciliar: el tope de su reembolso (D29), no el importe del intento.</summary>
    public Importe? ImporteCobrado { get; private set; }

    public string? MonedaCobrada { get; private set; }

    public MotivoDeCierreManual? MotivoDeCierre { get; private set; }

    /// <summary>La cuenta de la administración central que lo cerró.</summary>
    public Guid? CerradoPor { get; private set; }

    public DateTimeOffset? CerradoEn { get; private set; }

    /// <summary><c>Iniciado</c>, <c>PendienteDeConfirmacion</c> o <c>Aprobado</c>: ocupa el índice único del intento activo de la intención.</summary>
    public bool EsActivo => Estado is EstadoDeIntento.Iniciado or EstadoDeIntento.PendienteDeConfirmacion or EstadoDeIntento.Aprobado;

    internal bool EstaSinResolver => Estado is EstadoDeIntento.Iniciado or EstadoDeIntento.PendienteDeConfirmacion;

    public static IntentoDeCobro Iniciar(Guid id, Guid intencionId, MedioDePago medio, Importe importe, DateTimeOffset ahora)
    {
        if (id == Guid.Empty || intencionId == Guid.Empty)
        {
            throw new ArgumentException("El intento necesita su clave y su intención.");
        }

        if (importe.Valor <= 0m)
        {
            throw new ArgumentException("Un intento cobra un importe mayor que cero.", nameof(importe));
        }

        return new IntentoDeCobro(id, intencionId, medio, importe, ahora);
    }

    /// <summary>La reconstruye desde el almacén (la infraestructura): no valida ni cambia nada.</summary>
    public static IntentoDeCobro Rehidratar(
        Guid id,
        Guid intencionId,
        MedioDePago medio,
        Importe importe,
        DateTimeOffset iniciadoEn,
        EstadoDeIntento estado,
        string? referenciaDePasarela,
        bool consultaInmediata,
        MotivoDeRechazo? motivoDeRechazo,
        DateTimeOffset? enviadoEn,
        DateTimeOffset? resueltoEn,
        int consultas,
        DateTimeOffset? ultimaConsultaEn,
        string? ordenDeLaPasarela = null,
        Importe? importeCobrado = null,
        string? monedaCobrada = null,
        MotivoDeCierreManual? motivoDeCierre = null,
        Guid? cerradoPor = null,
        DateTimeOffset? cerradoEn = null) =>
        new(id, intencionId, medio, importe, iniciadoEn)
        {
            Estado = estado,
            ReferenciaDePasarela = referenciaDePasarela,
            ConsultaInmediata = consultaInmediata,
            MotivoDeRechazo = motivoDeRechazo,
            EnviadoEn = enviadoEn,
            ResueltoEn = resueltoEn,
            Consultas = consultas,
            UltimaConsultaEn = ultimaConsultaEn,
            OrdenDeLaPasarela = ordenDeLaPasarela,
            ImporteCobrado = importeCobrado,
            MonedaCobrada = monedaCobrada,
            MotivoDeCierre = motivoDeCierre,
            CerradoPor = cerradoPor,
            CerradoEn = cerradoEn,
        };

    internal IntentoDeCobro Copiar() => (IntentoDeCobro)MemberwiseClone();

    /// <summary>Anota el instante en que se llamó a la pasarela (una sola vez).</summary>
    public void MarcarEnviado(DateTimeOffset ahora) => EnviadoEn ??= ahora;

    /// <summary>Un intento <c>iniciado</c> sin resultado tras 15 segundos lo resuelve la reconciliación: pasa a pendiente, nunca a rechazado por la ausencia del cargo.</summary>
    public bool DebeResolverseSinRespuesta(DateTimeOffset ahora) =>
        Estado == EstadoDeIntento.Iniciado && ahora - IniciadoEn >= PlazosDelPago.EsperaDeReconciliacion;

    /// <summary><c>iniciado → pendiente_de_confirmacion</c>: la pasarela no respondió en 10 segundos o la respuesta fue dudosa. Condicional: no toca un intento ya resuelto.</summary>
    public bool MarcarPendiente(DateTimeOffset ahora)
    {
        if (Estado != EstadoDeIntento.Iniciado)
        {
            return false;
        }

        Estado = EstadoDeIntento.PendienteDeConfirmacion;
        return true;
    }

    /// <summary>La pasarela rechazó el cobro (con un motivo de la lista cerrada). Condicional: no deshace un aprobado ni un vencido.</summary>
    public bool MarcarRechazado(MotivoDeRechazo motivo, DateTimeOffset ahora)
    {
        if (!EstaSinResolver)
        {
            return false;
        }

        Estado = EstadoDeIntento.Rechazado;
        MotivoDeRechazo = motivo;
        ResueltoEn = ahora;
        return true;
    }

    /// <summary>Pasados los 30 minutos desde el inicio de la intención, un pendiente vence. Condicional: no toca uno aprobado o rechazado.</summary>
    public bool Vencer(DateTimeOffset ahora)
    {
        if (!EstaSinResolver)
        {
            return false;
        }

        Estado = EstadoDeIntento.Vencido;
        ResueltoEn = ahora;
        return true;
    }

    /// <summary>Si ya llegó el instante en que un pendiente (o un iniciado que nunca respondió) vence: el límite de 30 minutos de la intención.</summary>
    public bool DebeVencer(DateTimeOffset limitePendienteEn, DateTimeOffset ahora) => EstaSinResolver && ahora >= limitePendienteEn;

    /// <summary>
    /// Aplica una aprobación confirmada de la pasarela. Si el intento está sin resolver y la intención lo acepta, pasa a <c>Aprobado</c>; si está rechazado o vencido, o la intención ya
    /// no lo acepta (cerrada), es un cobro <c>AprobadoSobrante</c>: nunca reabre ni completa la intención (D23). Repetir la aprobación no cambia nada.
    /// </summary>
    internal ResultadoDeAprobacion AplicarAprobacion(string referenciaDePasarela, DateTimeOffset ahora, bool laIntencionLaAcepta)
    {
        if (string.IsNullOrWhiteSpace(referenciaDePasarela))
        {
            throw new ArgumentException("Un cobro aprobado trae la referencia del cargo en la pasarela.", nameof(referenciaDePasarela));
        }

        if (Estado is EstadoDeIntento.Aprobado or EstadoDeIntento.AprobadoSobrante)
        {
            return string.Equals(ReferenciaDePasarela, referenciaDePasarela.Trim(), StringComparison.Ordinal) ? ResultadoDeAprobacion.YaAprobado : ResultadoDeAprobacion.CargoDuplicado;
        }

        ReferenciaDePasarela = referenciaDePasarela.Trim();
        ConsultaInmediata = false;
        if (EstaSinResolver && laIntencionLaAcepta)
        {
            Estado = EstadoDeIntento.Aprobado;
            ResueltoEn = ahora;
            return ResultadoDeAprobacion.Aprobado;
        }

        Estado = EstadoDeIntento.AprobadoSobrante;
        ResueltoEn = ahora;
        return ResultadoDeAprobacion.Sobrante;
    }

    /// <summary>
    /// La pasarela confirma un cobro con importe o moneda divergentes (PAG-58): pasa a <c>PorConciliar</c> con lo que cobró. Condicional: no toca un cobro aprobado,
    /// sobrante, ya por conciliar o cerrado; idempotente.
    /// </summary>
    public bool MarcarPorConciliar(string ordenDeLaPasarela, Importe importeCobrado, string monedaCobrada, DateTimeOffset ahora)
    {
        if (string.IsNullOrWhiteSpace(ordenDeLaPasarela) || string.IsNullOrWhiteSpace(monedaCobrada))
        {
            throw new ArgumentException("Un cobro por conciliar trae la orden y la moneda que cobró la pasarela.");
        }

        if (Estado is not (EstadoDeIntento.Iniciado or EstadoDeIntento.PendienteDeConfirmacion or EstadoDeIntento.Vencido or EstadoDeIntento.Rechazado))
        {
            return false;
        }

        Estado = EstadoDeIntento.PorConciliar;
        OrdenDeLaPasarela = ordenDeLaPasarela.Trim();
        ImporteCobrado = importeCobrado;
        MonedaCobrada = monedaCobrada.Trim();
        ConsultaInmediata = false;
        ResueltoEn = ahora;
        return true;
    }

    /// <summary>La administración central cierra un cobro por conciliar (PAG-67) con un motivo de la lista cerrada. Solo vale desde <c>PorConciliar</c>.</summary>
    public bool CerrarManualmente(MotivoDeCierreManual motivo, Guid actor, DateTimeOffset ahora)
    {
        if (actor == Guid.Empty)
        {
            throw new ArgumentException("El cierre manual lo hace una cuenta de la administración central.", nameof(actor));
        }

        if (Estado != EstadoDeIntento.PorConciliar)
        {
            return false;
        }

        Estado = EstadoDeIntento.CerradoManualmente;
        MotivoDeCierre = motivo;
        CerradoPor = actor;
        CerradoEn = ahora;
        return true;
    }

    /// <summary>Cuánto tiempo después de resolverse un intento rechazado o vencido todavía puede llegar un cobro aprobado que haya que conciliar (D23, R02).</summary>
    public static readonly TimeSpan VentanaDeConciliacion = TimeSpan.FromHours(24);

    /// <summary>Tras vencer, el trabajo sigue consultando cada minuto este tiempo: cubre el cobro que se aprueba entre la última consulta y el límite.</summary>
    public static readonly TimeSpan VentanaDeConsultaTrasVencer = TimeSpan.FromMinutes(15);

    /// <summary>Pasada esa ventana, un intento vencido se consulta cada hora hasta las 24 horas desde su vencimiento (PAG-69, D33).</summary>
    public static readonly TimeSpan IntervaloDeConsultaDeVencidos = TimeSpan.FromHours(1);

    /// <summary>Un intento <c>vencido</c> o <c>rechazado</c> resuelto hace menos de 24 horas: si la pasarela lo aprueba tarde, es un cobro sobrante que se reembolsa (nunca completa la intención).</summary>
    public bool EsConciliable(DateTimeOffset ahora) =>
        Estado is EstadoDeIntento.Vencido or EstadoDeIntento.Rechazado && ResueltoEn is { } resuelto && ahora - resuelto <= VentanaDeConciliacion;

    /// <summary>El aviso de la pasarela adelanta la consulta de un intento sin resolver; en uno resuelto no hace nada.</summary>
    public bool MarcarConsultaInmediata()
    {
        if (!EstaSinResolver)
        {
            return false;
        }

        ConsultaInmediata = true;
        return true;
    }

    /// <summary>El aviso de la pasarela también adelanta la consulta de un intento resuelto que aún es conciliable (un aprobado tardío).</summary>
    public bool MarcarConsultaInmediata(DateTimeOffset ahora)
    {
        if (!EstaSinResolver && !EsConciliable(ahora))
        {
            return false;
        }

        ConsultaInmediata = true;
        return true;
    }

    /// <summary>Se consulta cada minuto un pendiente (o ya, si el aviso la adelantó); un intento <c>iniciado</c> lo resuelve la reconciliación por la misma vía. Uno <c>vencido</c> se sigue consultando 15 minutos y uno resuelto solo cuando el aviso lo adelanta.</summary>
    public bool DebeConsultar(DateTimeOffset ahora)
    {
        if (EsConciliable(ahora))
        {
            if (ConsultaInmediata)
            {
                return true;
            }

            if (Estado != EstadoDeIntento.Vencido || ResueltoEn is not { } vencioEn)
            {
                return false;
            }

            // PAG-69: tras vencer se consulta cada minuto 15 minutos y después cada hora hasta las 24 horas (sin webhooks, es la segunda vía para un pago que la pasarela acredita tarde).
            var intervalo = ahora - vencioEn <= VentanaDeConsultaTrasVencer ? PlazosDelPago.IntervaloDeConsulta : IntervaloDeConsultaDeVencidos;
            return UltimaConsultaEn is null || ahora - UltimaConsultaEn >= intervalo;
        }

        if (!EstaSinResolver)
        {
            return false;
        }

        // Un intento que aún está en vuelo no se consulta antes de los 15 segundos, salvo que el aviso de la pasarela lo adelante.
        if (Estado == EstadoDeIntento.Iniciado && !ConsultaInmediata && !DebeResolverseSinRespuesta(ahora))
        {
            return false;
        }

        return ConsultaInmediata || UltimaConsultaEn is null || ahora - UltimaConsultaEn >= PlazosDelPago.IntervaloDeConsulta;
    }

    public void RegistrarConsulta(DateTimeOffset ahora)
    {
        Consultas++;
        UltimaConsultaEn = ahora;
        ConsultaInmediata = false;
    }

    /// <summary>Sin el motivo, el medio ni la referencia: solo identificador y estado.</summary>
    public override string ToString() => $"IntentoDeCobro {{ Id = {Id}, Estado = {Estado} }}";
}
