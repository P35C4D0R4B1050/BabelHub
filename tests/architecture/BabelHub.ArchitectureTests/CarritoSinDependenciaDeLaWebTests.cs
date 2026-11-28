using System.Reflection;
using NetArchTest.Rules;

namespace BabelHub.ArchitectureTests;

/// <summary>
/// El módulo <c>Web</c> compone lecturas de Pedidos para las pantallas de gestión, Pedidos depende de Pagos y Pagos de Carrito: si Carrito dependiera de <c>Web</c> habría un ciclo
/// (<c>docs/03-diseno-de-software/04-modulos-y-contratos.md</c> §1.1). Carrito declara sus propios puertos para los textos legales y las sucursales, y es <c>Web</c> quien los implementa.
/// </summary>
public sealed class CarritoSinDependenciaDeLaWebTests
{
    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    public void Carrito_no_depende_del_modulo_Web_en_ninguna_capa(string capa)
    {
        var resultado = Types.InAssembly(Assembly.Load($"BabelHub.Ecommerce.{capa}"))
            .That().ResideInNamespaceStartingWith($"BabelHub.Ecommerce.{capa}.Carrito")
            .ShouldNot().HaveDependencyOnAny("BabelHub.Ecommerce.Domain.Web", "BabelHub.Ecommerce.Application.Web", "BabelHub.Ecommerce.Infrastructure.Web")
            .GetResult();

        Assert.True(resultado.IsSuccessful, $"Carrito en {capa} depende del módulo Web: {string.Join(", ", resultado.FailingTypeNames ?? [])}.");
    }
}
