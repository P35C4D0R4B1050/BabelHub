using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Shared.Contratos;
using BabelHub.Shared.Contratos.Inventario;
using BabelHub.Shared.Errores;

namespace BabelHub.Ecommerce.Infrastructure.Plataforma;

/// <summary>
/// <see cref="IClienteDeGestionDelInventario"/> sobre HTTP (<c>web-paneles-de-gestion</c> T13). Usa el mismo cliente con nombre que <see cref="HttpClienteDelInventario"/>, así que comparte plazo, cortacircuitos, credencial y el token de la
/// persona de la sesión: <b>todas</b> son operaciones de usuario y el permiso lo decide el Inventario. Solo se reintentan las lecturas y el ajuste, que lleva clave de idempotencia; ninguna otra escritura, tampoco los <c>PUT</c> (PNL-24).
/// </summary>
/// <remarks>
/// <b>Una falla nunca es una excepción</b>: un corte, un 5xx, un plazo vencido, el cortacircuitos abierto, la falta de sesión o una respuesta que no cumple el contrato o no es lo pedido son
/// <see cref="EstadoDeLlamadaAlInventario.NoDisponible"/> (nunca una cifra inventada: una propiedad que falta no es un cero, PNL-23). Los argumentos que cambiarían la ruta son un error de programación. Nunca se registra el cuerpo,
/// el token ni el texto del error remoto.
/// </remarks>
public sealed class HttpClienteDeGestionDelInventario(IHttpClientFactory fabrica) : IClienteDeGestionDelInventario
{
    private const int MaximoDeEdicionesPorFiltro = 50;
    private const int TamanoMaximoDePagina = 100;
    private const int MaximoDeCamposInvalidos = 20;
    private const int MaximoDePedidosDeUnConteo = 50;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.Strict,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    // Para escribir las solicitudes y leer los problemas, que no se exigen completos: un rechazo sigue siéndolo aunque le falten datos.
    private static readonly JsonSerializerOptions SinExigencias = new(JsonSerializerDefaults.Web);

    private static readonly Dictionary<EstadoDeStockDeGestion, string> EstadosDeStockDelContrato = new()
    {
        [EstadoDeStockDeGestion.SinStock] = EstadosDeStock.SinStock,
        [EstadoDeStockDeGestion.Bajo] = EstadosDeStock.Bajo,
        [EstadoDeStockDeGestion.Normal] = EstadosDeStock.Normal,
    };

    private static readonly Dictionary<EstadoDeTrasladoDeGestion, string> EstadosDeTrasladoDelContrato = new()
    {
        [EstadoDeTrasladoDeGestion.Solicitado] = EstadosDeTraslado.Solicitado,
        [EstadoDeTrasladoDeGestion.Aprobado] = EstadosDeTraslado.Aprobado,
        [EstadoDeTrasladoDeGestion.EnTransito] = EstadosDeTraslado.EnTransito,
        [EstadoDeTrasladoDeGestion.Recibido] = EstadosDeTraslado.Recibido,
        [EstadoDeTrasladoDeGestion.Rechazado] = EstadosDeTraslado.Rechazado,
        [EstadoDeTrasladoDeGestion.Cancelado] = EstadosDeTraslado.Cancelado,
    };

    private static readonly Dictionary<MotivoDeAjusteDeGestion, string> MotivosDelContrato = new()
    {
        [MotivoDeAjusteDeGestion.Merma] = MotivosDeAjuste.Merma,
        [MotivoDeAjusteDeGestion.Danio] = MotivosDeAjuste.Danio,
        [MotivoDeAjusteDeGestion.CorreccionDeConteo] = MotivosDeAjuste.CorreccionDeConteo,
        [MotivoDeAjusteDeGestion.IngresoDeMercaderia] = MotivosDeAjuste.IngresoDeMercaderia,
        [MotivoDeAjusteDeGestion.Devolucion] = MotivosDeAjuste.Devolucion,
    };

    // ---------- Sucursales, existencias y rutas ----------

    public Task<ResultadoDelInventario<IReadOnlyList<FuenteDeGestion>>> ListarFuentes(CancellationToken cancelacion = default) =>
        Leer<IReadOnlyList<FuenteDeGestion>>(
            "/fuentes",
            texto =>
            {
                var fuentes = Deserializar<ListaDeFuentesDto>(texto).Fuentes
                    .Select(f => new FuenteDeGestion(Texto(f.Codigo), Texto(f.Nombre), f.Region, f.EsFuenteDeRecepcion))
                    .ToList();
                Exigir(fuentes.Select(f => f.Codigo).Distinct(StringComparer.OrdinalIgnoreCase).Count() == fuentes.Count);
                return fuentes;
            },
            cancelacion);

