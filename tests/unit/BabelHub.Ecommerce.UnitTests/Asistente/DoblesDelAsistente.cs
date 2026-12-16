using BabelHub.Ecommerce.Application.Asistente.Interno;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.UnitTests.Asistente;

internal sealed class RelojMovil(DateTimeOffset inicio) : IReloj
{
    public DateTimeOffset Ahora { get; set; } = inicio;

    public DateOnly HoyEnLima => DateOnly.FromDateTime(Ahora.ToOffset(TimeSpan.FromHours(-5)).DateTime);

    public void Avanzar(TimeSpan tiempo) => Ahora += tiempo;
}

internal sealed class ObrasDelCatalogoFalsas : IObrasParaElAsistente
{
    public List<ObraParaElAsistente> Obras { get; } = [];

    public int Lecturas { get; private set; }

    public bool Falla { get; set; }

    public Task<Resultado<IReadOnlyList<ObraParaElAsistente>>> ListarOfrecidas(CancellationToken cancelacion = default)
    {
        Lecturas++;
        return Falla
            ? throw new InvalidOperationException("caído")
            : Task.FromResult(Resultado<IReadOnlyList<ObraParaElAsistente>>.Exito(Obras.ToList()));
    }
}

internal sealed class ConsultaDeCatalogoFalsa : IConsultaDeCatalogo
{
    public Dictionary<Guid, ResumenDeObra> Obras { get; } = [];

    public HashSet<Guid> Caidas { get; } = [];

    public List<Guid> Pedidas { get; } = [];

