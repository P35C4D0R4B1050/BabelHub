using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.UnitTests.Plataforma;

namespace BabelHub.Ecommerce.UnitTests.Catalogo;

/// <summary>
/// El catálogo compacto del asistente (<c>asistente-compra-ia</c> T03, D03): la lectura pide a la base las obras que el catálogo ofrece <b>hoy en Lima</b>, con el tope de 2000, y devuelve solo identificador, título, autor,
/// categoría y descripción (sin precio ni disponibilidad: no consulta al Inventario).
/// </summary>
public sealed class ObrasParaElAsistenteTests
{
    [Fact]
    [Trait("Criterio", "AC-ASI-01")]
    public async Task ListarOfrecidas_PideLasOfrecidasHoyEnLimaConElTopeDe2000_YDevuelveLoQueLeyo()
    {
        var obra = new ObraParaElAsistente(Guid.NewGuid(), "Los ríos profundos", "José María Arguedas", "Narrativa", "Ernesto y el mundo andino.");
        var lecturas = new LecturasEspia([obra]);
        // Las 22:00 del 15 de diciembre en Lima son ya el 16 en UTC: vale el día de Lima.
        var consulta = new ObrasParaElAsistenteDeLaAplicacion(lecturas, new RelojFijo(new DateTimeOffset(2026, 12, 16, 3, 0, 0, TimeSpan.Zero)));

        var resultado = await consulta.ListarOfrecidas();

        Assert.True(resultado.EsExito);
        Assert.Equal([obra], resultado.Valor);
        Assert.Equal(new DateOnly(2026, 12, 15), lecturas.Hoy);
        Assert.Equal(IObrasParaElAsistente.TopeDeObras, lecturas.Tope);
        Assert.Equal(2000, IObrasParaElAsistente.TopeDeObras);
    }

    [Fact]
    public void El_modelo_del_asistente_no_lleva_precio_ni_disponibilidad()
    {
        var propiedades = typeof(ObraParaElAsistente).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal);

        Assert.Equal(["Autor", "Categoria", "Descripcion", "ObraId", "Titulo"], propiedades);
    }

    private sealed class LecturasEspia(IReadOnlyList<ObraParaElAsistente> obras) : ILecturasParaElAsistente
    {
        public DateOnly? Hoy { get; private set; }

        public int? Tope { get; private set; }

        public Task<IReadOnlyList<ObraParaElAsistente>> ObrasOfrecidas(DateOnly hoyEnLima, int tope, CancellationToken cancelacion = default)
        {
            Hoy = hoyEnLima;
            Tope = tope;
            return Task.FromResult(obras);
        }
    }
}
