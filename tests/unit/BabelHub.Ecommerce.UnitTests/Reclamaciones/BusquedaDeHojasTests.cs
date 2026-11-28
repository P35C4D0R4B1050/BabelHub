using BabelHub.Ecommerce.Application.Reclamaciones;
using BabelHub.Ecommerce.Application.Reclamaciones.Interno;
using BabelHub.Ecommerce.Domain.Reclamaciones;

namespace BabelHub.Ecommerce.UnitTests.Reclamaciones;

/// <summary>La búsqueda de las listas de hojas (<c>web-busqueda-en-listas</c> T13; BUS-15, BUS-23).</summary>
public sealed class BusquedaDeHojasTests
{
    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    public void UnTextoLargoYUnTipoOEstadoInexistentes_SeExplican_SinRepetirlos()
    {
        var (_, errores) = BusquedaDeLaLista.Leer(new string('1', 101), "denuncia", (EstadoDeLaHoja)9);

        Assert.Equal(["q", "tipo", "estado"], errores.Select(e => e.Campo));
        Assert.DoesNotContain(errores, e => e.ToString().Contains("denuncia", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public void LaBusqueda_LlevaElComienzoDelNumeroElTipoYElEstado()
    {
        var (busqueda, errores) = BusquedaDeLaLista.Leer(" 2026-0000 ", "queja", EstadoDeLaHoja.Respondido);
        var (vacia, _) = BusquedaDeLaLista.Leer("  ", " ", null);

        Assert.Empty(errores);
        Assert.Equal(new BusquedaDeHojas(EstadoDeHoja.Respondido, TipoDeHoja.Queja, "2026-0000"), busqueda);
        Assert.Equal(new BusquedaDeHojas(), vacia);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-23")]
    public void LoBuscadoEnLasHojas_NoSeImprime()
    {
        const string Secreto = "2026-424242";

        Assert.DoesNotContain(Secreto, new ListarHojasEntrada(Texto: Secreto).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Secreto, new ListarMisHojasEntrada(Texto: Secreto).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Secreto, new BusquedaDeHojas(ComienzoDeNumero: Secreto).ToString(), StringComparison.Ordinal);
    }
}
