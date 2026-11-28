using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary>El alcance de una pantalla sin consultar nada (web-paneles-de-gestion PNL-03): la Presentación lo pregunta antes de decir que un dato está mal, para que pedir lo ajeno quede anotado.</summary>
public sealed class AlcanceDeLaGestionTests
{
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();

    private static ActorDePrueba Quien(string quien) => quien switch
    {
        "encargado" => ActorDePrueba.DeEncargadoDe(IdentificadorDeSucursal.DesdeCodigo("ayacucho")!.Value),
        "logistica" => ActorDePrueba.DePersonalDeLogistica(),
        "administracion" => ActorDePrueba.DeAdministradorCentral(),
        "cliente" => ActorDePrueba.DeCliente(),
        _ => ActorDePrueba.Anonimo(),
    };

    private IAlcanceDeGestion Alcance(string quien) => new AlcanceDeLaGestionDeLaWeb(new AutorizadorDeLaGestion(Quien(quien), _denegaciones));

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData("encargado", PantallaDeGestion.Resumen, "ayacucho")]
    [InlineData("encargado", PantallaDeGestion.InventarioYAjustes, "ayacucho")]
    [InlineData("encargado", PantallaDeGestion.TrasladosDeSucursal, "ayacucho")]
    [InlineData("administracion", PantallaDeGestion.InventarioYAjustes, "cusco")]
    [InlineData("logistica", PantallaDeGestion.TrasladosDeLaRed, null)]
    [InlineData("administracion", PantallaDeGestion.TrasladosDeLaRed, null)]
    public async Task QuienPuedeVerLaPantalla_NoDejaNingunEvento(string quien, PantallaDeGestion pantalla, string? codigo)
    {
        Assert.Null(await Alcance(quien).Comprobar(pantalla, codigo));
        Assert.Empty(_denegaciones.Eventos);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData("encargado", PantallaDeGestion.Resumen, "cusco", null)]
    [InlineData("encargado", PantallaDeGestion.InventarioYAjustes, "cusco", null)]
    [InlineData("encargado", PantallaDeGestion.TrasladosDeSucursal, "cusco", null)]
    [InlineData("encargado", PantallaDeGestion.TrasladosDeSucursal, "ayacucho", "cusco")]
    [InlineData("encargado", PantallaDeGestion.TrasladosDeLaRed, null, null)]
    [InlineData("logistica", PantallaDeGestion.InventarioYAjustes, "ayacucho", null)]
    [InlineData("logistica", PantallaDeGestion.TrasladosDeSucursal, "ayacucho", null)]
    [InlineData("administracion", PantallaDeGestion.Resumen, "ayacucho", null)]
    [InlineData("administracion", PantallaDeGestion.TrasladosDeSucursal, "ayacucho", null)]
    [InlineData("cliente", PantallaDeGestion.InventarioYAjustes, "ayacucho", null)]
    public async Task QuienNoPuede_RecibeSinPermisoYQuedaUnSoloEvento(string quien, PantallaDeGestion pantalla, string? codigo, string? destino)
    {
        var error = await Alcance(quien).Comprobar(pantalla, codigo, destino);

        Assert.Equal(CategoriaDeError.Prohibido, error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-03")]
    public async Task SinSesion_QuedaComoNoAutenticadoConSuEvento()
    {
        var error = await Alcance("visitante").Comprobar(PantallaDeGestion.TrasladosDeLaRed);

        Assert.Equal(CategoriaDeError.NoAutenticado, error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
    }
}