    public Task<ResultadoDelInventario<FuenteConTotales>> ConsultarFuente(string codigoDeFuente, CancellationToken cancelacion = default)
    {
        var codigo = EnLaRuta(codigoDeFuente);
        return Leer($"/fuentes/{codigo}", texto => AFuenteConTotales(texto, codigo), cancelacion);
    }

    public Task<ResultadoDelInventario<FuenteConTotales>> RegistrarFuente(FuenteARegistrar fuente, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(fuente);
        var cuerpo = new RegistrarFuenteDto(fuente.Codigo, fuente.Nombre, fuente.Region, fuente.ContactoDeNotificacion);
        return Escribir(HttpMethod.Post, "/fuentes", Serializar(cuerpo), HttpStatusCode.Created, texto => AFuenteConTotales(texto, fuente.Codigo?.Trim()), cancelacion);
    }

    public Task<ResultadoDelInventario<FuenteConTotales>> EditarFuente(string codigoDeFuente, CambiosDeFuente cambios, CancellationToken cancelacion = default)
    {
        var codigo = EnLaRuta(codigoDeFuente);
        ArgumentNullException.ThrowIfNull(cambios);
        var cuerpo = new EditarFuenteDto(cambios.Nombre, cambios.Region, cambios.ContactoDeNotificacion);
        return Escribir(HttpMethod.Put, $"/fuentes/{codigo}", Serializar(cuerpo), HttpStatusCode.OK, texto => AFuenteConTotales(texto, codigo), cancelacion);
    }

    public async Task<ResultadoDelInventario> DesignarFuenteDeRecepcion(string codigoDeFuente, CancellationToken cancelacion = default)
    {
        var codigo = EnLaRuta(codigoDeFuente);
        return await Escribir(HttpMethod.Put, "/fuentes-de-recepcion", Serializar(new DesignarRecepcionDto(codigo)), HttpStatusCode.NoContent, _ => true, cancelacion).ConfigureAwait(false);
    }

    public Task<ResultadoDelInventario<PaginaDeGestion<ExistenciaDeGestion>>> ListarExistencias(string codigoDeFuente, FiltroDeExistenciasDeGestion filtro, CancellationToken cancelacion = default)
    {
        var codigo = EnLaRuta(codigoDeFuente);
        ArgumentNullException.ThrowIfNull(filtro);
        ExigirPaginacion(filtro.Pagina, filtro.Tamano);
        var ediciones = filtro.EdicionIds ?? [];
        if (filtro.EdicionIds is { Count: 0 or > MaximoDeEdicionesPorFiltro } || ediciones.Any(id => id == Guid.Empty))
        {
            throw new ArgumentException($"El filtro por ediciones lleva de 1 a {MaximoDeEdicionesPorFiltro} identificadores.", nameof(filtro));
        }

        var consulta = new List<string>(ediciones.Select(id => $"edicionId={id:D}"));
        if (filtro.Estado is { } estado)
        {
            consulta.Add($"estado={EstadosDeStockDelContrato[estado]}");
        }

        if (filtro.ConFisico)
        {
            consulta.Add("conFisico=true");
        }

        var pedidas = ediciones.ToHashSet();
        return Leer(
            $"/fuentes/{codigo}/existencias{Consulta(consulta, filtro.Pagina, filtro.Tamano)}",
            texto => APagina<ExistenciaDto, ExistenciaDeGestion>(texto, filtro.Pagina, filtro.Tamano, e =>
            {
                Exigir(e.EdicionId != Guid.Empty && (pedidas.Count == 0 || pedidas.Contains(e.EdicionId)));
                Exigir(e is { Fisico: >= 0, Reservado: >= 0, Vendible: >= 0, Vendidas30: not < 0 });
                return new ExistenciaDeGestion(e.EdicionId, e.Fisico, e.Reservado, e.Vendible, DelContrato(EstadosDeStockDelContrato, e.EstadoDeStock), e.Vendidas30);
            }),
            cancelacion);
    }

    public Task<ResultadoDelInventario<UnidadesVendidasDeGestion>> ConsultarUnidadesVendidas(string? codigoDeFuente, CancellationToken cancelacion = default)
    {
        var codigo = codigoDeFuente is null ? null : EnLaRuta(codigoDeFuente);
        return Leer(
            codigo is null ? "/unidades-vendidas" : $"/unidades-vendidas?codigoDeFuente={codigo}",
            texto =>
            {
                var dto = Deserializar<UnidadesVendidasDto>(texto);
                var porFuente = dto.PorFuente.Select(f => new VendidasDeFuente(Texto(f.CodigoDeFuente), f.Unidades)).ToList();
                Exigir(dto is { Dias: > 0, Total: >= 0 } && porFuente.All(f => f.Unidades >= 0 && (codigo is null || Iguales(f.CodigoDeFuente, codigo))));
                Exigir(porFuente.Select(f => f.CodigoDeFuente).Distinct(StringComparer.OrdinalIgnoreCase).Count() == porFuente.Count);
                return new UnidadesVendidasDeGestion(dto.Dias, dto.Total, porFuente);
            },
            cancelacion);
    }

