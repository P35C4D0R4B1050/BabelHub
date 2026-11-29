using System.Net;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>Sucursales, fuente de recepción y rutas en pantalla (web-paneles-de-gestion T24; AC-PNL-20 a AC-PNL-24, AC-PNL-29).</summary>
public sealed class SucursalesYRutasPantallaTests
{
    private const string Lista = "/administracion/sucursales";
    private const string Contacto = "+51999000111";

    private static readonly IReadOnlyList<OpcionDeSucursal> Red = [new("lima", "Lima"), new("cusco", "Cusco"), new("ayacucho", "Ayacucho")];

    private static FilaDeSucursal Fila(string codigo, string? encargado, bool recepcion = false, int fisico = 10) => new(
        codigo, "Sucursal " + codigo, "Región " + codigo, recepcion,
        Muestras.Con(new EncargadoEnPantalla(encargado)), Muestras.Con(new TotalesDeStock(fisico, 2, fisico - 2)), Muestras.Con(4));

    private static Task<AnfitrionDeGestionIniciado> Iniciar(PantallasFalsas pantallas) => AnfitrionDeGestionIniciado.Como(pantallas, RolWeb.AdministradorCentral);

    private sealed class AnfitrionDeGestionIniciado(BabelHub.IntegrationTests.Web.AnfitrionWeb anfitrion) : IAsyncDisposable
    {
        public BabelHub.IntegrationTests.Web.AnfitrionWeb Anfitrion { get; } = anfitrion;

        public static async Task<AnfitrionDeGestionIniciado> Como(PantallasFalsas pantallas, RolWeb rol) => new(await AnfitrionDeGestion.Iniciar(pantallas, rol));

        public ValueTask DisposeAsync() => Anfitrion.DisposeAsync();
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-20")]
    public async Task LasSucursales_MuestranSusDatosElTotalDeLaRedYElEnlaceASuInventario()
    {
        var filas = Enumerable.Range(1, 19).Select(i => Fila("s" + i, "Encargada " + i)).Append(Fila("lima", null, recepcion: true)).ToList();
        var pantallas = new PantallasFalsas
        {
            Sucursales = () => Resultado<ListadoDeSucursales>.Exito(new ListadoDeSucursales(
                Muestras.Con<IReadOnlyList<FilaDeSucursal>>(filas), new TotalDeLaRed(Muestras.Con(new TotalesDeStock(200, 40, 160)), Muestras.Con(80)))),
        };
        await using var gestion = await Iniciar(pantallas);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(gestion.Anfitrion, Lista);
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        foreach (var dato in new[] { "Sucursal s19", "Región s19", "Encargada 19", "sin encargado", "Fuente de recepción", "Total de la red", ">200<", ">160<", ">80<" })
        {
            Assert.Contains(dato, principal, StringComparison.Ordinal);
        }

        Assert.Contains($"href=\"{Lista}/lima/inventario\"", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{Lista}/editar?sucursal=lima\"", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{Lista}/nueva\"", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{Lista}/recepcion\"", principal, StringComparison.Ordinal);
    }

    // ---------- Los buscadores (web-busqueda-en-listas T20) ----------

