using System.Reflection;
using NetArchTest.Rules;

namespace BabelHub.ArchitectureTests;

/// <summary>
/// <c>ecommerce-comprobantes</c> plan §4: las flechas nuevas no cierran ciclos. <c>Pedidos</c> implementa el puerto de <c>Carrito</c> y consume <c>Pagos</c>; ni <c>Carrito</c> ni <c>Pagos</c> dependen de <c>Pedidos</c>
/// (<c>docs/03-diseno-de-software/04-modulos-y-contratos.md</c> §1.1).
/// </summary>
public sealed class ContratosDeLosComprobantesTests
{
    [Theory]
    [InlineData("Domain", "Carrito")]
    [InlineData("Domain", "Pagos")]
    [InlineData("Application", "Carrito")]
    [InlineData("Application", "Pagos")]
    public void Carrito_y_Pagos_no_dependen_de_Pedidos(string capa, string modulo)
    {
        var resultado = Types.InAssembly(Assembly.Load($"BabelHub.Ecommerce.{capa}"))
            .That().ResideInNamespaceStartingWith($"BabelHub.Ecommerce.{capa}.{modulo}")
            .ShouldNot().HaveDependencyOnAny("BabelHub.Ecommerce.Domain.Pedidos", "BabelHub.Ecommerce.Application.Pedidos")
            .GetResult();

        Assert.True(resultado.IsSuccessful, $"{modulo} en {capa} depende de Pedidos: {string.Join(", ", resultado.FailingTypeNames ?? [])}.");
    }
}