    public Task<ResultadoDelInventario<IReadOnlyList<RutaDeGestion>>> ListarRutas(CancellationToken cancelacion = default) =>
        Leer<IReadOnlyList<RutaDeGestion>>("/rutas", texto => Deserializar<ListaDeRutasDto>(texto).Rutas.Select(ARuta).ToList(), cancelacion);

    public Task<ResultadoDelInventario<RutaDeGestion>> DefinirRuta(string codigoDeOrigen, string codigoDeDestino, int dias, CancellationToken cancelacion = default)
    {
        var origen = EnLaRuta(codigoDeOrigen);
        var destino = EnLaRuta(codigoDeDestino);
        return Escribir(
            HttpMethod.Put,
            $"/rutas/{origen}/{destino}",
            Serializar(new DefinirRutaDto(dias)),
            HttpStatusCode.OK,
            texto =>
            {
                var ruta = ARuta(Deserializar<RutaDto>(texto));
                Exigir(Iguales(ruta.CodigoDeOrigen, origen) && Iguales(ruta.CodigoDeDestino, destino) && ruta.Dias == dias);
                return ruta;
            },
            cancelacion);
    }

    // ---------- Ajustes ----------

    public Task<ResultadoDelInventario<AjusteDeGestion>> RegistrarAjuste(AjusteARegistrar ajuste, string claveDeIdempotencia, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(ajuste);
        if (string.IsNullOrEmpty(claveDeIdempotencia) || !HttpClienteDelInventario.ClaveValida.IsMatch(claveDeIdempotencia))
        {
            throw new ArgumentException("La clave de idempotencia tiene de 16 a 80 caracteres de [A-Za-z0-9_-].", nameof(claveDeIdempotencia));
        }

        var cuerpo = new RegistrarAjusteDto(ajuste.CodigoDeFuente, ajuste.EdicionId, MotivosDelContrato[ajuste.Motivo], ajuste.Cantidad, ajuste.ConteoReal, ajuste.Nota);
        return Pedir(
            HttpMethod.Post,
            "/ajustes",
            Serializar(cuerpo),
            claveDeIdempotencia,
            HttpStatusCode.Created,
            texto =>
            {
                var aplicado = AAjuste(Deserializar<AjusteRegistradoDto>(texto));
                Exigir(aplicado.EdicionId == ajuste.EdicionId && aplicado.Motivo == ajuste.Motivo && Iguales(aplicado.CodigoDeFuente, ajuste.CodigoDeFuente?.Trim()));
                return aplicado;
            },
            cancelacion);
    }

    public Task<ResultadoDelInventario<PaginaDeGestion<AjusteDeGestion>>> ListarAjustes(string codigoDeFuente, MotivoDeAjusteDeGestion? motivo, int pagina, int tamano, CancellationToken cancelacion = default) =>
        Historial(codigoDeFuente, [], motivo, pagina, tamano, cancelacion);

    public Task<ResultadoDelInventario<PaginaDeGestion<AjusteDeGestion>>> ListarAjustesDeEdiciones(
        string codigoDeFuente, IReadOnlyList<Guid> edicionIds, MotivoDeAjusteDeGestion? motivo, int pagina, int tamano, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(edicionIds);
        var ediciones = Ediciones(edicionIds);
        // Sin ediciones sería el historial entero: quien busca y no resuelve ninguna no llama.
        return ediciones.Count == 0 ? throw new ArgumentException("La búsqueda necesita al menos una edición.", nameof(edicionIds)) : Historial(codigoDeFuente, ediciones, motivo, pagina, tamano, cancelacion);
    }

