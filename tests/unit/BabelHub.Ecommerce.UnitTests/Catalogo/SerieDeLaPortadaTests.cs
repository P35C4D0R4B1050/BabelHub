using BabelHub.Ecommerce.Domain.Catalogo;
using static BabelHub.Ecommerce.UnitTests.Catalogo.ObrasDeLaPortada;

namespace BabelHub.Ecommerce.UnitTests.Catalogo;

public sealed class SerieDeLaPortadaTests
{
    private static readonly IReadOnlySet<Guid> SinStock = new HashSet<Guid>();

    private static string[] Titulos(IEnumerable<Obra> obras) => obras.Select(o => o.Titulo).ToArray();

    private static HashSet<Guid> ConStock(params Obra[] obras) => obras.SelectMany(o => o.Ediciones).Where(e => !e.EsDigital).Select(e => e.Id).ToHashSet();

    [Fact]
    [Trait("Criterio", "AC-MUE-01")]
    public void Ofrecible_ExigeUnaEdicionQueHoySeOfrezcaYUnaObraSinBaja()
    {
        var enVenta = Obra("En venta", 1, Impresa());
        var dadaDeBaja = Obra("Dada de baja", 2, Impresa());
        dadaDeBaja.DarDeBaja(Base.AddDays(1));
        var vencida = Obra("Vencida", 3, Digital(vigenteHasta: Hoy.AddDays(-1)));
        var sinPeru = Obra("Sin Peru", 4, Digital(territorio: "CL"));
        var retirada = Obra("Retirada", 5, Digital());
        retirada.RetirarEdicionDigital(retirada.Ediciones[0].Id, "Fin de contrato", Base.AddDays(1));
        var baja = Impresa();
        var conUnaDeBaja = Obra("Con una de baja", 6, baja, Digital());
        conUnaDeBaja.DarDeBajaEdicion(baja.Id, Base.AddDays(1));
        var agotada = Obra("Agotada", 7, Impresa());

        var serie = SerieDeLaPortada.Ordenar([enVenta, dadaDeBaja, vencida, sinPeru, retirada, conUnaDeBaja, agotada], Hoy);

        Assert.Equal(["Agotada", "Con una de baja", "En venta"], Titulos(serie));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-01")]
    public void Ofrecible_LaLicenciaVenceElDiaSiguienteASuUltimoDia()
    {
        var obra = Obra("Último día", 1, Digital(vigenteHasta: Hoy));

        Assert.True(SerieDeLaPortada.EsOfrecible(obra, Hoy));
        Assert.False(SerieDeLaPortada.EsOfrecible(obra, Hoy.AddDays(1)));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-02")]
    public void Repartir_DestacadoEstanteYNuevos_SinRepetirEnOrdenDeRegistroYElEmpatePorTitulo()
    {
        // Quince obras; «Beta» y «álamo» comparten fecha: el empate lo ordena el título, sin mirar tildes ni mayúsculas.
        var obras = Enumerable.Range(1, 13).Select(n => Obra($"Libro {n}", n)).ToList();
        obras.Add(Obra("Beta", 14));
        obras.Add(Obra("álamo", 14));

        var reparto = SerieDeLaPortada.Repartir(obras, Hoy, SinStock);

        Assert.Equal("álamo", reparto.Destacado!.Titulo);
        Assert.Equal(["Beta", "Libro 13", "Libro 12", "Libro 11"], Titulos(reparto.Estante));
        Assert.Equal(["Libro 10", "Libro 9", "Libro 8", "Libro 7", "Libro 6", "Libro 5", "Libro 4", "Libro 3"], Titulos(reparto.NuevosYDestacados));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-02")]
    public void Repartir_AlRegistrarOtraObra_PasaASerElDestacado()
    {
        var anterior = Obra("Anterior", 1);
        var nueva = Obra("Zafiro", 2);

        Assert.Equal("Zafiro", SerieDeLaPortada.Repartir([anterior, nueva], Hoy, SinStock).Destacado!.Titulo);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-02")]
    public void Repartir_ConPocasObras_LasSeccionesMuestranLasQueHaya()
    {
        var una = SerieDeLaPortada.Repartir([Obra("Única", 1, Digital())], Hoy, SinStock);
        var seis = SerieDeLaPortada.Repartir(Enumerable.Range(1, 6).Select(n => Obra($"Libro {n}", n)), Hoy, SinStock);
        var ninguna = SerieDeLaPortada.Repartir([], Hoy, SinStock);

        Assert.Equal("Única", una.Destacado!.Titulo);
        Assert.Empty(una.Estante);
        Assert.Empty(una.NuevosYDestacados);
        Assert.Single(una.AlInstante);
        Assert.Equal(4, seis.Estante.Count);
        Assert.Equal(["Libro 1"], Titulos(seis.NuevosYDestacados));
        Assert.Null(ninguna.Destacado);
        Assert.Empty(ninguna.Estante);
        Assert.Empty(ninguna.AlInstante);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-03")]
    public void Repartir_AlInstante_LasOchoPrimerasConDigitalEnVentaOStockConfirmado()
    {
        var digital = Obra("Digital", 70);
        var soloDigital = Obra("Solo digital", 60, Digital());
        var conStock = Obra("Con stock", 50);
        var agotada = Obra("Agotada", 40);
        var vencidaSinStock = Obra("Vencida sin stock", 35, Impresa(), Digital(vigenteHasta: Hoy.AddDays(-1)));
        var mixta = Obra("Mixta", 30, Impresa(), Digital());
        var otraConStock = Obra("Otra con stock", 20);
        var quinta = Obra("Quinta", 10, Digital());
        var resto = Enumerable.Range(1, 5).Select(n => Obra($"Resto {n}", 10 - n, Digital())).ToList();

        var reparto = SerieDeLaPortada.Repartir(
            [quinta, otraConStock, mixta, vencidaSinStock, agotada, conStock, soloDigital, digital, .. resto],
            Hoy,
            ConStock(conStock, otraConStock));

        // «Digital» es impresa sin stock pese a su nombre; repite obras del destacado y del estante (DD-196).
        Assert.Equal(["Solo digital", "Con stock", "Mixta", "Otra con stock", "Quinta", "Resto 1", "Resto 2", "Resto 3"], Titulos(reparto.AlInstante));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-15")]
    public void Repartir_SoloExaminaLasCincuentaPrimerasDeLaSerie()
    {
        // Sesenta obras: cumplen la 2.ª y la 55.ª de la serie.
        var obras = Enumerable.Range(1, 60)
            .Select(posicion => posicion is 2 or 55 ? Obra($"Libro {posicion}", 100 - posicion, Digital()) : Obra($"Libro {posicion}", 100 - posicion))
            .ToList();

        var reparto = SerieDeLaPortada.Repartir(obras, Hoy, SinStock);

        Assert.Equal(["Libro 2"], Titulos(reparto.AlInstante));
        Assert.Equal(SerieDeLaPortada.MaximoDeObras, SerieDeLaPortada.Ordenar(obras, Hoy).Count);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-03")]
    public void Repartir_UnStockConfirmadoDeUnaImpresaDeBaja_NoCuenta()
    {
        var impresa = Impresa();
        var obra = Obra("Con baja", 1, impresa, Digital(vigenteHasta: Hoy.AddDays(-1)));
        var otra = Obra("Sin impresa en venta", 2, Impresa(), Digital(territorio: "CL"));
        obra.DarDeBajaEdicion(impresa.Id, Base.AddDays(1));

        var reparto = SerieDeLaPortada.Repartir([obra, otra], Hoy, new HashSet<Guid> { impresa.Id });

        Assert.Empty(reparto.AlInstante);
    }
}
