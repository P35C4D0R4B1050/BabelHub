using System.Security.Cryptography;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>
/// <see cref="IAjustesEnPantalla"/> (<c>web-paneles-de-gestion</c> PNL-10 a PNL-13, PNL-18, PNL-28): las reglas de stock son del Inventario; aquí se comprueba el permiso antes de llamar, se decide qué ve cada quien y cuándo cambia la clave del
/// formulario (plan §5).
/// </summary>
internal sealed partial class AjustesDeLaGestion(
    AutorizadorDeLaGestion autorizador, IClienteDeGestionDelInventario inventario, IEdicionesParaLaGestion catalogo, IPedidosParaPanelesDeSucursal pedidos, IClienteDelInventario sucursales) : IAjustesEnPantalla
{
    private const int TamanoDePagina = 20;

    private static readonly string[] Roles = [RolesDeLaGestion.EncargadoDeSucursal, RolesDeLaGestion.AdministradorCentral];

    private static readonly MotivoDeAjusteDeGestion[] MotivosManuales = [MotivoDeAjusteDeGestion.Merma, MotivoDeAjusteDeGestion.Danio, MotivoDeAjusteDeGestion.CorreccionDeConteo];

    [GeneratedRegex("^[A-Za-z0-9_-]{16,80}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex FormaDelEnvio();

    public async Task<Resultado<HistorialDeAjustesEnPantalla>> ConsultarHistorial(ConsultaDeAjustesEnPantalla consulta, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var acceso = await autorizador.ExigirSobreLaSucursal(consulta.CodigoDeSucursal, cancelacion, Roles).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<HistorialDeAjustesEnPantalla>.Fallo(acceso.Error!);
        }

        var quien = acceso.Valor;
        var codigo = consulta.CodigoDeSucursal;
        var lectura = TextoBuscado.Leer(consulta.Texto);
        if (lectura.DemasiadoLargo)
        {
            return Resultado<HistorialDeAjustesEnPantalla>.Fallo(RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoLargo));
        }

        var pagina = Math.Max(consulta.Pagina, 1);
        var criterios = lectura.Texto is { } texto
            ? await BusquedaDeLaGestion.Resolver(texto, CamposDeEdicion.Titulo | CamposDeEdicion.Isbn, catalogo, cancelacion).ConfigureAwait(false)
            : null;
        var busqueda = criterios?.Busqueda ?? EstadoDeLaBusqueda.SinTexto;
        if (criterios is { NadaQuePedir: true })
        {
            // Sin catálogo no hay búsqueda; sin coincidencias no se pregunta al Inventario.
            var bloque = busqueda == EstadoDeLaBusqueda.NoDisponible
                ? BloqueDePantalla<PaginaEnPantalla<FilaDeAjuste>>.NoDisponible()
                : BloqueDePantalla<PaginaEnPantalla<FilaDeAjuste>>.ConValor(new PaginaEnPantalla<FilaDeAjuste>([], 1, TamanoDePagina, 0));
            var nombres = SucursalesDeLaRed.Nombres(await sucursales.ListarSucursales(cancelacion).ConfigureAwait(false));
            return Resultado<HistorialDeAjustesEnPantalla>.Exito(new HistorialDeAjustesEnPantalla(new SucursalEnPantalla(codigo, nombres(codigo)), quien.EsAdministracion, bloque, busqueda));
        }

        var ajustes = criterios?.EdicionIds is { } ediciones
            ? await inventario.ListarAjustesDeEdiciones(codigo, ediciones, consulta.MotivoDelAjuste, pagina, TamanoDePagina, cancelacion).ConfigureAwait(false)
            : await inventario.ListarAjustes(codigo, consulta.MotivoDelAjuste, pagina, TamanoDePagina, cancelacion).ConfigureAwait(false);
        if (RespuestasDeLaGestion.ImpideLaPantalla(ajustes) is { } impedimento)
        {
            return Resultado<HistorialDeAjustesEnPantalla>.Fallo(impedimento);
        }

        var libro = await LibrosDeLaGestion.Describir(catalogo, ajustes.Exitosa ? ajustes.Valor.Elementos.Select(a => a.EdicionId) : [], cancelacion).ConfigureAwait(false);
        var nombre = SucursalesDeLaRed.Nombres(await sucursales.ListarSucursales(cancelacion).ConfigureAwait(false));
        var filas = RespuestasDeLaGestion.ABloque(ajustes, p => new PaginaEnPantalla<FilaDeAjuste>(
            [.. p.Elementos.Select(a => new FilaDeAjuste(
                a.AjusteId, a.Instante, libro(a.EdicionId), a.Motivo, Responsable(a.UsuarioId, quien.UsuarioId), a.FisicoAnterior, a.FisicoPosterior,
                // La nota es solo para la administración central, aunque el Inventario la entregara (PNL-12).
                quien.EsAdministracion ? a.Nota : null))],
            p.Pagina, p.Tamano, p.Total));
        return Resultado<HistorialDeAjustesEnPantalla>.Exito(new HistorialDeAjustesEnPantalla(new SucursalEnPantalla(codigo, nombre(codigo)), quien.EsAdministracion, filas, busqueda));
    }

    public async Task<Resultado<FormularioDeAjusteEnPantalla>> PrepararFormulario(string codigoDeSucursal, Guid edicionId, CancellationToken cancelacion = default)
    {
        var acceso = await autorizador.ExigirSobreLaSucursal(codigoDeSucursal, cancelacion, Roles).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<FormularioDeAjusteEnPantalla>.Fallo(acceso.Error!);
        }

        if (edicionId == Guid.Empty)
        {
            return Resultado<FormularioDeAjusteEnPantalla>.Fallo(AutorizadorDeLaGestion.NoEncontrado());
        }

        var existencias = await inventario.ListarExistencias(codigoDeSucursal, new FiltroDeExistenciasDeGestion([edicionId], Tamano: 1), cancelacion).ConfigureAwait(false);
        if (RespuestasDeLaGestion.ImpideLaPantalla(existencias) is { } impedimento)
        {
            return Resultado<FormularioDeAjusteEnPantalla>.Fallo(impedimento);
        }

        var libro = await LibrosDeLaGestion.Describir(catalogo, [edicionId], cancelacion).ConfigureAwait(false);
        var nombre = SucursalesDeLaRed.Nombres(await sucursales.ListarSucursales(cancelacion).ConfigureAwait(false));
        var existencia = RespuestasDeLaGestion.ABloque(existencias, p => p.Elementos.Count == 0
            ? new ExistenciaEnPantalla(false, new TotalesDeStock(0, 0, 0))
            : new ExistenciaEnPantalla(true, new TotalesDeStock(p.Elementos[0].Fisico, p.Elementos[0].Reservado, p.Elementos[0].Vendible)));
        return Resultado<FormularioDeAjusteEnPantalla>.Exito(new FormularioDeAjusteEnPantalla(
            new SucursalEnPantalla(codigoDeSucursal, nombre(codigoDeSucursal)), libro(edicionId), existencia, MotivosManuales, NuevoEnvio()));
    }

    public async Task<Resultado<ResultadoDeAjusteEnPantalla>> Registrar(RegistrarAjusteEnPantallaEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        var acceso = await autorizador.ExigirSobreLaSucursal(entrada.CodigoDeSucursal, cancelacion, Roles).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<ResultadoDeAjusteEnPantalla>.Fallo(acceso.Error!);
        }

        var esConteo = entrada.MotivoDelAjuste == MotivoDeAjusteDeGestion.CorreccionDeConteo;
        var motivoManual = entrada.MotivoDelAjuste is { } elegido && MotivosManuales.Contains(elegido);
        List<string> faltan = [];
        if (entrada.EdicionId == Guid.Empty)
        {
            faltan.Add("edicion");
        }

        if (!motivoManual)
        {
            faltan.Add("motivo");
        }
        else if (esConteo ? entrada.ConteoReal is null : entrada.Cantidad is null)
        {
            faltan.Add(esConteo ? "conteoReal" : "cantidad");
        }

        if (entrada.Envio is null || !FormaDelEnvio().IsMatch(entrada.Envio))
        {
            faltan.Add("envio");
        }

        if (faltan.Count > 0)
        {
            return Terminado(EscrituraEnPantalla<AjusteAplicado>.Rechazada(RechazosDeLaGestion.Invalido([.. faltan])), entrada.Envio ?? string.Empty);
        }

        // Sin guiones el formulario trae los dos campos: solo sale el que el motivo pide.
        var ajuste = new AjusteARegistrar(
            entrada.CodigoDeSucursal, entrada.EdicionId, entrada.MotivoDelAjuste!.Value,
            esConteo ? null : entrada.Cantidad, esConteo ? entrada.ConteoReal : null, string.IsNullOrWhiteSpace(entrada.Nota) ? null : entrada.Nota);
        var respuesta = await inventario.RegistrarAjuste(ajuste, entrada.Envio!, cancelacion).ConfigureAwait(false);

        if (respuesta.Exitosa)
        {
            return Terminado(EscrituraEnPantalla<AjusteAplicado>.Aplicada(new AjusteAplicado(respuesta.Valor.FisicoAnterior, respuesta.Valor.FisicoPosterior)), entrada.Envio!);
        }

        if (respuesta.Estado == EstadoDeLlamadaAlInventario.NoDisponible)
        {
            return Terminado(EscrituraEnPantalla<AjusteAplicado>.SinConfirmar(), entrada.Envio!);
        }

        // Aquí un «no encontrado» es un rechazo del ajuste (nada se aplicó y lo escrito se conserva); solo la sesión y el permiso impiden la pantalla.
        if (respuesta.EstadoHttp is 401 or 403)
        {
            return Resultado<ResultadoDeAjusteEnPantalla>.Fallo(RespuestasDeLaGestion.ImpideLaPantalla(respuesta)!);
        }

        var rechazo = RechazosDeLaGestion.De(respuesta);
        if (rechazo.Causa == MotivoDeRechazoEnPantalla.ConteoMenorQueReservas && respuesta.Conteo is { } conteo)
        {
            rechazo = rechazo with { Pedidos = await QuienesReservan(entrada.CodigoDeSucursal, conteo, cancelacion).ConfigureAwait(false) };
        }

        return Terminado(EscrituraEnPantalla<AjusteAplicado>.Rechazada(rechazo), NadaSeAplico(respuesta) ? NuevoEnvio() : entrada.Envio!);
    }

    /// <summary>La lista cerrada del plan §5: rechazos de una regla de negocio que garantizan que nada se aplicó (el Inventario comprueba antes la repetición). Solo con ellos cambia la clave.</summary>
    private static bool NadaSeAplico(ResultadoDelInventario respuesta) =>
        respuesta.Estado == EstadoDeLlamadaAlInventario.Rechazada
        && respuesta.Codigo is CodigosDelInventarioEnLaGestion.StockInsuficiente or CodigosDelInventarioEnLaGestion.ConteoMenorQueReservas or CodigosDelInventarioEnLaGestion.SinCambios
            or CodigosDelInventarioEnLaGestion.EdicionNoImpresa or CodigosDelInventarioEnLaGestion.NoEncontrado;

    private static string NuevoEnvio() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    private static ResponsableEnPantalla Responsable(Guid? responsable, Guid quienMira) =>
        responsable is not { } cuenta
            ? new ResponsableEnPantalla(TipoDeResponsable.Anonimizado)
            : cuenta == quienMira ? new ResponsableEnPantalla(TipoDeResponsable.QuienMira) : new ResponsableEnPantalla(TipoDeResponsable.OtraCuenta, cuenta);

    private static Resultado<ResultadoDeAjusteEnPantalla> Terminado(EscrituraEnPantalla<AjusteAplicado> escritura, string envio) =>
        Resultado<ResultadoDeAjusteEnPantalla>.Exito(new ResultadoDeAjusteEnPantalla(escritura, envio));

    /// <summary>Cuántos pedidos reservan y, de los primeros 20, el número de los que quien mira puede ver; si Pedidos no responde, solo cuántos son (PNL-28).</summary>
    private async Task<PedidosQueReservan> QuienesReservan(string codigoDeSucursal, RechazoDeConteoDelInventario conteo, CancellationToken cancelacion)
    {
        var total = conteo.TotalDePedidos ?? conteo.PedidoIds.Count;
        Guid[] primeros = [.. conteo.PedidoIds.Take(IPedidosParaPanelesDeSucursal.MaximoDeNumeros)];
        try
        {
            var numeros = await pedidos.NumerosVisibles(codigoDeSucursal, primeros, cancelacion).ConfigureAwait(false);
            if (numeros.EsExito)
            {
                return new PedidosQueReservan(total, [.. primeros.Select(id => new PedidoQueReserva(numeros.Valor.GetValueOrDefault(id)))]);
            }
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            // Pedidos no responde: se dice solo cuántos son.
        }

        return new PedidosQueReservan(total, []);
    }
}