    private Task<ResultadoDelInventario<PaginaDeGestion<AjusteDeGestion>>> Historial(
        string codigoDeFuente, List<Guid> ediciones, MotivoDeAjusteDeGestion? motivo, int pagina, int tamano, CancellationToken cancelacion)
    {
        var codigo = EnLaRuta(codigoDeFuente);
        ExigirPaginacion(pagina, tamano);
        var consulta = new List<string> { $"codigoDeFuente={codigo}" };
        if (motivo is { } filtrado)
        {
            consulta.Add($"motivo={MotivosDelContrato[filtrado]}");
        }

        consulta.AddRange(ediciones.Select(id => $"edicionId={id:D}"));
        return Leer(
            $"/ajustes{Consulta(consulta, pagina, tamano)}",
            texto => APagina<AjusteRegistradoDto, AjusteDeGestion>(texto, pagina, tamano, d =>
            {
                var ajuste = AAjuste(d);
                Exigir(Iguales(ajuste.CodigoDeFuente, codigo) && (motivo is null || ajuste.Motivo == motivo) && (ediciones.Count == 0 || ediciones.Contains(ajuste.EdicionId)));
                return ajuste;
            }),
            cancelacion);
    }

    // ---------- Traslados ----------

    public Task<ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>> ListarTraslados(FiltroDeTrasladosDeGestion filtro, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        ExigirPaginacion(filtro.Pagina, filtro.Tamano);
        var ediciones = Ediciones(filtro.EdicionIds);
        var coincidentes = (filtro.SucursalesCoincidentes ?? []).Select(EnLaRuta).ToList();
        if (coincidentes.Count > MaximoDeSucursalesCoincidentes || filtro.Numero is { Length: > MaximoDeCaracteresDelNumero })
        {
            throw new ArgumentException($"Una búsqueda lleva hasta {MaximoDeSucursalesCoincidentes} sucursales y un número de hasta {MaximoDeCaracteresDelNumero} caracteres.", nameof(filtro));
        }

        var fuente = filtro.CodigoDeFuente is null ? null : EnLaRuta(filtro.CodigoDeFuente);
        var origen = filtro.CodigoDeOrigen is null ? null : EnLaRuta(filtro.CodigoDeOrigen);
        var destino = filtro.CodigoDeDestino is null ? null : EnLaRuta(filtro.CodigoDeDestino);

        var consulta = new List<string>();
        void Agregar(string nombre, string? valor)
        {
            if (valor is not null)
            {
                consulta.Add($"{nombre}={valor}");
            }
        }

        Agregar("estado", filtro.Estado is { } estado ? EstadosDeTrasladoDelContrato[estado] : null);
        Agregar("codigoDeFuente", fuente);
        Agregar("codigoDeOrigen", origen);
        Agregar("codigoDeDestino", destino);
        Agregar("vinculado", filtro.Vinculado is { } vinculado ? (vinculado ? "true" : "false") : null);
        Agregar("demoraMinimaHoras", filtro.DemoraMinimaEnHoras?.ToString(CultureInfo.InvariantCulture));
        Agregar("orden", filtro.MasAntiguosPrimero ? OrdenesDeTraslados.Antiguos : null);
        ediciones.ForEach(id => Agregar("edicionId", id.ToString("D")));
        Agregar("numero", string.IsNullOrEmpty(filtro.Numero) ? null : Uri.EscapeDataString(filtro.Numero));
        coincidentes.ForEach(codigo => Agregar("sucursalCoincidente", codigo));

        // Con una búsqueda, cada fila cumple alguno de los criterios: un Inventario que no los entendiera devolvería la lista entera.
        bool Coincide(TrasladoDeGestion t) =>
            !filtro.TieneBusqueda
            || ediciones.Contains(t.EdicionId)
            || (!string.IsNullOrEmpty(filtro.Numero) && NumeroVisible(t.Numero).StartsWith(filtro.Numero.Trim(), StringComparison.OrdinalIgnoreCase))
            || coincidentes.Exists(c => Iguales(t.CodigoDeOrigen, c) || Iguales(t.CodigoDeDestino, c));

        return Leer(
            $"/traslados{Consulta(consulta, filtro.Pagina, filtro.Tamano)}",
            texto => APagina<TrasladoDto, TrasladoDeGestion>(texto, filtro.Pagina, filtro.Tamano, d =>
            {
                var traslado = ATraslado(d);
                Exigir((filtro.Estado is null || traslado.Estado == filtro.Estado)
                    && (fuente is null || Iguales(traslado.CodigoDeOrigen, fuente) || Iguales(traslado.CodigoDeDestino, fuente))
                    && (origen is null || Iguales(traslado.CodigoDeOrigen, origen))
                    && (destino is null || Iguales(traslado.CodigoDeDestino, destino))
                    && Coincide(traslado));
                return traslado;
            }),
            cancelacion);
    }

    public Task<ResultadoDelInventario<IReadOnlyList<string>>> SugerirNumerosDeTraslado(string numero, CancellationToken cancelacion = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(numero);
        var comienzo = numero.Trim();
        return Leer<IReadOnlyList<string>>(
            $"/traslados/sugerencias?numero={Uri.EscapeDataString(comienzo)}",
            texto =>
            {
                var numeros = Deserializar<SugerenciasDeNumeroDto>(texto).Numeros.Select(Texto).ToList();
                Exigir(numeros.Count <= MaximoDeSugerencias && numeros.All(n => n.StartsWith(comienzo, StringComparison.OrdinalIgnoreCase)));
                return numeros;
            },
            cancelacion);
    }