    private static PantallasFalsas ConSucursales(params FilaDeSucursal[] filas) => new()
    {
        Sucursales = () => Resultado<ListadoDeSucursales>.Exito(new ListadoDeSucursales(
            Muestras.Con<IReadOnlyList<FilaDeSucursal>>(filas), new TotalDeLaRed(Muestras.Con(new TotalesDeStock(200, 40, 160)), Muestras.Con(80)))),
    };

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-26")]
    public async Task LasSucursales_SeBuscanPorNombreYConservanElTotalDeLaRed()
    {
        var pantallas = ConSucursales(Fila("cusco", "Ana"));
        await using var gestion = await Iniciar(pantallas);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(gestion.Anfitrion, Lista + "?q=+cus+");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal("cus", pantallas.TextoDeSucursales);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=sucursales\"", principal, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">1 sucursal</p>", principal, StringComparison.Ordinal);
        Assert.Contains(">200<", principal, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-06")]
    public async Task SinSucursalesQueCoincidan_SeDiceSinCoincidencias()
    {
        await using var gestion = await Iniciar(ConSucursales());

        var (_, html, _) = await AnfitrionDeGestion.Pedir(gestion.Anfitrion, Lista + "?q=zzz");

        Assert.Contains("Sin coincidencias", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Registra la primera sucursal", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    public async Task LasRutas_SeBuscanPorSucursalYSeFiltranPorOrigenYDestino()
    {
        var pantallas = ConRutas(new FilaDeRuta(new SucursalEnPantalla("cusco", "Cusco"), Muestras.Ayacucho, 2));
        await using var gestion = await Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Pedir(gestion.Anfitrion, "/administracion/rutas?q=cus&origen=cusco&destino=ayacucho");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(("cus", "cusco", "ayacucho"), (pantallas.UltimaBusquedaDeRutas!.Texto, pantallas.UltimaBusquedaDeRutas.Origen, pantallas.UltimaBusquedaDeRutas.Destino));
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=rutas\"", principal, StringComparison.Ordinal);
        Assert.Contains("2 aplicados", principal, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">1 ruta</p>", principal, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [Trait("Criterio", "AC-BUS-17")]
    [InlineData(CategoriaDeError.Validacion, "origen", HttpStatusCode.BadRequest)]
    [InlineData(CategoriaDeError.Validacion, "texto", HttpStatusCode.BadRequest)]
    [InlineData(CategoriaDeError.NoDisponible, null, HttpStatusCode.ServiceUnavailable)]
    public async Task UnaBusquedaDeRutasQueNoSeHace_NoMuestraLaListaNiRepiteElValor(CategoriaDeError categoria, string? campo, HttpStatusCode esperado)
    {
        var error = new ErrorDeAplicacion(categoria, "validacion-fallida", campo is null ? [] : [new ErrorDeCampo(campo, campo == "texto" ? ConstructorDeValidacion.DemasiadoLargo : ConstructorDeValidacion.FormatoInvalido)]);
        var pantallas = new PantallasFalsas { Rutas = () => Resultado<ListadoDeRutas>.Fallo(error) };
        await using var gestion = await Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Pedir(gestion.Anfitrion, "/administracion/rutas?q=valor-rechazado");

        Assert.Equal(esperado, estado);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
        Assert.Equal(["buscar-rutas"], pantallas.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConPartesCaidas_NoHayCerosNiSinEncargado()
    {
        var fila = Fila("cusco", null) with
        {
            Encargado = BloqueDePantalla<EncargadoEnPantalla>.NoDisponible(),
            Totales = BloqueDePantalla<TotalesDeStock>.Limitado(15),
        };
        var pantallas = new PantallasFalsas
        {
            Sucursales = () => Resultado<ListadoDeSucursales>.Exito(new ListadoDeSucursales(
                Muestras.Con<IReadOnlyList<FilaDeSucursal>>([fila]), new TotalDeLaRed(BloqueDePantalla<TotalesDeStock>.NoDisponible(), Muestras.Con(4)))),
        };
        await using var gestion = await Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(gestion.Anfitrion, Lista);
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.DoesNotContain("sin encargado", principal, StringComparison.Ordinal);
        Assert.Contains("No disponible", principal, StringComparison.Ordinal);
        Assert.Contains("Vuelve en 15 segundos", principal, StringComparison.Ordinal);
        Assert.DoesNotContain(">0<", principal, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-21")]
    public async Task RegistrarEditarYDesignar_RedirigenALaListaQueLoDice()
    {
        var pantallas = new PantallasFalsas { Guardado = _ => Resultado<EscrituraEnPantalla<SucursalGuardada>>.Exito(EscrituraEnPantalla<SucursalGuardada>.Aplicada(new SucursalGuardada("piura"))) };
        await using var gestion = await Iniciar(pantallas);

        var (registro, _, aRegistro) = await AnfitrionDeGestion.Enviar(gestion.Anfitrion, Lista + "/nueva", ("identificador", "piura"), ("nombre", "Piura"), ("region", "Piura"), ("contacto", Contacto));
        Assert.Equal(new RegistrarSucursalEnPantallaEntrada("piura", "Piura", "Piura", Contacto), pantallas.UltimoGuardado);
        var (edicion, _, aEdicion) = await AnfitrionDeGestion.Enviar(gestion.Anfitrion, Lista + "/editar", ("recurso", "piura"), ("nombre", "Piura Centro"), ("region", "Piura"), ("contacto", ""));
        Assert.Equal(new EditarSucursalEnPantallaEntrada("piura", "Piura Centro", "Piura", null), pantallas.UltimoGuardado);
        var (designacion, _, aDesignacion) = await AnfitrionDeGestion.Enviar(gestion.Anfitrion, Lista + "/recepcion", ("recurso", "piura"));

        Assert.All(new[] { registro, edicion, designacion }, e => Assert.Equal(HttpStatusCode.SeeOther, e));
        Assert.Equal($"{Lista}?hecho=registrar&sucursal=piura", aRegistro.Headers.Location!.OriginalString);
        Assert.Equal($"{Lista}?hecho=editar&sucursal=piura", aEdicion.Headers.Location!.OriginalString);
        Assert.Equal($"{Lista}?hecho=recepcion&sucursal=piura", aDesignacion.Headers.Location!.OriginalString);
        Assert.DoesNotContain(Contacto, aRegistro.Headers.Location.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-21")]
    public async Task ElContactoSoloAparece_EnElFormularioDeEdicion_YLaRecepcionMarcaLaActual()
    {
        var pantallas = new PantallasFalsas
        {
            ParaEditar = codigo => Resultado<BloqueDePantalla<SucursalParaEditar>>.Exito(Muestras.Con(new SucursalParaEditar(codigo, "Cusco", "Cusco", Contacto))),
            Recepcion = () => Resultado<BloqueDePantalla<RecepcionEnPantalla>>.Exito(Muestras.Con(new RecepcionEnPantalla(Red, "lima"))),
        };
        await using var gestion = await Iniciar(pantallas);

        var (_, editar, _) = await AnfitrionDeGestion.Pedir(gestion.Anfitrion, Lista + "/editar?sucursal=cusco");
        var (_, recepcion, _) = await AnfitrionDeGestion.Pedir(gestion.Anfitrion, Lista + "/recepcion");
        var (sinSucursal, _, aLista) = await AnfitrionDeGestion.Pedir(gestion.Anfitrion, Lista + "/editar");

        Assert.Contains($"name=\"contacto\" class=\"input w-full\" maxlength=\"20\" value=\"{Contacto}\"", editar, StringComparison.Ordinal);
        Assert.Matches("value=\"lima\"[^>]*checked", recepcion);
        Assert.DoesNotContain(Contacto, recepcion, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.SeeOther, sinSucursal);
        Assert.Equal(Lista, aLista.Headers.Location!.OriginalString);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-29")]
    [InlineData(MotivoDeRechazoEnPantalla.SucursalDuplicada, HttpStatusCode.Conflict, "Ya existe una sucursal con ese código")]
    [InlineData(MotivoDeRechazoEnPantalla.DatoInvalido, HttpStatusCode.BadRequest, "Revisa los datos")]
    [InlineData(MotivoDeRechazoEnPantalla.LimiteExcedido, HttpStatusCode.TooManyRequests, "límite")]
    public async Task UnaSucursalRechazada_SeExplicaConservandoLoEscrito(MotivoDeRechazoEnPantalla causa, HttpStatusCode esperado, string texto)
    {
        var pantallas = new PantallasFalsas { Guardado = _ => Resultado<EscrituraEnPantalla<SucursalGuardada>>.Exito(EscrituraEnPantalla<SucursalGuardada>.Rechazada(new RechazoEnPantalla(causa, []))) };
        await using var gestion = await Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(gestion.Anfitrion, Lista + "/nueva", ("identificador", "lima"), ("nombre", "Lima Norte"), ("region", "Lima"), ("contacto", Contacto));

        Assert.Equal(esperado, estado);
        Assert.Contains(texto, html, StringComparison.Ordinal);
        Assert.Contains("value=\"Lima Norte\"", html, StringComparison.Ordinal);
        Assert.Contains($"value=\"{Contacto}\"", html, StringComparison.Ordinal);
    }

    private static PantallasFalsas ConRutas(params FilaDeRuta[] rutas) => new()
    {
        Rutas = () => Resultado<ListadoDeRutas>.Exito(new ListadoDeRutas(Muestras.Con<IReadOnlyList<FilaDeRuta>>(rutas), Muestras.Con(Red))),
    };

    [Fact]
    [Trait("Criterio", "AC-PNL-22")]
    public async Task LasRutas_SeListanYSeDefinen()
    {
        var pantallas = ConRutas(new FilaDeRuta(new SucursalEnPantalla("cusco", "Cusco"), Muestras.Ayacucho, 2));
        pantallas.Ruta = _ => Resultado<EscrituraEnPantalla<RutaDefinida>>.Exito(EscrituraEnPantalla<RutaDefinida>.Aplicada(new RutaDefinida("cusco", "ayacucho", 3)));
        await using var gestion = await Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(gestion.Anfitrion, "/administracion/rutas");
        var (estado, _, respuesta) = await AnfitrionDeGestion.Enviar(gestion.Anfitrion, "/administracion/rutas", ("origen", "cusco"), ("destino", "ayacucho"), ("dias", "3"));
        var (_, aviso, _) = await AnfitrionDeGestion.Pedir(gestion.Anfitrion, respuesta.Headers.Location!.OriginalString);

        Assert.Contains("2 días", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"ayacucho\">Ayacucho</option>", html, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.SeeOther, estado);
        Assert.Equal(new DefinirRutaEnPantallaEntrada("cusco", "ayacucho", 3), pantallas.UltimaRuta);
        Assert.Contains("Ruta guardada", aviso, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-29")]
    [InlineData("0", MotivoDeRechazoEnPantalla.RutaInvalida, HttpStatusCode.Conflict, "dos sucursales distintas")]
    [InlineData("dos", MotivoDeRechazoEnPantalla.Otro, HttpStatusCode.BadRequest, "número entero")]
    public async Task UnaRutaInvalida_SeExplicaConservandoLoEscrito(string dias, MotivoDeRechazoEnPantalla causa, HttpStatusCode esperado, string texto)
    {
        var pantallas = ConRutas();
        pantallas.Ruta = _ => Resultado<EscrituraEnPantalla<RutaDefinida>>.Exito(EscrituraEnPantalla<RutaDefinida>.Rechazada(new RechazoEnPantalla(causa, [])));
        await using var gestion = await Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(gestion.Anfitrion, "/administracion/rutas", ("origen", "lima"), ("destino", "lima"), ("dias", dias));

        Assert.Equal(esperado, estado);
        Assert.Contains(texto, html, StringComparison.Ordinal);
        Assert.Contains($"value=\"{dias}\"", html, StringComparison.Ordinal);
        Assert.Matches("<option value=\"lima\" selected", html);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-24")]
    public async Task UnaEscrituraSinRespuesta_RemiteAComprobarAntesDeRepetir()
    {
        var pantallas = ConRutas();
        pantallas.Ruta = _ => Resultado<EscrituraEnPantalla<RutaDefinida>>.Exito(EscrituraEnPantalla<RutaDefinida>.SinConfirmar());
        await using var gestion = await Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(gestion.Anfitrion, "/administracion/rutas", ("origen", "lima"), ("destino", "cusco"), ("dias", "2"));

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("No pudimos confirmar", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/administracion/rutas\"", html, StringComparison.Ordinal);
    }
}
