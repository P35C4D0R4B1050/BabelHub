using System.Net;
using System.Text.Json;
using BabelHub.IntegrationTests.Reservas;
using BabelHub.Shared.Contratos;
using BabelHub.Shared.Contratos.Inventario;

namespace BabelHub.IntegrationTests.PanelesDeGestion;

/// <summary>
/// <c>web-paneles-de-gestion</c> T08: los parámetros y las respuestas nuevas de la Api del Inventario, por HTTP, con PostgreSQL real, el rol real de la aplicación y la cadena real de credenciales, leídas con los DTOs estrictos de
/// <c>BabelHub.Shared</c>.
/// </summary>
public sealed class ApiDeLosPanelesTests(PostgresDeReservasFixture bd) : IClassFixture<PostgresDeReservasFixture>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Estricto = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    private ApiDeReservasHost _api = null!;

    public async Task InitializeAsync()
    {
        await bd.Limpiar();
        _api = await ApiDeReservasHost.Crear(bd, conTraslados: true);
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private static string Clave() => Guid.NewGuid().ToString("N");

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta)
    {
        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.IsSuccessStatusCode, $"{(int)respuesta.StatusCode}: {texto}");
        return JsonSerializer.Deserialize<T>(texto, Estricto)!;
    }

    private async Task<(Guid Lima, Guid Cusco, Guid Ayacucho, Guid Libro)> Escenario()
    {
        var lima = await bd.AgregarFuente("lima", recepcion: true);
        var cusco = await bd.AgregarFuente("cusco");
        var ayacucho = await bd.AgregarFuente("ayacucho");
        var libro = await bd.AgregarEdicion();
        await bd.PonerStock(lima, libro, 0, 0);
        await bd.PonerStock(cusco, libro, 9, 0);
        await bd.PonerStock(ayacucho, libro, 20, 3);
        await bd.DefinirRuta(cusco, ayacucho, 3);
        return (lima, cusco, ayacucho, libro);
    }

    private Task<HttpResponseMessage> Enviar(HttpMethod metodo, string ruta, string rol, Guid? sucursal = null, string? json = null, string? clave = null) =>
        _api.Enviar(metodo, ruta, ApiDeReservasHost.CredencialDeUsuario, rol, sucursal, Guid.NewGuid(), json, clave);

    private Task<HttpResponseMessage> Administracion(HttpMethod metodo, string ruta, string? json = null, string? clave = null) => Enviar(metodo, ruta, RolesDeUsuario.AdministradorCentral, null, json, clave);

    private Task<HttpResponseMessage> Encargado(Guid sucursal, string ruta) => Enviar(HttpMethod.Get, ruta, RolesDeUsuario.EncargadoDeSucursal, sucursal);

    [Fact]
    [Trait("Criterio", "AC-PNL-05")]
    public async Task ElEncargadoConsultaSuSucursalSinContacto_LaAjenaEsUnAccesoDenegado_YLaAdministracionLaVeConContacto()
    {
        var (_, _, ayacucho, _) = await Escenario();
        const string Numero = "+51 944 555 666";
        var editada = await Administracion(HttpMethod.Put, "/fuentes/ayacucho", $$"""{"nombre":"Ayacucho","region":"ayacucho","contactoDeNotificacion":"{{Numero}}"}""");
        Assert.Equal(HttpStatusCode.OK, editada.StatusCode);
        var antes = _api.Denegaciones.Registros.Count;

        var propia = await Encargado(ayacucho, "/fuentes/ayacucho");
        var ajena = await Encargado(ayacucho, "/fuentes/cusco");
        var deLaAdministracion = await Administracion(HttpMethod.Get, "/fuentes/ayacucho");

        var texto = await propia.Content.ReadAsStringAsync();
        Assert.DoesNotContain("944", texto, StringComparison.Ordinal);
        var detalle = await Leer<FuenteDetalleDto>(propia);
        Assert.Equal(((string?)null, 20, 3, 17), (detalle.ContactoDeNotificacion, detalle.FisicoTotal, detalle.ReservadoTotal, detalle.VendibleTotal));
        Assert.Equal(HttpStatusCode.Forbidden, ajena.StatusCode);
        Assert.Equal(antes + 1, _api.Denegaciones.Registros.Count);
        Assert.Equal(Numero, (await Leer<FuenteDetalleDto>(deLaAdministracion)).ContactoDeNotificacion);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-07")]
    [Trait("Criterio", "AC-PNL-06")]
    public async Task LasExistenciasTraenLoVendidoYAdmitenElFiltroConFisico_QueSeValida()
    {
        var (_, _, ayacucho, libro) = await Escenario();
        var sinFisico = await bd.AgregarEdicion();
        await bd.PonerStock(ayacucho, sinFisico, 0, 0);

        var todas = await Leer<PaginaDto<ExistenciaDto>>(await Encargado(ayacucho, "/fuentes/ayacucho/existencias"));
        var conFisico = await Leer<PaginaDto<ExistenciaDto>>(await Encargado(ayacucho, "/fuentes/ayacucho/existencias?conFisico=true"));
        var invalido = await Encargado(ayacucho, "/fuentes/ayacucho/existencias?conFisico=quizas");
        var repetido = await Encargado(ayacucho, "/fuentes/ayacucho/existencias?conFisico=true&conFisico=false");
        var ajeno = await Encargado(ayacucho, "/fuentes/cusco/existencias?conFisico=quizas");

        Assert.Equal(2, todas.Total);
        Assert.All(todas.Elementos, e => Assert.Equal(0, e.Vendidas30));
        Assert.Equal([libro], conFisico.Elementos.Select(e => e.EdicionId));
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, repetido.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ajeno.StatusCode);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-12")]
    [Trait("Criterio", "AC-PNL-28")]
    public async Task ElHistorialSeFiltraPorMotivoConLaNotaSoloParaLaAdministracion_YElConteoInformaElTotalDePedidos()
    {
        var (_, _, ayacucho, libro) = await Escenario();
        const string Nota = "NOTA-CENTINELA-7K";
        foreach (var motivo in new[] { "merma", "danio" })
        {
            var ajuste = await Enviar(
                HttpMethod.Post, "/ajustes", RolesDeUsuario.EncargadoDeSucursal, ayacucho,
                $$"""{"codigoDeFuente":"ayacucho","edicionId":"{{libro}}","motivo":"{{motivo}}","cantidad":1,"conteoReal":null,"nota":"{{Nota}}"}""", Clave());
            Assert.Equal(HttpStatusCode.Created, ajuste.StatusCode);
        }

        var delEncargado = await Encargado(ayacucho, "/ajustes?codigoDeFuente=ayacucho&motivo=merma");
        var deLaAdministracion = await Administracion(HttpMethod.Get, "/ajustes?codigoDeFuente=ayacucho&motivo=danio");
        var invalido = await Encargado(ayacucho, "/ajustes?codigoDeFuente=ayacucho&motivo=regalo");
        var repetido = await Encargado(ayacucho, "/ajustes?codigoDeFuente=ayacucho&motivo=merma&motivo=danio");

        Assert.DoesNotContain(Nota, await delEncargado.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(["merma"], (await Leer<PaginaDto<AjusteRegistradoDto>>(delEncargado)).Elementos.Select(a => a.Motivo));
        Assert.Equal(("danio", Nota), (await Leer<PaginaDto<AjusteRegistradoDto>>(deLaAdministracion)).Elementos.Select(a => (a.Motivo, a.Nota!)).Single());
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, repetido.StatusCode);

        // Un conteo por debajo de lo reservado: el cuerpo del 422 dice cuántos pedidos reservan.
        var cliente = await _api.Enviar(
            HttpMethod.Post, "/reservas", ApiDeReservasHost.CredencialDeUsuario, RolesDeUsuario.Cliente, null, Guid.NewGuid(),
            $$"""{"pedidoId":"{{Guid.NewGuid()}}","tipoDeEntrega":"recojo","codigoDeSucursalDeRecojo":"ayacucho","regionDeEntrega":null,"lineas":[{"lineaId":"{{Guid.NewGuid()}}","edicionId":"{{libro}}","cantidad":2}]}""", Clave());
        Assert.Equal(HttpStatusCode.Created, cliente.StatusCode);
        var conteo = await Enviar(
            HttpMethod.Post, "/ajustes", RolesDeUsuario.EncargadoDeSucursal, ayacucho,
            $$"""{"codigoDeFuente":"ayacucho","edicionId":"{{libro}}","motivo":"correccion-de-conteo","cantidad":null,"conteoReal":1,"nota":null}""", Clave());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, conteo.StatusCode);
        var problema = JsonSerializer.Deserialize<ProblemaDeConteoDto>(await conteo.Content.ReadAsStringAsync(), Estricto)!;
        Assert.Equal((CodigosDeErrorDelInventario.ConteoMenorQueReservas, (int?)1), (problema.Code, problema.TotalDePedidos));
        Assert.Single(problema.PedidosQueReservan);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-14")]
    [Trait("Criterio", "AC-PNL-19")]
    public async Task LosTrasladosTraenSuNumero_SeFiltranPorOrigenDestinoYOrden_YElEncargadoNoPideLosDeTerceros()
    {
        var (_, cusco, ayacucho, libro) = await Escenario();
        string Solicitud(string origen, string destino) => $$"""{"edicionId":"{{libro}}","cantidad":1,"codigoDeOrigen":"{{origen}}","codigoDeDestino":"{{destino}}","motivo":"reposición"}""";
        var entrante = await Leer<TrasladoDto>(await Enviar(HttpMethod.Post, "/traslados", RolesDeUsuario.EncargadoDeSucursal, ayacucho, Solicitud("cusco", "ayacucho")));
        var saliente = await Leer<TrasladoDto>(await Administracion(HttpMethod.Post, "/traslados", Solicitud("ayacucho", "lima")));
        await Leer<TrasladoDto>(await Administracion(HttpMethod.Post, "/traslados", Solicitud("cusco", "lima")));
        // Instantes distintos y fijos: el reloj del anfitrión puede dar el mismo a los tres y entonces el desempate es por identificador.
        await bd.Ejecutar("UPDATE traslados.traslados SET solicitado_en = TIMESTAMPTZ '2026-11-01 00:00:00+00' + make_interval(hours => numero::int)");

        var entrantes = await Leer<PaginaDto<TrasladoDto>>(await Encargado(ayacucho, "/traslados?codigoDeDestino=ayacucho&estado=solicitado"));
        var salientes = await Leer<PaginaDto<TrasladoDto>>(await Encargado(ayacucho, "/traslados?codigoDeOrigen=ayacucho"));
        var antiguos = await Leer<PaginaDto<TrasladoDto>>(await Administracion(HttpMethod.Get, "/traslados?orden=antiguos"));
        var detalle = await Leer<TrasladoDto>(await Administracion(HttpMethod.Get, $"/traslados/{entrante.TrasladoId}"));
        var antes = _api.Denegaciones.Registros.Count;
        var deTerceros = await Encargado(ayacucho, "/traslados?codigoDeOrigen=cusco&codigoDeDestino=lima");
        var ordenInvalido = await Administracion(HttpMethod.Get, "/traslados?orden=nuevos");
        var repetido = await Administracion(HttpMethod.Get, "/traslados?codigoDeOrigen=cusco&codigoDeOrigen=lima");
        var origenes = await Leer<OrigenesPosiblesDto>(await Encargado(cusco, $"/ediciones/{libro}/origenes-posibles?codigoDeDestino=cusco"));

        Assert.True(entrante.Numero > 0);
        Assert.Equal(entrante.Numero, detalle.Numero);
        Assert.Equal([entrante.TrasladoId], entrantes.Elementos.Select(t => t.TrasladoId));
        Assert.Equal([saliente.TrasladoId], salientes.Elementos.Select(t => t.TrasladoId));
        Assert.Equal(antiguos.Elementos.Select(t => t.Numero).Order(), antiguos.Elementos.Select(t => t.Numero));
        Assert.Equal(entrante.TrasladoId, antiguos.Elementos[0].TrasladoId);
        Assert.Equal(HttpStatusCode.Forbidden, deTerceros.StatusCode);
        Assert.Equal(antes + 1, _api.Denegaciones.Registros.Count);
        Assert.Equal(HttpStatusCode.BadRequest, ordenInvalido.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, repetido.StatusCode);
        Assert.Equal(["ayacucho"], origenes.Origenes.Select(o => o.Codigo));
    }
}
