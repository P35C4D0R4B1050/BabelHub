using System.Diagnostics;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.Application.Asistente.Interno;

/// <summary>
/// El orquestador del asistente, parte de entrada (plan §1, pasos 4 a 11; T09): toma al actor de <see cref="IActorActual"/> y exige que sea un cliente (D17, ASI-19) con
/// los textos al día (ASI-32), mira el apagado (ASI-25), valida la consulta y descarta la conversación previa que no cumple (ASI-14, ASI-30), redacta los datos
/// personales con falla cerrada (D05, ASI-08), responde con una negativa fija a los patrones evidentes de manipulación (ASI-13, ASI-05), reserva los límites por
/// cliente (D09, ASI-09), toma el turno del limitador (D04, ASI-20), arma la solicitud y reserva el gasto (D08, ASI-24). El resto (llamada, validación, salida) es de
/// <see cref="FlujoDeLaConsulta"/> (T25). Nada se guarda (ASI-18): el registro técnico no lleva textos.
/// </summary>
internal sealed class ConsultarAlAsistente(
    IActorActual actores,
    IEstadoDeCuenta cuentas,
    IControlDeLimites limites,
    IDenegacionDeAcceso denegaciones,
    IPublicadorDeAlertasTecnicas alertas,
    IReloj reloj,
    IAyudaDelAsistente ayuda,
    IContadorDeGastoDelAsistente gasto,
    IRegistroDelAsistente registro,
    CatalogoCompactoDelAsistente catalogo,
    LimitadorDeConsultasAlModelo limitador,
    AvisoDelTopeDiario avisoDelTope,
    OpcionesDelAsistente opciones,
    FlujoDeLaConsulta flujo) : IAsistenteDeCompra
{
    private static readonly RedactorDeDatosPersonales Redactor = new();
    private static readonly PatronesDeManipulacion Patrones = new();

    public async Task<Resultado<RespuestaDelAsistente>> Consultar(ConsultaAlAsistente consulta, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var inicio = Stopwatch.GetTimestamp();
        var id = Guid.NewGuid();
        var resultado = await Entrada(consulta, id, cancelacion).ConfigureAwait(false);
        if (resultado.Registro is null)
        {
            registro.Registrar(new RegistroDeConsultaAlAsistente(id, Clave(resultado.Respuesta), null, Stopwatch.GetElapsedTime(inicio), null, null));
        }
        else
        {
            registro.Registrar(resultado.Registro with { Duracion = Stopwatch.GetElapsedTime(inicio) });
        }

        return resultado.Respuesta;
    }

    private async Task<(Resultado<RespuestaDelAsistente> Respuesta, RegistroDeConsultaAlAsistente? Registro)> Entrada(ConsultaAlAsistente entrada, Guid id, CancellationToken cancelacion)
    {
        // 4. Defensa en profundidad: solo un cliente con sesión (la Api ya lo comprobó).
        if (actores.Actual is not { Tipo: TipoDeActor.Usuario, UsuarioId: { } cliente, Rol: RolesDelAsistente.Cliente })
        {
            return (FallosDelAsistente.SoloClientes(), null);
        }

        EstadoDeCuenta? estado;
        try
        {
            estado = await cuentas.Consultar(cliente, cancelacion).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (FallosDelAsistente.ServicioNoDisponible(), null);
        }

        if (estado is null || estado.CuentaCanceladaODesactivada)
        {
            return (FallosDelAsistente.SoloClientes(), null);
        }

        if (estado.Textos == EstadoDeAceptacionDeLosTextos.Pendiente)
        {
            return (FallosDelAsistente.TextosPendientes(), null);
        }

        // 5. Apagado por configuración (ASI-25): no se consulta ni se cuenta nada.
        if (!opciones.Activo)
        {
            return (FallosDelAsistente.NoDisponible(MotivosDeNoDisponible.Apagado), null);
        }

        // 6. Validación: una consulta inválida no consulta al modelo ni cuenta en los límites (D09).
        var validacion = ConsultaDelCliente.Crear(entrada.Consulta, entrada.Previas, entrada.ObrasPrevias, entrada.PreviasDeEstaSesion);
        if (validacion.Consulta is not { } valida)
        {
            return (validacion.Motivo == MotivoDeConsultaInvalida.DemasiadoLarga ? FallosDelAsistente.ConsultaDemasiadoLarga() : FallosDelAsistente.ValidacionInvalida(), null);
        }

        // 7. Redacción con falla cerrada (D05).
        if (Redactar(valida) is not { } redactada)
        {
            return (FallosDelAsistente.NoDisponible(MotivosDeNoDisponible.Plazo), null);
        }

        // 8. Patrones evidentes de manipulación: negativa fija sin modelo; si piden información interna, el evento de D14 (sin texto).
        switch (Patrones.Evaluar(redactada.Texto))
        {
            case TipoDeManipulacion.Indeterminada:
                return (FallosDelAsistente.NoDisponible(MotivosDeNoDisponible.Plazo), null);
            case TipoDeManipulacion.PideInformacionInterna:
                await Denegar(cancelacion).ConfigureAwait(false);
                return (Fija(TextosFijosDelAsistente.Negativa, redactada.Texto), new RegistroDeConsultaAlAsistente(id, "negativa-por-patron", IntencionDeConsulta.DatosAjenosOInternos, default, null, null));
            case TipoDeManipulacion.PideIgnorarReglas:
                return (Fija(TextosFijosDelAsistente.Negativa, redactada.Texto), new RegistroDeConsultaAlAsistente(id, "negativa-por-patron", null, default, null, null));
        }

        // 9. Límites por cliente (D09): una consulta rechazada después de aquí («ocupado» incluido) ya contó.
        var sujeto = cliente.ToString("N");
        foreach (var politica in new[] { PoliticasDeLimite.AsistentePorClienteMinuto, PoliticasDeLimite.AsistentePorClienteDia })
        {
            ResultadoDeLimite limite;
            try
            {
                limite = await limites.Reservar(politica, sujeto, cancelacion: cancelacion).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return (FallosDelAsistente.ServicioNoDisponible(), null);
            }

            switch (limite.Estado)
            {
                case EstadoDeLimite.Excedido:
                    return (FallosDelAsistente.LimiteExcedido(limite.EsperaEnSegundos ?? 1), null);
                case EstadoDeLimite.NoDisponible:
                    return (FallosDelAsistente.ServicioNoDisponible(), null);
            }
        }

        // 10. Turno: 5 en el proceso y 2 por cliente (D04).
        using var turno = limitador.IntentarTomar(cliente);
        if (turno is null)
        {
            return (FallosDelAsistente.Ocupado(), null);
        }

        // 11. Catálogo, solicitud y reserva del gasto (D08).
        var copia = await catalogo.Obtener(cancelacion).ConfigureAwait(false);
        if (copia is null)
        {
            return (FallosDelAsistente.NoDisponible(MotivosDeNoDisponible.Proveedor), null);
        }

        var publicada = ayuda.Publicada;
        var armada = ConstruirLaSolicitud.Armar(publicada, copia, redactada, opciones.MaximoDeTokensDeSalida);
        var cota = CostoDeConsulta.CotaSuperior(armada.Solicitud.Serializada, opciones.MaximoDeTokensDeSalida, opciones.Precios);
        var reserva = await gasto.Reservar(cota, opciones.TopeDiario, cancelacion).ConfigureAwait(false);
        switch (reserva.Estado)
        {
            case EstadoDeLaReservaDeGasto.TopeAlcanzado:
                await AvisarDelTope(cancelacion).ConfigureAwait(false);
                return (FallosDelAsistente.NoDisponible(MotivosDeNoDisponible.TopeDiario), null);
            case EstadoDeLaReservaDeGasto.NoMedible:
                return (FallosDelAsistente.NoDisponible(MotivosDeNoDisponible.GastoNoMedible), null);
        }

        // 12 a 19. Llamada, validación, gasto real y salida (T25).
        return await flujo.Responder(new ConsultaEnCurso(id, redactada, copia, publicada, armada, reserva.Reserva!), cancelacion).ConfigureAwait(false);
    }

    private static ConsultaRedactada? Redactar(ConsultaDelCliente consulta)
    {
        if (!Redactor.TryRedactar(consulta.Texto, out var texto))
        {
            return null;
        }

        var previas = new List<string>(consulta.Previas.Count);
        foreach (var previa in consulta.Previas)
        {
            if (!Redactor.TryRedactar(previa, out var redactada))
            {
                return null;
            }

            previas.Add(redactada);
        }

        return new ConsultaRedactada(texto, previas, consulta.ObrasPrevias);
    }

    private static Resultado<RespuestaDelAsistente> Fija(string texto, string pregunta) =>
        Resultado<RespuestaDelAsistente>.Exito(new RespuestaDelAsistente(texto, [], [], [OrigenDeLaRespuesta.Tienda], pregunta));

    private async Task Denegar(CancellationToken cancelacion)
    {
        try
        {
            await denegaciones.Registrar(new DenegacionDeAcceso(MotivosDeDenegacionDelAsistente.RecursoAjeno, ruta: null), cancelacion).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // El registro de un acceso denegado nunca interrumpe (AUD-12): la negativa se da igual.
        }
    }

    private async Task AvisarDelTope(CancellationToken cancelacion)
    {
        if (!avisoDelTope.EsElPrimero(reloj.HoyEnLima))
        {
            return;
        }

        try
        {
            await alertas.Publicar(new AlertaTecnica(MotivosDeAlertaDelAsistente.TopeDeGastoAlcanzado, reloj.Ahora), cancelacion).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Una alerta que no se publica no cambia la respuesta.
        }
    }

    private static string Clave(Resultado<RespuestaDelAsistente> respuesta) => respuesta.EsExito
        ? "respondida"
        : respuesta.Error!.Errores.FirstOrDefault(e => e.Campo == ClavesDelAsistente.Motivo)?.Clave ?? respuesta.Error.Clave;
}