    public Task<ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>> ConsultarResumenDeTraslados(DateTimeOffset desde, DateTimeOffset hasta, string? codigoDeFuente, CancellationToken cancelacion = default)
    {
        var codigo = codigoDeFuente is null ? null : EnLaRuta(codigoDeFuente);
        // En UTC y con la forma ISO 8601 exacta que el Inventario admite.
        var consulta = $"desde={desde.UtcDateTime.ToString("O", CultureInfo.InvariantCulture)}&hasta={hasta.UtcDateTime.ToString("O", CultureInfo.InvariantCulture)}"
            + (codigo is null ? string.Empty : $"&codigoDeFuente={codigo}");
        return Leer<IReadOnlyList<FilaDeResumenDeTraslados>>(
            $"/traslados/resumen?{consulta}",
            texto =>
            {
                var filas = Deserializar<ResumenDeTrasladosDto>(texto).Filas
                    .Select(f =>
                    {
                        Exigir(f is { ComoOrigen: >= 0, ComoDestino: >= 0 } && (codigo is null || Iguales(f.CodigoDeFuente, codigo)));
                        return new FilaDeResumenDeTraslados(Texto(f.CodigoDeFuente), DelContrato(EstadosDeTrasladoDelContrato, f.Estado), f.ComoOrigen, f.ComoDestino);
                    })
                    .ToList();
                Exigir(filas.Select(f => (f.CodigoDeFuente, f.Estado)).Distinct().Count() == filas.Count);
                return filas;
            },
            cancelacion);
    }

    public Task<ResultadoDelInventario<TrasladoDeGestion>> ConsultarTraslado(Guid trasladoId, CancellationToken cancelacion = default)
    {
        ExigirId(trasladoId);
        return Leer($"/traslados/{trasladoId:D}", texto => ElTraslado(texto, trasladoId), cancelacion);
    }

    public Task<ResultadoDelInventario<IReadOnlyList<OrigenDeTraslado>>> ConsultarOrigenesPosibles(Guid edicionId, string codigoDeDestino, CancellationToken cancelacion = default)
    {
        ExigirId(edicionId);
        var destino = EnLaRuta(codigoDeDestino);
        return Leer<IReadOnlyList<OrigenDeTraslado>>(
            $"/ediciones/{edicionId:D}/origenes-posibles?codigoDeDestino={destino}",
            texto =>
            {
                var origenes = Deserializar<OrigenesPosiblesDto>(texto).Origenes.Select(o => new OrigenDeTraslado(Texto(o.Codigo), Texto(o.Nombre))).ToList();
                Exigir(origenes.All(o => !Iguales(o.Codigo, destino)) && origenes.Select(o => o.Codigo).Distinct(StringComparer.OrdinalIgnoreCase).Count() == origenes.Count);
                return origenes;
            },
            cancelacion);
    }

    public Task<ResultadoDelInventario<TrasladoDeGestion>> SolicitarTraslado(SolicitudDeTraslado solicitud, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var cuerpo = new SolicitarTrasladoDto(solicitud.EdicionId, solicitud.Cantidad, solicitud.CodigoDeOrigen, solicitud.CodigoDeDestino, solicitud.Motivo);
        return Escribir(
            HttpMethod.Post,
            "/traslados",
            Serializar(cuerpo),
            HttpStatusCode.Created,
            texto =>
            {
                var traslado = ATraslado(Deserializar<TrasladoDto>(texto));
                Exigir(traslado.EdicionId == solicitud.EdicionId && traslado.Cantidad == solicitud.Cantidad
                    && Iguales(traslado.CodigoDeOrigen, solicitud.CodigoDeOrigen?.Trim()) && Iguales(traslado.CodigoDeDestino, solicitud.CodigoDeDestino?.Trim()));
                return traslado;
            },
            cancelacion);
    }

    public Task<ResultadoDelInventario<TrasladoDeGestion>> AprobarTraslado(Guid trasladoId, CancellationToken cancelacion = default) =>
        SobreUnTraslado(trasladoId, HttpMethod.Post, "aprobar", cuerpo: null, cancelacion);

    public Task<ResultadoDelInventario<TrasladoDeGestion>> RechazarTraslado(Guid trasladoId, string motivo, CancellationToken cancelacion = default) =>
        SobreUnTraslado(trasladoId, HttpMethod.Post, "rechazar", Serializar(new MotivoDeTrasladoDto(motivo)), cancelacion);

