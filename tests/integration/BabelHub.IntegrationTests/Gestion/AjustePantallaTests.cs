using System.Net;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>El formulario de ajuste en pantalla (web-paneles-de-gestion T20; AC-PNL-10, AC-PNL-11, AC-PNL-18, AC-PNL-24, AC-PNL-28). Las reglas y la clave de cada resultado son de la Aplicación; aquí se prueba qué se pinta y qué se envía.</summary>
public sealed class AjustePantallaTests
{
    private const string Ruta = "/sucursal/ayacucho/ajustes/nuevo";

    private static readonly LibroEnPantalla Libro = Muestras.Libro("Trilce");

    private static (string, string)[] Formulario(string motivo = "merma", string cantidad = "2", string conteo = "", string nota = "caja mojada", string envio = "envio-original") =>
    [
        ("recurso", "ayacucho"), ("edicion", Libro.EdicionId.ToString("D")), ("motivo", motivo), ("cantidad", cantidad), ("conteo", conteo), ("nota", nota), ("envio", envio),
    ];

    private static PantallasFalsas Pantallas(Func<RegistrarAjusteEnPantallaEntrada, ResultadoDeAjusteEnPantalla>? registrar = null) => new()
    {
        Formulario = (codigo, _) => Resultado<FormularioDeAjusteEnPantalla>.Exito(new FormularioDeAjusteEnPantalla(
            new SucursalEnPantalla(codigo, "Ayacucho"),
            Libro,
            Muestras.Con(new ExistenciaEnPantalla(true, new TotalesDeStock(9, 1, 8))),
            [MotivoDeAjusteDeGestion.Merma, MotivoDeAjusteDeGestion.Danio, MotivoDeAjusteDeGestion.CorreccionDeConteo],
            "envio-nuevo")),
        Registro = e => Resultado<ResultadoDeAjusteEnPantalla>.Exito(registrar?.Invoke(e) ?? new ResultadoDeAjusteEnPantalla(EscrituraEnPantalla<AjusteAplicado>.Aplicada(new AjusteAplicado(9, 7)), e.Envio)),
    };

    private static ResultadoDeAjusteEnPantalla Rechazo(MotivoDeRechazoEnPantalla causa, string envio, int? espera = null, PedidosQueReservan? pedidos = null) =>
        new(EscrituraEnPantalla<AjusteAplicado>.Rechazada(new RechazoEnPantalla(causa, [], espera, pedidos)), envio);

