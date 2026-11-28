using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Catalogo;

namespace BabelHub.Ecommerce.Application.Catalogo.Interno;

/// <summary>
/// <see cref="IEdicionesParaLaGestion"/> (<c>web-paneles-de-gestion</c> PNL-08, PNL-17): el rol del personal se comprueba antes de validar o leer nada; busca impresas por título, autor o ISBN (con las dadas de baja) y describe ediciones por
/// identificador. Solo lectura: título, autor, ISBN, formato y baja; ni precio, ni licencia, ni archivo.
/// </summary>
internal sealed class EdicionesParaLaGestionDeLaAplicacion(AutorizadorDelCatalogo autorizador, ILecturasDelCatalogo lecturas) : IEdicionesParaLaGestion
{
    /// <summary>Con menos dígitos, un número suelto del texto coincidiría con casi cualquier ISBN.</summary>
    private const int MinimoDeDigitosDeIsbn = 4;

    public async Task<Resultado<BusquedaDeEdicionesParaLaGestion>> Buscar(string texto, int maximo = IEdicionesParaLaGestion.MaximoDeEdiciones, CancellationToken cancelacion = default)
    {
        if (await autorizador.ExigirPersonal(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return FallosDelCatalogo.Fallo<BusquedaDeEdicionesParaLaGestion>(rechazo);
        }

        var buscado = texto?.Trim() ?? string.Empty;
        var errores = new List<ErrorDeCampo>();
        if (buscado.Length == 0)
        {
            errores.Add(new ErrorDeCampo("q", ConstructorDeValidacion.Obligatorio));
        }
        else if (buscado.Length > LimitesDelCatalogo.LargoMaximoDeLaBusqueda)
        {
            errores.Add(new ErrorDeCampo("q", ConstructorDeValidacion.DemasiadoLargo));
        }
        else if (ReglasDeEntradaDelCatalogo.TieneCaracteresDeControl(buscado, permiteSaltos: false))
        {
            errores.Add(new ErrorDeCampo("q", ConstructorDeValidacion.FormatoInvalido));
        }

        if (maximo is < 1 or > IEdicionesParaLaGestion.MaximoDeEdiciones)
        {
            errores.Add(new ErrorDeCampo("maximo", ConstructorDeValidacion.FueraDeRango));
        }

        if (errores.Count > 0)
        {
            return FallosDelCatalogo.Validacion<BusquedaDeEdicionesParaLaGestion>(ResultadoDeValidacion.Invalido(errores));
        }

        // Una de más para saber si quedaron coincidencias fuera.
        var encontradas = await lecturas.BuscarImpresas(buscado, DigitosDeIsbn(buscado), maximo + 1, cancelacion).ConfigureAwait(false);
        return Resultado<BusquedaDeEdicionesParaLaGestion>.Exito(new BusquedaDeEdicionesParaLaGestion([.. encontradas.Take(maximo).Select(Describir)], encontradas.Count > maximo));
    }

    public async Task<Resultado<BusquedaDeEdicionesParaLaGestion>> BuscarPorCampos(string texto, CamposDeEdicion campos, int maximo = IEdicionesParaLaGestion.MaximoDeEdiciones, CancellationToken cancelacion = default)
    {
        if (await autorizador.ExigirPersonal(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return FallosDelCatalogo.Fallo<BusquedaDeEdicionesParaLaGestion>(rechazo);
        }

        var lectura = TextoBuscado.Leer(texto);
        var errores = new List<ErrorDeCampo>();
        if (lectura.Texto is null)
        {
            errores.Add(new ErrorDeCampo("q", lectura.DemasiadoLargo ? ConstructorDeValidacion.DemasiadoLargo : ConstructorDeValidacion.Obligatorio));
        }

        if (campos == 0 || (campos & ~(CamposDeEdicion.Titulo | CamposDeEdicion.Autor | CamposDeEdicion.Isbn)) != 0)
        {
            errores.Add(new ErrorDeCampo("campos", ConstructorDeValidacion.FormatoInvalido));
        }

        if (maximo is < 1 or > IEdicionesParaLaGestion.MaximoDeEdiciones)
        {
            errores.Add(new ErrorDeCampo("maximo", ConstructorDeValidacion.FueraDeRango));
        }

        if (errores.Count > 0)
        {
            return FallosDelCatalogo.Validacion<BusquedaDeEdicionesParaLaGestion>(ResultadoDeValidacion.Invalido(errores));
        }

        // Una de más para avisar que quedaron coincidencias fuera (BUS-16).
        var encontradas = await lecturas.BuscarImpresasPorCampos(lectura.Texto!, campos, maximo + 1, cancelacion).ConfigureAwait(false);
        return Resultado<BusquedaDeEdicionesParaLaGestion>.Exito(new BusquedaDeEdicionesParaLaGestion([.. encontradas.Take(maximo).Select(Describir)], encontradas.Count > maximo));
    }

    public async Task<Resultado<IReadOnlyList<EdicionParaLaGestion>>> Describir(IReadOnlyCollection<Guid> edicionIds, CancellationToken cancelacion = default)
    {
        if (await autorizador.ExigirPersonal(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return FallosDelCatalogo.Fallo<IReadOnlyList<EdicionParaLaGestion>>(rechazo);
        }

        if (edicionIds is { Count: 0 })
        {
            return Resultado<IReadOnlyList<EdicionParaLaGestion>>.Exito([]);
        }

        var validacion = ValidadorDeEdicionesPorIdentificador.Validar(edicionIds);
        if (!validacion.EsValido)
        {
            return FallosDelCatalogo.Validacion<IReadOnlyList<EdicionParaLaGestion>>(validacion);
        }

        var encontradas = await lecturas.EdicionesPorId(edicionIds, cancelacion).ConfigureAwait(false);
        return Resultado<IReadOnlyList<EdicionParaLaGestion>>.Exito([.. encontradas.Select(Describir)]);
    }

    /// <summary>Los dígitos con los que buscar por ISBN: el ISBN-13 si el texto es un ISBN completo (también de 10), o los dígitos de un fragmento escrito con guiones o espacios.</summary>
    private static string? DigitosDeIsbn(string texto)
    {
        if (Isbn.TryCrear(texto, out var isbn))
        {
            return isbn.Isbn13;
        }

        var limpio = texto.Replace("-", string.Empty, StringComparison.Ordinal).Replace(" ", string.Empty, StringComparison.Ordinal);
        return limpio.Length >= MinimoDeDigitosDeIsbn && limpio.All(char.IsAsciiDigit) ? limpio : null;
    }

    private static EdicionParaLaGestion Describir(EdicionConObra c) =>
        new(
            c.Edicion.Id,
            c.Obra.Titulo,
            c.Obra.Autor,
            c.Edicion.Isbn.Isbn13,
            c.Edicion.EsDigital ? FormatoDeEdicion.Digital : FormatoDeEdicion.Impresa,
            c.Edicion.EstaDadaDeBaja || c.Obra.EstaDadaDeBaja);
}
