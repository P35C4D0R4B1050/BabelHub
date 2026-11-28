using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary>
/// La sucursal del encargado como código de ruta (web-base WEB-02 y DD-143; hallazgo del 2026-11-28): su credencial trae el identificador derivado del código (D20) y la gestión necesita el código para llevarlo a sus pedidos de recojo y armar su menú.
/// Se compara contra la lista de sucursales conocida; un identificador que no está en ella, o sin lista, no se resuelve (falla cerrado: nunca se arma una ruta con un código supuesto).
/// </summary>
public sealed class SucursalDelPersonalTests
{
    private sealed class Lista(ListaDeSucursales? lista) : IListaDeSucursales
    {
        public Task<ListaDeSucursales?> Obtener(CancellationToken cancelacion = default) => Task.FromResult(lista);
    }

    private static readonly ListaDeSucursales AyacuchoYLima = new([new("ayacucho", "Ayacucho"), new("lima", "Lima")], true);

    [Fact]
    [Trait("Criterio", "AC-WEB-02")]
    public async Task El_identificador_derivado_del_codigo_se_traduce_a_ese_codigo()
    {
        var sucursal = new SucursalDelPersonal(new Lista(AyacuchoYLima));

        Assert.Equal("lima", await sucursal.CodigoDe(IdentificadorDeSucursal.DesdeCodigo("lima")));
    }

    [Fact]
    [Trait("Criterio", "AC-WEB-02")]
    public async Task Sin_identificador_con_uno_desconocido_o_sin_lista_no_se_resuelve()
    {
        Assert.Null(await new SucursalDelPersonal(new Lista(AyacuchoYLima)).CodigoDe(null));
        Assert.Null(await new SucursalDelPersonal(new Lista(AyacuchoYLima)).CodigoDe(Guid.Empty));
        Assert.Null(await new SucursalDelPersonal(new Lista(AyacuchoYLima)).CodigoDe(IdentificadorDeSucursal.DesdeCodigo("cusco")));
        Assert.Null(await new SucursalDelPersonal(new Lista(null)).CodigoDe(IdentificadorDeSucursal.DesdeCodigo("lima")));
    }
}