    public Task<ResultadoDelInventario<TrasladoDeGestion>> CancelarTraslado(Guid trasladoId, string motivo, CancellationToken cancelacion = default) =>
        SobreUnTraslado(trasladoId, HttpMethod.Post, "cancelar", Serializar(new MotivoDeTrasladoDto(motivo)), cancelacion);

    public Task<ResultadoDelInventario<TrasladoDeGestion>> DespacharTraslado(Guid trasladoId, CancellationToken cancelacion = default) =>
        SobreUnTraslado(trasladoId, HttpMethod.Post, "despachar", cuerpo: null, cancelacion);

    public Task<ResultadoDelInventario<TrasladoDeGestion>> RecibirTraslado(Guid trasladoId, CancellationToken cancelacion = default) =>
        SobreUnTraslado(trasladoId, HttpMethod.Post, "recibir", cuerpo: null, cancelacion);

    public Task<ResultadoDelInventario<TrasladoDeGestion>> RegistrarGuiaDeTraslado(Guid trasladoId, string guia, CancellationToken cancelacion = default) =>
        SobreUnTraslado(trasladoId, HttpMethod.Put, "guia", Serializar(new RegistrarGuiaDto(guia)), cancelacion);

    private Task<ResultadoDelInventario<TrasladoDeGestion>> SobreUnTraslado(Guid trasladoId, HttpMethod metodo, string accion, string? cuerpo, CancellationToken cancelacion)
    {
        ExigirId(trasladoId);
        return Escribir(metodo, $"/traslados/{trasladoId:D}/{accion}", cuerpo, HttpStatusCode.OK, texto => ElTraslado(texto, trasladoId), cancelacion);
    }

    // ---------- Transporte ----------

    private Task<ResultadoDelInventario<T>> Leer<T>(string ruta, Func<string, T> leer, CancellationToken cancelacion)
        where T : notnull =>
        Pedir(HttpMethod.Get, ruta, cuerpo: null, claveDeIdempotencia: null, HttpStatusCode.OK, leer, cancelacion);

    private Task<ResultadoDelInventario<T>> Escribir<T>(HttpMethod metodo, string ruta, string? cuerpo, HttpStatusCode exito, Func<string, T> leer, CancellationToken cancelacion)
        where T : notnull =>
        Pedir(metodo, ruta, cuerpo, claveDeIdempotencia: null, exito, leer, cancelacion);

    private async Task<ResultadoDelInventario<T>> Pedir<T>(
        HttpMethod metodo, string ruta, string? cuerpo, string? claveDeIdempotencia, HttpStatusCode exito, Func<string, T> leer, CancellationToken cancelacion)
        where T : notnull
    {
        using var solicitud = new HttpRequestMessage(metodo, RutasDeServicio.Inventario + ruta).ConAlcance(AlcanceDeServicio.OperacionDeUsuario);
        if (claveDeIdempotencia is not null)
        {
            solicitud.Headers.TryAddWithoutValidation(CabecerasDeServicio.ClaveDeIdempotencia, claveDeIdempotencia);
            solicitud.ComoIdempotente();
        }
        else if (metodo != HttpMethod.Get)
        {
            solicitud.SinReintentos();
        }

        if (cuerpo is not null)
        {
            solicitud.Content = new StringContent(cuerpo, Encoding.UTF8, "application/json");
        }

        try
        {
            var http = fabrica.CreateClient(HttpClienteDelInventario.NombreDelCliente);
            using var respuesta = await http.SendAsync(solicitud, HttpCompletionOption.ResponseHeadersRead, cancelacion).ConfigureAwait(false);

            if (respuesta.IsSuccessStatusCode)
            {
                if (respuesta.StatusCode != exito)
                {
                    return ResultadoDelInventario<T>.SinRespuesta;
                }

                var texto = exito == HttpStatusCode.NoContent
                    ? string.Empty
                    : await HttpClienteDelInventario.LeerAcotado(respuesta, HttpClienteDelInventario.MaximoDeBytesDeLaRespuesta, cancelacion).ConfigureAwait(false);
                return texto is null ? ResultadoDelInventario<T>.SinRespuesta : ResultadoDelInventario<T>.ConValor(leer(texto));
            }

            return await NoAplicada<T>(respuesta, conClave: claveDeIdempotencia is not null, cancelacion).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancelacion.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Sin sesión, un corte, un plazo vencido, el cortacircuitos abierto o una respuesta que no cumple el contrato: «no disponible», sin el texto del error remoto.
            return ResultadoDelInventario<T>.SinRespuesta;
        }
    }

