using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Application.Traslados;
using BabelHub.Inventario.Application.Traslados.Interno;
using BabelHub.Inventario.UnitTests.Soporte;

namespace BabelHub.Inventario.UnitTests.Traslados;

/// <summary><c>web-busqueda-en-listas</c> T01: las sugerencias de número de traslado están publicadas y fallan cerrado hasta su cálculo (BUS-21).</summary>
public sealed class SugerirNumerosDeTrasladoTests
{
    [Fact]
    [Trait("Criterio", "AC-BUS-21")]
    public async Task QuienNoVeLaListaRecibeSuRechazoConUnEvento_YElRestoNingunNumero()
    {
        var cliente = new EntornoDeTraslados(ActorDePrueba.DeCliente());
        var administracion = new EntornoDeTraslados(ActorDePrueba.DeAdministradorCentral());

        var rechazado = await new SugerirNumerosDeTraslado(cliente.Autorizador).Ejecutar(new SugerirNumerosDeTrasladoEntrada("TR-"));
        var cerrado = await new SugerirNumerosDeTraslado(administracion.Autorizador).Ejecutar(new SugerirNumerosDeTrasladoEntrada("TR-"));

        Assert.Equal(CategoriaDeError.Prohibido, rechazado.Error!.Categoria);
        Assert.Single(cliente.Base.Denegaciones.Eventos);
        Assert.Equal(CategoriaDeError.NoDisponible, cerrado.Error!.Categoria);
        Assert.Empty(administracion.Base.Denegaciones.Eventos);
    }
}