    [Theory]
    [Trait("Criterio", "AC-PNL-10")]
    [InlineData(RolWeb.Encargado, Ruta)]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/sucursales/ayacucho/ajustes/nuevo")]
    public async Task ElFormulario_TraeSuClaveLosMotivosYLaAdvertencia(RolWeb rol, string ruta)
    {
        var pantallas = Pantallas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, $"{ruta}?edicion={Libro.EdicionId:D}");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Contains($"action=\"{ruta}\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"envio\" value=\"envio-nuevo\"", html, StringComparison.Ordinal);
        Assert.Contains("__RequestVerificationToken", html, StringComparison.Ordinal);
        Assert.Contains("value=\"merma\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"correccion-de-conteo\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ingreso-de-mercaderia", html, StringComparison.Ordinal);
        Assert.Contains("No escribas datos de clientes", html, StringComparison.Ordinal);
        Assert.Contains("Trilce", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-10")]
    public async Task UnAjusteAplicado_MuestraElFisicoAnteriorYElNuevo()
    {
        RegistrarAjusteEnPantallaEntrada? recibida = null;
        var pantallas = Pantallas(e =>
        {
            recibida = e;
            return new ResultadoDeAjusteEnPantalla(EscrituraEnPantalla<AjusteAplicado>.Aplicada(new AjusteAplicado(9, 7)), e.Envio);
        });
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, Ruta, Formulario());

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(new RegistrarAjusteEnPantallaEntrada("ayacucho", Libro.EdicionId, MotivoDeAjusteDeGestion.Merma, 2, null, "caja mojada", "envio-original"), recibida);
        Assert.Contains("9 → 7", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/ayacucho/ajustes\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"envio\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-11")]
    [InlineData(MotivoDeRechazoEnPantalla.StockInsuficiente, HttpStatusCode.Conflict, "supera el stock vendible")]
    [InlineData(MotivoDeRechazoEnPantalla.SinCambios, HttpStatusCode.Conflict, "no hay nada que cambiar")]
    [InlineData(MotivoDeRechazoEnPantalla.NoEncontrado, HttpStatusCode.Conflict, "no tiene stock registrado en la sucursal")]
    [InlineData(MotivoDeRechazoEnPantalla.EdicionNoImpresa, HttpStatusCode.Conflict, "libros impresos")]
    [InlineData(MotivoDeRechazoEnPantalla.DatoInvalido, HttpStatusCode.BadRequest, "Revisa los datos")]
    [InlineData(MotivoDeRechazoEnPantalla.LimiteExcedido, HttpStatusCode.TooManyRequests, "límite de ajustes")]
    [InlineData(MotivoDeRechazoEnPantalla.EnvioEnCurso, HttpStatusCode.Conflict, "todavía se está procesando")]
    [InlineData(MotivoDeRechazoEnPantalla.ServicioNoDisponible, HttpStatusCode.ServiceUnavailable, "Servicio no disponible")]
    [InlineData(MotivoDeRechazoEnPantalla.EnvioEnConflicto, HttpStatusCode.Conflict, "ya se envió con otro contenido")]
    public async Task CadaRechazo_MuestraSuMotivoSinPerderLoEscrito_YUsaLaClaveQueDevuelveLaAplicacion(MotivoDeRechazoEnPantalla causa, HttpStatusCode esperado, string texto)
    {
        var pantallas = Pantallas(_ => Rechazo(causa, "envio-devuelto", espera: 60));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, Ruta, Formulario(motivo: "danio", cantidad: "4", nota: "lomo roto"));

        Assert.Equal(esperado, estado);
        Assert.Contains(texto, html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("value=\"4\"", html, StringComparison.Ordinal);
        Assert.Contains("lomo roto", html, StringComparison.Ordinal);
        Assert.Matches("value=\"danio\"[^>]*checked", html);
        Assert.Contains("name=\"envio\" value=\"envio-devuelto\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("envio-nuevo", html, StringComparison.Ordinal);
        if (causa == MotivoDeRechazoEnPantalla.ServicioNoDisponible)
        {
            // El mismo 503 llega si la conexión cae al confirmar: la pantalla no afirma que no se aplicó y remite al historial.
            Assert.DoesNotContain("No se aplicó", html, StringComparison.Ordinal);
            Assert.Contains("href=\"/sucursal/ayacucho/ajustes\"", html, StringComparison.Ordinal);
        }
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-18")]
    [InlineData("dos", "")]
    [InlineData("", "1,5")]
    public async Task UnNumeroMalEscrito_SeDiceSinEnviarYConservaLaClave(string cantidad, string conteo)
    {
        var pantallas = Pantallas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, Ruta, Formulario(cantidad: cantidad, conteo: conteo));

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.DoesNotContain(pantallas.Llamadas, l => l.StartsWith("registrar", StringComparison.Ordinal));
        Assert.Contains("número entero", html, StringComparison.Ordinal);
        Assert.Contains("name=\"envio\" value=\"envio-original\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-28")]
    public async Task ElConteoMenorQueLoReservado_DiceCuantosPedidosSonYSoloLosNumerosVisibles()
    {
        var pedidos = new PedidosQueReservan(22, [new PedidoQueReserva("BH-2026-000123"), new PedidoQueReserva(null)]);
        var pantallas = Pantallas(e => Rechazo(MotivoDeRechazoEnPantalla.ConteoMenorQueReservas, e.Envio, pedidos: pedidos));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, Ruta, Formulario(motivo: "correccion-de-conteo", cantidad: "", conteo: "1"));

        Assert.Contains("22 pedidos", html, StringComparison.Ordinal);
        Assert.Contains("BH-2026-000123", html, StringComparison.Ordinal);
        Assert.Contains("compra en curso u otro pedido", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-28")]
    public async Task SinPedidos_SoloSeDiceCuantosSon()
    {
        var pantallas = Pantallas(e => Rechazo(MotivoDeRechazoEnPantalla.ConteoMenorQueReservas, e.Envio, pedidos: new PedidosQueReservan(3, [])));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, Ruta, Formulario(motivo: "correccion-de-conteo", cantidad: "", conteo: "1"));

        Assert.Contains("3 pedidos", html, StringComparison.Ordinal);
        Assert.DoesNotContain("compra en curso u otro pedido", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-24")]
    public async Task ConLaRespuestaPerdida_NiHechoNiFallido_YDiceDondeComprobarlo()
    {
        var pantallas = Pantallas(e => new ResultadoDeAjusteEnPantalla(EscrituraEnPantalla<AjusteAplicado>.SinConfirmar(), e.Envio));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, Ruta, Formulario());

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("No pudimos confirmar", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/ayacucho/ajustes\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"envio\" value=\"envio-original\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ajuste aplicado", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-18")]
    public async Task QuienPerdioElPermiso_RecibeSinPermisoSinVerElResultado()
    {
        var pantallas = Pantallas();
        pantallas.Registro = _ => Resultado<ResultadoDeAjusteEnPantalla>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Prohibido, "fuera-de-sucursal"));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Enviar(anfitrion, Ruta, Formulario());

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Null(respuesta.Headers.Location);
        Assert.Contains("No tienes acceso", html, StringComparison.Ordinal);
        Assert.DoesNotContain("9 → 7", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnCampoNoDeclaradoOUnaEdicionInvalida_NoLlamanANadie()
    {
        var pantallas = Pantallas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (conCampo, _, _) = await AnfitrionDeGestion.Enviar(anfitrion, Ruta, [.. Formulario(), ("sucursal", "cusco")]);
        var (sinEdicion, _, _) = await AnfitrionDeGestion.Enviar(anfitrion, Ruta, ("motivo", "merma"), ("envio", "x"));
        var (conConsulta, _, _) = await AnfitrionDeGestion.Pedir(anfitrion, Ruta + "?edicion=no-es-un-id");

        Assert.Equal(HttpStatusCode.BadRequest, conCampo);
        Assert.Equal(HttpStatusCode.BadRequest, sinEdicion);
        Assert.Equal(HttpStatusCode.BadRequest, conConsulta);
        Assert.Empty(pantallas.Llamadas);
    }

    [Fact]
    public async Task SinElegirLibro_LlevaAlInventario()
    {
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(Pantallas());

        var (estado, _, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, Ruta);

        Assert.Equal(HttpStatusCode.SeeOther, estado);
        Assert.Equal("/sucursal/ayacucho/inventario", respuesta.Headers.Location!.OriginalString);
    }
}
