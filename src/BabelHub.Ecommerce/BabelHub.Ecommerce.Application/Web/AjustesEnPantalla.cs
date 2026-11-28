using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web;

/// <summary>Quién hizo un ajuste: quien mira («tú»), otra cuenta (su identificador, el mismo que muestra la auditoría) o un usuario anonimizado. Nunca nombre ni correo (PNL-13).</summary>
public enum TipoDeResponsable
{
    QuienMira,
    OtraCuenta,
    Anonimizado,
}

public sealed record ResponsableEnPantalla(TipoDeResponsable Tipo, Guid? CuentaId = null);

/// <summary>Una fila del historial de ajustes; <see cref="Nota"/> solo trae texto para la administración central (PNL-12).</summary>
public sealed record FilaDeAjuste(
    Guid AjusteId,
    DateTimeOffset Instante,
    LibroEnPantalla Libro,
    MotivoDeAjusteDeGestion MotivoDelAjuste,
    ResponsableEnPantalla Responsable,
    int FisicoAnterior,
    int FisicoPosterior,
    string? Nota = null)
{
    public override string ToString() => $"{nameof(FilaDeAjuste)} {{ AjusteId = {AjusteId} }}";
}

/// <summary>El historial pedido; <see cref="Texto"/> busca por el título o el ISBN del libro (<c>web-busqueda-en-listas</c> spec §5).</summary>
public sealed record ConsultaDeAjustesEnPantalla(string CodigoDeSucursal, MotivoDeAjusteDeGestion? MotivoDelAjuste = null, int Pagina = 1, string? Texto = null)
{
    public override string ToString() => $"{nameof(ConsultaDeAjustesEnPantalla)} {{ CodigoDeSucursal = {CodigoDeSucursal}, Pagina = {Pagina} }}";
}

/// <summary><see cref="Busqueda"/> dice cómo fue la búsqueda: con <see cref="EstadoDeLaBusqueda.Recortada"/> se pide afinarla (BUS-16).</summary>
public sealed record HistorialDeAjustesEnPantalla(
    SucursalEnPantalla Sucursal, bool MuestraNotas, BloqueDePantalla<PaginaEnPantalla<FilaDeAjuste>> Ajustes, EstadoDeLaBusqueda Busqueda = EstadoDeLaBusqueda.SinTexto);

/// <summary>El stock de la edición que se va a ajustar; sin registro de stock en la sucursal, <see cref="TieneRegistro"/> es falso y los totales son cero.</summary>
public sealed record ExistenciaEnPantalla(bool TieneRegistro, TotalesDeStock Totales);

/// <summary>
/// El formulario de un ajuste: <see cref="MotivosAdmitidos"/> son los que se registran a mano (AJU-02: la pantalla no los decide) y <see cref="Envio"/> es la clave aleatoria de 128 bits del campo oculto <c>envio</c> (plan §5), nueva en cada
/// formulario que se abre.
/// </summary>
public sealed record FormularioDeAjusteEnPantalla(
    SucursalEnPantalla Sucursal, LibroEnPantalla Libro, BloqueDePantalla<ExistenciaEnPantalla> Existencia, IReadOnlyList<MotivoDeAjusteDeGestion> MotivosAdmitidos, string Envio);

/// <summary>Un ajuste enviado: la cantidad (merma o daño) o el conteo real (corrección), la nota opcional y la clave <see cref="Envio"/> del formulario.</summary>
public sealed record RegistrarAjusteEnPantallaEntrada(string CodigoDeSucursal, Guid EdicionId, MotivoDeAjusteDeGestion? MotivoDelAjuste, int? Cantidad, int? ConteoReal, string? Nota, string Envio)
{
    public override string ToString() => nameof(RegistrarAjusteEnPantallaEntrada);
}

public sealed record AjusteAplicado(int FisicoAnterior, int FisicoPosterior);

/// <summary>
/// El resultado de un ajuste y la clave con la que se vuelve a mostrar el formulario: <b>solo cambia</b> ante un rechazo de regla de negocio que garantiza que nada se aplicó (stock insuficiente, conteo menor que las reservas, sin
/// cambios, edición no impresa o no encontrada); en cualquier otro caso se conserva la enviada (plan §5).
/// </summary>
public sealed record ResultadoDeAjusteEnPantalla(EscrituraEnPantalla<AjusteAplicado> Escritura, string Envio);

/// <summary>Los ajustes de una sucursal y su historial: su encargado o, en cualquiera, la administración central.</summary>
public interface IAjustesEnPantalla
{
    Task<Resultado<HistorialDeAjustesEnPantalla>> ConsultarHistorial(ConsultaDeAjustesEnPantalla consulta, CancellationToken cancelacion = default);

    Task<Resultado<FormularioDeAjusteEnPantalla>> PrepararFormulario(string codigoDeSucursal, Guid edicionId, CancellationToken cancelacion = default);

    Task<Resultado<ResultadoDeAjusteEnPantalla>> Registrar(RegistrarAjusteEnPantallaEntrada entrada, CancellationToken cancelacion = default);
}
