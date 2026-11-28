using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary><see cref="IVersionesDeTextosDeCompra"/> (puerto que declara Carrito) sobre los textos legales de la web: la política de reembolso digital es el texto de reembolso.</summary>
public sealed class VersionesDeTextosDeCompraDeLaWeb(ITextosLegales textos) : IVersionesDeTextosDeCompra
{
    public async Task<Resultado<string>> VersionVigente(TextoLegalDeCompra texto, CancellationToken cancelacion = default)
    {
        var tipo = texto switch
        {
            TextoLegalDeCompra.Terminos => TipoDeTextoLegal.Terminos,
            TextoLegalDeCompra.Privacidad => TipoDeTextoLegal.Privacidad,
            _ => TipoDeTextoLegal.Reembolso,
        };
        var obtenido = await textos.Obtener(tipo, cancelacion).ConfigureAwait(false);
        return obtenido.EsExito ? Resultado<string>.Exito(obtenido.Valor.Version) : Resultado<string>.Fallo(obtenido.Error!);
    }
}

/// <summary><see cref="ISucursalesRegistradas"/> (puerto que declara Carrito) sobre la preferencia de sucursal de la web y su lista.</summary>
public sealed class SucursalesRegistradasDeLaWeb(IPreferenciaDeSucursal preferencia) : ISucursalesRegistradas
{
    public async Task<SucursalesRegistradas> Conocidas(CancellationToken cancelacion = default)
    {
        var lista = await preferencia.Resolver(null, cancelacion).ConfigureAwait(false);
        return new SucursalesRegistradas(lista.ListaDisponible, [.. lista.Sucursales.Select(s => new SucursalRegistrada(s.Codigo, s.Nombre))]);
    }

    public Task<string?> Validar(string? codigo, CancellationToken cancelacion = default) => preferencia.Validar(codigo, cancelacion);
}