    private static async Task<ResultadoDelInventario<T>> NoAplicada<T>(HttpResponseMessage respuesta, bool conClave, CancellationToken cancelacion)
        where T : notnull
    {
        switch (respuesta.StatusCode)
        {
            case HttpStatusCode.TooManyRequests:
                var (limitado, delLimite) = await HttpClienteDelInventario.LeerProblema(respuesta, cancelacion).ConfigureAwait(false);
                return ResultadoDelInventario<T>.Limitada(limitado) with { Limite = HttpClienteDelInventario.LeerElLimite(delLimite) };

            case HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity:
                var (codigo, problema) = await HttpClienteDelInventario.LeerProblema(respuesta, cancelacion).ConfigureAwait(false);
                return ResultadoDelInventario<T>.Rechazo((int)respuesta.StatusCode, codigo) with
                {
                    CamposInvalidos = codigo == CodigosDeErrorDelInventario.ValidacionInvalida ? LeerLosCampos(problema) : null,
                    Conteo = codigo == CodigosDeErrorDelInventario.ConteoMenorQueReservas ? LeerElConteo(problema) : null,
                };

            // Solo el ajuste, que se puede reenviar con su clave sin riesgo, distingue el «servicio no disponible» propio del Inventario; en las demás escrituras no se sabe si se aplicó (PNL-18, PNL-24).
            case HttpStatusCode.ServiceUnavailable when conClave:
                var (sinServicio, _) = await HttpClienteDelInventario.LeerProblema(respuesta, cancelacion).ConfigureAwait(false);
                return sinServicio == CodigosDeErrorDelInventario.ServicioNoDisponible
                    ? ResultadoDelInventario<T>.Rechazo((int)respuesta.StatusCode, sinServicio)
                    : ResultadoDelInventario<T>.SinRespuesta;

            default:
                return ResultadoDelInventario<T>.SinRespuesta;
        }
    }

