using BabelHub.Ecommerce.Application.Auditoria.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Plataforma;

namespace BabelHub.Ecommerce.UnitTests.Plataforma;

/// <summary>
/// Los límites por cliente del asistente (<c>asistente-compra-ia</c> D09, ASI-09): 10 consultas por minuto y 100 en 24 horas deslizantes, por usuario, generales (con el respaldo local de SEG-26) y con su motivo de
/// límite excedido (SEG-08). Los valores por defecto se pueden ajustar por configuración: <see cref="PoliticaDeLimite.ConMaximo"/> cambia solo el máximo.
/// </summary>
public sealed class LimitesDelAsistenteTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 16, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Criterio", "AC-ASI-09")]
    public void Las_politicas_del_asistente_son_10_por_minuto_y_100_en_24_horas_por_cliente_generales_y_con_su_motivo()
    {
        var minuto = PoliticasDeSeguridad.AsistentePorClienteMinuto;
        var dia = PoliticasDeSeguridad.AsistentePorClienteDia;

        Assert.Equal(("asistente-por-cliente-minuto", 10, TimeSpan.FromMinutes(1)), (minuto.Nombre, minuto.Maximo, minuto.Ventana));
        Assert.Equal(("asistente-por-cliente-dia", 100, TimeSpan.FromHours(24)), (dia.Nombre, dia.Maximo, dia.Ventana));
        Assert.All(new[] { minuto, dia }, p =>
        {
            Assert.Equal(TipoDeSujetoDeLimite.Usuario, p.Tipo);
            Assert.True(p.RespaldoLocal);
            Assert.True(p.PublicarEvento);
            Assert.False(p.Liberable);
            Assert.Null(p.DuracionDeBloqueo);
            Assert.Contains(p, PoliticasDeSeguridad.Generales);
            Assert.DoesNotContain(p, PoliticasDeSeguridad.Todas);
            Assert.Contains(p.Nombre, CatalogoDeAccionesDeAuditoria.MotivosDeLimiteExcedido);
        });
        Assert.Equal(minuto.Nombre, PoliticasDeLimite.AsistentePorClienteMinuto.Valor);
        Assert.Equal(dia.Nombre, PoliticasDeLimite.AsistentePorClienteDia.Valor);
        Assert.Contains(PoliticasDeLimite.AsistentePorClienteMinuto, PoliticasDeLimite.Generales);
        Assert.Contains(PoliticasDeLimite.AsistentePorClienteDia, PoliticasDeLimite.Generales);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-09")]
    public void La_consulta_11_del_minuto_se_rechaza_hasta_que_vence_la_mas_antigua()
    {
        var politica = PoliticasDeSeguridad.AsistentePorClienteMinuto;
        var diez = Enumerable.Range(0, 10).Select(i => Ahora.AddSeconds(-50 + i)).ToList();

        var rechazo = politica.Evaluar(diez, null, Ahora);
        var alVencer = politica.Evaluar(diez, null, diez[0].AddMinutes(1).AddMilliseconds(1));

        Assert.False(rechazo.Permitida);
        Assert.Equal(diez[0].AddMinutes(1), rechazo.Respuesta!.DisponibleDesde);
        Assert.True(alVencer.Permitida);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-09")]
    public void La_consulta_101_de_las_24_horas_se_rechaza_aunque_el_minuto_tenga_cupo()
    {
        var politica = PoliticasDeSeguridad.AsistentePorClienteDia;
        var cien = Enumerable.Range(0, 100).Select(i => Ahora.AddHours(-23).AddMinutes(i)).ToList();

        Assert.False(politica.Evaluar(cien, null, Ahora).Permitida);
        Assert.True(politica.Evaluar(cien.Skip(1).ToList(), null, Ahora).Permitida);
        Assert.True(politica.Evaluar(cien, null, cien[0].AddHours(24).AddMilliseconds(1)).Permitida);
    }

    [Fact]
    public void ConMaximo_CambiaSoloElMaximo_YConservaLoDemas()
    {
        var original = PoliticasDeSeguridad.AsistentePorClienteDia;

        var ajustada = original.ConMaximo(40);

        Assert.Equal(40, ajustada.Maximo);
        Assert.Equal(
            (original.Nombre, original.Ventana, original.Tipo, original.DuracionDeBloqueo, original.Liberable, original.PublicarEvento, original.RespaldoLocal),
            (ajustada.Nombre, ajustada.Ventana, ajustada.Tipo, ajustada.DuracionDeBloqueo, ajustada.Liberable, ajustada.PublicarEvento, ajustada.RespaldoLocal));
        Assert.Equal(100, original.Maximo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ConMaximo_ConUnMaximoQueNoEsPositivo_Lanza(int maximo)
    {
        Assert.Throws<ArgumentException>(() => PoliticasDeSeguridad.AsistentePorClienteMinuto.ConMaximo(maximo));
    }
}