    public Task<Resultado<ResumenDeObra>> ObtenerObra(Guid obraId, CancellationToken cancelacion = default)
    {
        Pedidas.Add(obraId);
        if (Caidas.Contains(obraId))
        {
            throw new HttpRequestException("caído");
        }

        return Task.FromResult(Obras.TryGetValue(obraId, out var obra)
            ? Resultado<ResumenDeObra>.Exito(obra)
            : Resultado<ResumenDeObra>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoEncontrado, "no-encontrado")));
    }

    public Task<Resultado<ObraAlAzar?>> ObtenerObraAlAzar(CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<Resultado<PaginaDeObras>> BuscarObras(BusquedaDeObras busqueda, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<Resultado<IReadOnlyList<EdicionConsultada>>> ObtenerEdiciones(IReadOnlyCollection<Guid> edicionIds, CancellationToken cancelacion = default) =>
        throw new NotSupportedException();

    public static ResumenDeObra Obra(Guid id, string titulo, params EdicionDeObra[] ediciones) =>
        new(id, titulo, "Julio Verne", "Planeta", "Aventura", new string('a', 64), ediciones, "Una expedición polar.");

    public static EdicionDeObra Impresa(decimal precio, params (string Sucursal, int Unidades)[] stock) =>
        new(Guid.NewGuid(), FormatoDeEdicion.Impresa, "9788437604947", precio, new DisponibilidadDeEdicion(
            Guid.NewGuid(),
            stock.Sum(s => s.Unidades) > 0 ? EstadoDeDisponibilidad.Disponible : EstadoDeDisponibilidad.Agotada,
            stock.Sum(s => s.Unidades),
            stock.Select(s => new DisponibilidadPorFuente(s.Sucursal.ToUpperInvariant()[..3], s.Sucursal, s.Unidades)).ToList(),
            FrescuraDeLaDisponibilidad.Reciente,
            DateTimeOffset.UnixEpoch,
            null));

    public static EdicionDeObra Digital(decimal precio, bool vigente = true) =>
        new(Guid.NewGuid(), FormatoDeEdicion.Digital, "9788437604947", precio, new DisponibilidadDeEdicion(
            Guid.NewGuid(),
            vigente ? EstadoDeDisponibilidad.DisponibleAlInstante : EstadoDeDisponibilidad.NoSeOfrece,
            null,
            [],
            FrescuraDeLaDisponibilidad.Reciente,
            null,
            vigente ? null : MotivoDeNoDisponibleDeEdicion.LicenciaVencida));

    public static EdicionDeObra ImpresaSinConfirmar(decimal precio) =>
        new(Guid.NewGuid(), FormatoDeEdicion.Impresa, "9788437604947", precio, new DisponibilidadDeEdicion(
            Guid.NewGuid(), EstadoDeDisponibilidad.NoSePuedeConfirmar, null, [], FrescuraDeLaDisponibilidad.NoSePuedeConfirmar, null, null));
}

internal sealed class AlertasTecnicasEspia : IPublicadorDeAlertasTecnicas
{
    public List<AlertaTecnica> Publicadas { get; } = [];

    public Task Publicar(AlertaTecnica alerta, CancellationToken cancelacion = default)
    {
        Publicadas.Add(alerta);
        return Task.CompletedTask;
    }
}

internal sealed class AyudaFija : IAyudaDelAsistente
{
    public AyudaPublicada Publicada { get; init; } = new(
        "2026-12-16-abcdef12",
        "ayuda",
        [
            new SeccionDeAyuda("devoluciones", "Devoluciones", "Puedes pedir la devolución de un impreso desde Mis pedidos. Los plazos están en la política de cambios y devoluciones.", "/legal/cambios-y-devoluciones"),
            new SeccionDeAyuda("pagos", "Pagos", "Pagas con tarjeta o Yape en el checkout.", "/carrito"),
            new SeccionDeAyuda("biblioteca", "Biblioteca digital", "Tus libros digitales están en «Mi biblioteca»: abre el libro y pulsa «Descargar».", "/biblioteca"),
        ]);
}

internal sealed class DenegacionesEspia : IDenegacionDeAcceso
{
    public List<DenegacionDeAcceso> Registradas { get; } = [];

    public Task Registrar(DenegacionDeAcceso denegacion, CancellationToken cancelacion = default)
    {
        Registradas.Add(denegacion);
        return Task.CompletedTask;
    }
}

internal sealed class EstadoDeCuentaFalso : IEstadoDeCuenta
{
    public EstadoDeAceptacionDeLosTextos Textos { get; set; } = EstadoDeAceptacionDeLosTextos.AlDia;

    public bool Falla { get; set; }

    public bool Existe { get; set; } = true;

    public Task<EstadoDeCuenta?> Consultar(Guid usuarioId, CancellationToken cancelacion = default) =>
        Falla
            ? throw new InvalidOperationException("caído")
            : Task.FromResult(Existe ? new EstadoDeCuenta(usuarioId, true, Textos, true, false, false) : null);

    public Task<ResultadoDeLaAceptacion> AceptarLosTextos(Guid usuarioId, string versionMostrada, CancellationToken cancelacion = default) =>
        throw new InvalidOperationException("El asistente nunca acepta textos (D17).");
}

/// <summary>El motor de límites de prueba: permite hasta que se le diga, y cuenta lo que se reservó.</summary>
internal sealed class ControlDeLimitesFalso : IControlDeLimites
{
    public List<(ClaveDePolitica Politica, string? Sujeto)> Reservas { get; } = [];

    public ClaveDePolitica? Excedida { get; set; }

    public bool NoDisponible { get; set; }

    public Task<ResultadoDeLimite> Reservar(
        ClaveDePolitica politica,
        string? sujeto = null,
        string? claveDelLlamador = null,
        HuellaDeSujeto? huellaDelLlamador = null,
        ClaveDeIdempotencia? idempotencia = null,
        CancellationToken cancelacion = default)
    {
        Reservas.Add((politica, sujeto));
        if (NoDisponible)
        {
            return Task.FromResult(ResultadoDeLimite.NoDisponible());
        }

        return Task.FromResult(Excedida == politica
            ? ResultadoDeLimite.Excedido(politica.Valor, 42, DateTimeOffset.UnixEpoch)
            : ResultadoDeLimite.PermitidoSinContar());
    }

    public Task Liberar(ReservaDeLimite reserva, CancellationToken cancelacion = default) => Task.CompletedTask;

    public Task Completar(ReservaDeLimite reserva, ResultadoMinimo resultado, CancellationToken cancelacion = default) => Task.CompletedTask;

    public Task Fallar(ReservaDeLimite reserva, CancellationToken cancelacion = default) => Task.CompletedTask;
}

internal sealed class ContadorDeGastoFalso : IContadorDeGastoDelAsistente
{
    public long Total { get; private set; }

    public bool NoMedible { get; set; }

    public List<(ReservaDeGasto Reserva, CostoDeConsulta Real)> Ajustes { get; } = [];

    public DateOnly Dia { get; set; } = new(2026, 12, 16);

    public Task<ResultadoDeLaReservaDeGasto> Reservar(CostoDeConsulta cota, CostoDeConsulta tope, CancellationToken cancelacion)
    {
        if (NoMedible)
        {
            return Task.FromResult(ResultadoDeLaReservaDeGasto.NoMedible);
        }

        if (Total + cota.Microdolares > tope.Microdolares)
        {
            return Task.FromResult(ResultadoDeLaReservaDeGasto.TopeAlcanzado);
        }

        Total += cota.Microdolares;
        return Task.FromResult(ResultadoDeLaReservaDeGasto.Reservada(new ReservaDeGasto(Dia, cota)));
    }

    public Task Ajustar(ReservaDeGasto reserva, CostoDeConsulta real, CancellationToken cancelacion)
    {
        Total += real.Microdolares - reserva.Reservado.Microdolares;
        Ajustes.Add((reserva, real));
        return Task.CompletedTask;
    }

    public void Sumar(long microdolares) => Total += microdolares;
}

/// <summary>Las dependencias externas de prueba: ejecutan la llamada y la validan; un fallo o un plazo se informan como lo haría la plataforma.</summary>
internal sealed class DependenciasDirectas : IDependenciasExternas
{
    public List<(string Dependencia, ClaseDeDependencia Clase)> Llamadas { get; } = [];

    public async Task<RespuestaExterna<T>> Consultar<T>(
        string dependencia,
        ClaseDeDependencia clase,
        Func<CancellationToken, Task<T>> llamada,
        IValidadorDeRespuestaExterna<T> validador,
        CancellationToken cancelacion = default)
    {
        Llamadas.Add((dependencia, clase));
        T respuesta;
        try
        {
            respuesta = await llamada(cancelacion).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancelacion.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return RespuestaExterna<T>.SinRespuesta(MotivoDeSinRespuesta.TiempoAgotado);
        }
        catch (Exception)
        {
            return RespuestaExterna<T>.SinRespuesta(MotivoDeSinRespuesta.Fallo);
        }

        return validador.Validar(respuesta).EsValido
            ? RespuestaExterna<T>.ConRespuesta(respuesta)
            : RespuestaExterna<T>.SinRespuesta(MotivoDeSinRespuesta.RespuestaInvalida);
    }
}

/// <summary>Un proveedor guionizado para las pruebas de la Aplicación (el simulado de la Infraestructura es T11).</summary>
internal sealed class ProveedorGuionizado : IProveedorDeLenguaje
{
    public Func<SolicitudAlModelo, CancellationToken, Task<RespuestaDelModelo>> Responder_ { get; set; } =
        (_, _) => Task.FromResult(new RespuestaDelModelo(new SalidaCrudaDelModelo("sin_datos", "", [], [], null, null), new ConsumoDelModelo(100, 0, 0, 10)));

    public List<SolicitudAlModelo> Solicitudes { get; } = [];

    public Task<RespuestaDelModelo> Responder(SolicitudAlModelo solicitud, CancellationToken cancelacion)
    {
        Solicitudes.Add(solicitud);
        return Responder_(solicitud, cancelacion);
    }

    public void Devolver(string intencion, string texto, Guid[]? obras = null, string[]? secciones = null, string? pantalla = null, string? tituloExterno = null, ConsumoDelModelo? consumo = null) =>
        Responder_ = (_, _) => Task.FromResult(new RespuestaDelModelo(
            new SalidaCrudaDelModelo(intencion, texto, (obras ?? []).Select(o => (string?)o.ToString()).ToList(), (secciones ?? []).Cast<string?>().ToList(), pantalla, tituloExterno),
            consumo ?? new ConsumoDelModelo(1_000, 0, 12_000, 200)));
}