    private static IReadOnlyList<ErrorDeCampo>? LeerLosCampos(string? texto)
    {
        try
        {
            var campos = texto is null ? null : JsonSerializer.Deserialize<ProblemaDto>(texto, SinExigencias)?.Errores;
            return campos is { Count: > 0 and <= MaximoDeCamposInvalidos } && campos.All(c => c is { Campo.Length: > 0 and <= 80, Clave.Length: > 0 and <= 80 })
                ? [.. campos.Select(c => new ErrorDeCampo(c.Campo, c.Clave))]
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Los pedidos de un conteo menor que lo reservado y su total, solo si son coherentes; si no, <see langword="null"/> (la pantalla dice el motivo sin inventar cuántos son).</summary>
    private static RechazoDeConteoDelInventario? LeerElConteo(string? texto)
    {
        try
        {
            var dto = texto is null ? null : JsonSerializer.Deserialize<ProblemaDeConteoDto>(texto, SinExigencias);
            return dto is { PedidosQueReservan.Count: <= MaximoDePedidosDeUnConteo } && dto.PedidosQueReservan.All(id => id != Guid.Empty) && (dto.TotalDePedidos is null || dto.TotalDePedidos >= dto.PedidosQueReservan.Count)
                ? new RechazoDeConteoDelInventario(dto.PedidosQueReservan, dto.TotalDePedidos)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // ---------- Traducción y validación ----------

    private static string Serializar<T>(T cuerpo) => JsonSerializer.Serialize(cuerpo, SinExigencias);

    private static T Deserializar<T>(string texto)
        where T : class => JsonSerializer.Deserialize<T>(texto, Json) ?? throw new JsonException("La respuesta está vacía.");

    private static void Exigir(bool condicion)
    {
        if (!condicion)
        {
            throw new JsonException("La respuesta no cumple el contrato o no es lo pedido.");
        }
    }

    private static string Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? throw new JsonException("Falta un dato del contrato.") : valor;

    private static bool Iguales(string uno, string? otro) => string.Equals(uno, otro, StringComparison.OrdinalIgnoreCase);

    private static TEnum DelContrato<TEnum>(Dictionary<TEnum, string> valores, string texto)
        where TEnum : struct, Enum
    {
        foreach (var (valor, nombre) in valores)
        {
            if (string.Equals(nombre, texto, StringComparison.Ordinal))
            {
                return valor;
            }
        }

        throw new JsonException("Un valor no es de la lista cerrada del contrato.");
    }

    /// <summary>Un código que viaja en la ruta o en la consulta solo puede tener la forma de un código de sucursal; quien llama lo comprueba antes.</summary>
    private static string EnLaRuta(string codigo) =>
        codigo is not null && codigo == codigo.Trim() && IdentificadorDeSucursal.DesdeCodigo(codigo) is not null
            ? codigo
            : throw new ArgumentException("Se necesita un código de sucursal válido.", nameof(codigo));

    private static void ExigirId(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Se necesita un identificador.", nameof(id));
        }
    }

    /// <summary>Los topes de una búsqueda en el contrato v1 (D24) y de sus sugerencias.</summary>
    private const int MaximoDeEdiciones = 50;

    private const int MaximoDeSucursalesCoincidentes = 20;

    private const int MaximoDeCaracteresDelNumero = 100;

    private const int MaximoDeSugerencias = 8;

    private static List<Guid> Ediciones(IReadOnlyList<Guid>? pedidas)
    {
        var ediciones = (pedidas ?? []).Distinct().ToList();
        ediciones.ForEach(ExigirId);
        return ediciones.Count <= MaximoDeEdiciones ? ediciones : throw new ArgumentException($"Una búsqueda lleva hasta {MaximoDeEdiciones} ediciones.", nameof(pedidas));
    }

    /// <summary>La forma con la que el Inventario compara un número («TR-0042»).</summary>
    private static string NumeroVisible(long? numero) => numero is { } n ? "TR-" + n.ToString("0000", CultureInfo.InvariantCulture) : string.Empty;

    private static void ExigirPaginacion(int pagina, int tamano)
    {
        if (pagina < 1 || tamano is < 1 or > TamanoMaximoDePagina)
        {
            throw new ArgumentException($"La página empieza en 1 y su tamaño va de 1 a {TamanoMaximoDePagina}.");
        }
    }

    private static string Consulta(List<string> filtros, int pagina, int tamano) =>
        "?" + string.Join('&', [.. filtros, $"pagina={pagina.ToString(CultureInfo.InvariantCulture)}", $"tamano={tamano.ToString(CultureInfo.InvariantCulture)}"]);

    private static PaginaDeGestion<TModelo> APagina<TDto, TModelo>(string texto, int pagina, int tamano, Func<TDto, TModelo> convertir)
    {
        var dto = Deserializar<PaginaDto<TDto>>(texto);
        Exigir(dto.Pagina == pagina && dto.Total >= 0 && dto.Elementos.Count <= tamano && dto.Elementos.All(e => e is not null));
        return new PaginaDeGestion<TModelo>([.. dto.Elementos.Select(convertir)], pagina, tamano, dto.Total);
    }

    private static FuenteConTotales AFuenteConTotales(string texto, string? codigo)
    {
        var d = Deserializar<FuenteDetalleDto>(texto);
        Exigir(Iguales(Texto(d.Codigo), codigo) && d is { FisicoTotal: >= 0, ReservadoTotal: >= 0, VendibleTotal: >= 0 });
        return new FuenteConTotales(d.Codigo, Texto(d.Nombre), d.Region, d.EsFuenteDeRecepcion, d.FisicoTotal, d.ReservadoTotal, d.VendibleTotal, d.ContactoDeNotificacion);
    }

    private static RutaDeGestion ARuta(RutaDto d)
    {
        Exigir(d.Dias is not <= 0);
        return new RutaDeGestion(Texto(d.CodigoDeOrigen), Texto(d.CodigoDeDestino), d.Dias);
    }

    private static AjusteDeGestion AAjuste(AjusteRegistradoDto d)
    {
        Exigir(d.AjusteId != Guid.Empty && d.EdicionId != Guid.Empty && d is { FisicoAnterior: >= 0, FisicoPosterior: >= 0 });
        return new AjusteDeGestion(d.AjusteId, Texto(d.CodigoDeFuente), d.EdicionId, DelContrato(MotivosDelContrato, d.Motivo), d.UsuarioId, d.Instante, d.FisicoAnterior, d.FisicoPosterior, d.Nota);
    }

    private static TrasladoDeGestion ElTraslado(string texto, Guid trasladoId)
    {
        var traslado = ATraslado(Deserializar<TrasladoDto>(texto));
        Exigir(traslado.TrasladoId == trasladoId);
        return traslado;
    }

    private static TrasladoDeGestion ATraslado(TrasladoDto d)
    {
        Exigir(d.TrasladoId != Guid.Empty && d.EdicionId != Guid.Empty && d is { Cantidad: >= 1, Numero: not < 1 });
        return new TrasladoDeGestion(
            d.TrasladoId, d.Numero, d.EdicionId, d.Cantidad, Texto(d.CodigoDeOrigen), Texto(d.CodigoDeDestino), DelContrato(EstadosDeTrasladoDelContrato, d.Estado),
            d.Motivo, d.MotivoDeCierre, d.PedidoId, d.PedidoAnulado, d.Guia, d.SolicitadoEn, d.FechaEstimadaDeLlegada);
    }
}
