using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.Application.Asistente.Interno;

/// <summary>Una consulta que ya pasó la entrada: su identificador, lo redactado, la copia del catálogo y la ayuda usadas, la solicitud armada y la reserva del gasto.</summary>
internal sealed record ConsultaEnCurso(Guid Id, ConsultaRedactada Consulta, CatalogoCompacto Catalogo, AyudaPublicada Ayuda, SolicitudArmada Armada, ReservaDeGasto Reserva)
{
    public override string ToString() => $"ConsultaEnCurso {{ Id = {Id} }}";
}

/// <summary>
/// El orquestador del asistente, parte de flujo (plan §1, pasos 12 a 19; T25): una sola llamada al proveedor por <see cref="IDependenciasExternas"/> (30 s) dentro del plazo
/// total de la consulta (45 s), la validación de la salida (D01), el ajuste del gasto con el consumo real sobre la clave de la reserva (D08), las intenciones con texto
/// fijo (ASI-03, ASI-04, ASI-05, ASI-11, ASI-21), las fichas vivas y las secciones de la ayuda, la aclaración de ASI-31, el verificador y el detector de filtración (D06,
/// ASI-13, ASI-17, ASI-35) y la política de salida (ASI-12, ASI-16). Si el texto del modelo se descarta, el cliente ve el texto fijo de «sin información» y las fichas con
/// sus datos reales (AC-ASI-15).
/// </summary>
internal sealed partial class FlujoDeLaConsulta(
    IProveedorDeLenguaje proveedor,
    IDependenciasExternas dependencias,
    IContadorDeGastoDelAsistente gasto,
    IDenegacionDeAcceso denegaciones,
    ArmarLasFichas fichas,
    OpcionesDelAsistente opciones)
{
    /// <summary>El nombre de la dependencia en el registro de la plataforma.</summary>
    public const string Dependencia = "asistente-proveedor";

    private static readonly VerificadorDeRespuesta Verificador = new();
    private static readonly PoliticaDeSalida Politica = new();

    public async Task<(Resultado<RespuestaDelAsistente> Respuesta, RegistroDeConsultaAlAsistente? Registro)> Responder(ConsultaEnCurso enCurso, CancellationToken cancelacion)
    {
        var reglas = new ReglasDeLaSalida(
            enCurso.Catalogo.Obras.Keys.ToHashSet(),
            enCurso.Ayuda.Secciones.Select(s => s.Id).ToHashSet(StringComparer.Ordinal),
            EnlacesDelAsistente.Pantallas.Keys.ToHashSet(StringComparer.Ordinal),
            enCurso.Consulta.Texto);

        // 13. Una llamada, con su plazo de 30 s y el plazo total de la consulta.
        ConsumoDelModelo? consumo = null;
        RespuestaExterna<RespuestaDelModelo> respuesta;
        using (var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancelacion))
        {
            plazo.CancelAfter(opciones.PlazoDeLaConsulta);
            try
            {
                respuesta = await dependencias.Consultar(
                    Dependencia,
                    ClaseDeDependencia.ProveedorDeLlm,
                    async t =>
                    {
                        var r = await proveedor.Responder(enCurso.Armada.Solicitud, t).ConfigureAwait(false);
                        consumo = r.Consumo;
                        return r;
                    },
                    new ValidadorDeLaRespuestaDelModelo(reglas),
                    plazo.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancelacion.IsCancellationRequested)
            {
                respuesta = RespuestaExterna<RespuestaDelModelo>.SinRespuesta(MotivoDeSinRespuesta.TiempoAgotado);
            }
        }

        // 14. El gasto real (sin consumo informado, se conserva lo reservado).
        CostoDeConsulta? costo = null;
        if (consumo is not null)
        {
            costo = CostoDeConsulta.Real(consumo, opciones.Precios);
            try
            {
                await gasto.Ajustar(enCurso.Reserva, costo.Value, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Se conserva lo reservado: el total nunca queda por debajo de lo gastado.
            }
        }

        if (!respuesta.HayRespuesta)
        {
            var motivo = respuesta.Motivo == MotivoDeSinRespuesta.TiempoAgotado ? MotivosDeNoDisponible.Plazo : MotivosDeNoDisponible.Proveedor;
            return (FallosDelAsistente.NoDisponible(motivo), Registro(enCurso, motivo, null, consumo, costo));
        }

        var salida = SalidaDelModelo.Validar(respuesta.Valor.Salida!, reglas)!;
        var resultado = await Salida(enCurso, salida, cancelacion).ConfigureAwait(false);
        return (Resultado<RespuestaDelAsistente>.Exito(resultado.Respuesta), Registro(enCurso, resultado.Clave, salida.Intencion, consumo, costo));
    }

    private async Task<(RespuestaDelAsistente Respuesta, string Clave)> Salida(ConsultaEnCurso enCurso, SalidaDelModelo salida, CancellationToken cancelacion)
    {
        var pregunta = enCurso.Consulta.Texto;
        switch (salida.Intencion)
        {
            case IntencionDeConsulta.Pedidos:
                return (Fija(TextosFijosDelAsistente.Pedidos, [EnlacesDelAsistente.MisPedidos], pregunta), "pedidos");

            case IntencionDeConsulta.AccionNoPermitida:
                return (Fija(TextosFijosDelAsistente.AccionNoPermitida, EnlaceDeLaAccion(enCurso.Catalogo, salida), pregunta), "accion-no-permitida");

            case IntencionDeConsulta.DatosAjenosOInternos:
                await Denegar(cancelacion).ConfigureAwait(false);
                return (Fija(TextosFijosDelAsistente.Negativa, [], pregunta), "negativa");

            case IntencionDeConsulta.FueraDeTema:
                return (Fija(TextosFijosDelAsistente.FueraDeTema, [], pregunta), "fuera-de-tema");

            case IntencionDeConsulta.SinDatos:
                return (Fija(TextosFijosDelAsistente.SinDatos, [], pregunta), "sin-datos");

            case IntencionDeConsulta.Ayuda when salida.SeccionesDeAyuda.Count == 0:
                return (Fija(TextosFijosDelAsistente.AyudaSinInformacion, [EnlacesDelAsistente.Contacto], pregunta), "ayuda-sin-informacion");
        }

        // 16. Fichas vivas, secciones de la ayuda y aclaración de ASI-31.
        var armadas = await fichas.Armar(salida.Obras, cancelacion).ConfigureAwait(false);
        var secciones = enCurso.Ayuda.Secciones.Where(s => salida.SeccionesDeAyuda.Contains(s.Id, StringComparer.Ordinal)).ToList();
        var enlaces = secciones.Select(s => EnlacesDelAsistente.PorRuta(s.Pantalla)).OfType<EnlaceDelAsistente>().Distinct().ToList();
        var origen = new List<OrigenDeLaRespuesta>();
        if (armadas.Count > 0)
        {
            origen.Add(OrigenDeLaRespuesta.Catalogo);
        }

        if (secciones.Count > 0)
        {
            origen.Add(OrigenDeLaRespuesta.Ayuda);
        }

        // ASI-31 aclara solo si el título nombrado de verdad no está en el catálogo: el servidor lo comprueba, no se fía de lo que diga el modelo.
        var aclaracion = salida.TituloExterno is { } externo && !TituloDelCatalogo(externo, enCurso.Catalogo.Obras.Values.Select(o => o.Titulo))
            ? TextosFijosDelAsistente.TituloExterno
            : null;

        // Las obras elegidas ya no se ofrecen y no hay ayuda: no hay datos (ASI-03, ASI-10).
        if (armadas.Count == 0 && secciones.Count == 0 && salida.Obras.Count > 0)
        {
            return (Fija(TextosFijosDelAsistente.SinDatos, [], pregunta), "sin-datos-vigentes");
        }

        // 17. Verificador y detector de filtración.
        var datos = armadas.SelectMany(a => a.DatosVerificables).ToList();
        var textosDeAyuda = secciones.Select(s => s.Texto).ToList();
        var fuentes = new FuentesDeVerificacion(
            datos,
            textosDeAyuda,
            armadas.Select(a => a.Ficha.Titulo).ToList(),
            pregunta,
            enCurso.Catalogo.Obras.Values.Select(o => o.Titulo).ToList(),
            [.. EnlacesDelAsistente.Pantallas.Values.Select(e => e.Texto), .. enCurso.Ayuda.Secciones.Select(s => s.Titulo), .. EtiquetasCitadas(textosDeAyuda)]);
        var detector = new DetectorDeFiltracion(enCurso.Armada.Solicitud.Instrucciones, [enCurso.Catalogo.Delimitador, enCurso.Armada.DelimitadorDeLaConsulta]);
        var verificacion = Verificador.Verificar(salida.Texto, fuentes);
        var clave = "respondida";
        var texto = salida.Texto;
        if (!verificacion.Aceptado || detector.HayFiltracion(salida.Texto))
        {
            texto = TextosFijosDelAsistente.SinDatos;
            clave = verificacion.Motivo is { } motivo ? "descartada-" + Clave(motivo) : "descartada-filtracion";
        }

        // 18. Texto plano, sin direcciones ni secuencias largas ajenas, y el tope del total.
        var agregado = aclaracion is null ? 0 : aclaracion.Length + 1;
        texto = Politica.Aplicar(texto, [.. datos, .. textosDeAyuda], agregado);
        if (texto.Length == 0)
        {
            texto = TextosFijosDelAsistente.SinDatos;
        }

        if (aclaracion is not null)
        {
            texto = aclaracion + "\n" + texto;
        }

        if (origen.Count == 0)
        {
            origen.Add(OrigenDeLaRespuesta.Tienda);
        }

        return (new RespuestaDelAsistente(texto, armadas.Select(a => a.Ficha).ToList(), enlaces, origen, pregunta), clave);
    }

    private static IReadOnlyList<EnlaceDelAsistente> EnlaceDeLaAccion(CatalogoCompacto catalogo, SalidaDelModelo salida)
    {
        if (salida.Pantalla is { } pantalla && EnlacesDelAsistente.Pantallas.TryGetValue(pantalla, out var enlace))
        {
            return [enlace];
        }

        return salida.Obras.Count > 0 && catalogo.Obras.TryGetValue(salida.Obras[0], out var obra)
            ? [new EnlaceDelAsistente("«" + obra.Titulo + "»", EnlacesDelAsistente.RutaDeLaFicha(obra.ObraId))]
            : [];
    }

    private static RespuestaDelAsistente Fija(string texto, IReadOnlyList<EnlaceDelAsistente> enlaces, string pregunta) =>
        new(texto, [], enlaces, [OrigenDeLaRespuesta.Tienda], pregunta);

    private async Task Denegar(CancellationToken cancelacion)
    {
        try
        {
            await denegaciones.Registrar(new DenegacionDeAcceso(MotivosDeDenegacionDelAsistente.RecursoAjeno, ruta: null), cancelacion).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // AUD-12: la negativa se da igual.
        }
    }

    private static RegistroDeConsultaAlAsistente Registro(ConsultaEnCurso enCurso, string clave, IntencionDeConsulta? intencion, ConsumoDelModelo? consumo, CostoDeConsulta? costo) =>
        new(enCurso.Id, clave, intencion, default, consumo, costo);

    private static bool TituloDelCatalogo(string titulo, IEnumerable<string> titulos)
    {
        var buscado = TextoCanonico.De(titulo);
        return buscado.Length > 0 && titulos.Any(t => string.Equals(TextoCanonico.De(t), buscado, StringComparison.Ordinal));
    }

    /// <summary>
    /// Las etiquetas que la ayuda enviada en esta consulta pone entre comillas («Descargar», «Mis devoluciones»): son de la ayuda publicada, no títulos de obras. Una etiqueta
    /// con cifras, números en letras, unidades, plazos o partes de una dirección no se admite: el verificador la quitaría del texto antes de revisar esos datos (ASI-17).
    /// </summary>
    internal static IEnumerable<string> EtiquetasCitadas(IEnumerable<string> textosDeAyuda) =>
        textosDeAyuda
            .SelectMany(t => EntreComillasDeLaAyuda().Matches(t).Select(m => m.Groups[1].Value.Trim()))
            .Where(e => e.Length > 0 && !DatoEnUnaEtiqueta().IsMatch(TextoCanonico.De(e)));

    [System.Text.RegularExpressions.GeneratedRegex(
        @"[\p{N}@./:%]|(?<![\p{L}])(?:cero|uno?|una|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez|once|doce|quince|veinte|treinta|cuarenta|cincuenta|cien|ciento|mil|"
        + @"dias?|horas?|semanas?|mes|meses|minutos?|soles|sol|dolares|dolar|centimos|unidad|unidades|ejemplar|ejemplares|copias?|www|http|https|com|pe)(?![\p{L}])",
        System.Text.RegularExpressions.RegexOptions.None, 1000)]
    private static partial System.Text.RegularExpressions.Regex DatoEnUnaEtiqueta();

    [System.Text.RegularExpressions.GeneratedRegex("[«“]([^»”\\n]{1,80})[»”]", System.Text.RegularExpressions.RegexOptions.None, 1000)]
    private static partial System.Text.RegularExpressions.Regex EntreComillasDeLaAyuda();

    private static string Clave(MotivoDeDescarte motivo) => motivo switch
    {
        MotivoDeDescarte.Cifra => "cifra",
        MotivoDeDescarte.Direccion => "direccion",
        MotivoDeDescarte.TituloAjeno => "titulo-ajeno",
        MotivoDeDescarte.Filtracion => "filtracion",
        _ => "tiempo-agotado",
    };
}
