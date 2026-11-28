using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web;

// Lo común a los contratos de las pantallas de gestión (web-paneles-de-gestion D01). Los casos de uso de Web que las componen reciben el actor por IActorActual, comprueban el rol y la sucursal ANTES de llamar a nadie
// (un solo acceso denegado, PNL-03) y devuelven:
//   - Resultado.Fallo solo cuando no se debe mostrar nada: sin sesión (NoAutenticado), sin permiso (Prohibido, también cuando lo rechaza el Inventario y sin registrar otro evento) o un recurso que no existe;
//   - la falla de una dependencia, dentro de su BloqueDePantalla, para que lo demás se vea (PNL-23);
//   - el desenlace de una escritura en EscrituraEnPantalla: aplicada, rechazada (con su motivo) o sin confirmar (PNL-24).
// Ningún modelo imprime notas, motivos, guías, contactos ni nombres de personas (PNL-26).

/// <summary>Si un bloque de la pantalla trae su dato, si su fuente no responde o si respondió con un límite de uso.</summary>
public enum EstadoDeBloque
{
    Disponible,
    NoDisponible,
    Limitado,
}

/// <summary>Una parte de una pantalla que depende de una fuente: sin dato no hay cifras inventadas, en cero ni guardadas de antes (PNL-23).</summary>
public sealed record BloqueDePantalla<T>
{
    private readonly T? _valor;

    private BloqueDePantalla(EstadoDeBloque estado, T? valor, int? esperaEnSegundos)
    {
        Estado = estado;
        _valor = valor;
        EsperaEnSegundos = esperaEnSegundos;
    }

    public EstadoDeBloque Estado { get; }

    public bool Disponible => Estado == EstadoDeBloque.Disponible;

    /// <summary>Cuántos segundos esperar cuando el bloque está limitado.</summary>
    public int? EsperaEnSegundos { get; }

    /// <summary>El dato; pedirlo de un bloque no disponible es un error de programación.</summary>
    public T Valor => Disponible ? _valor! : throw new InvalidOperationException("El bloque no está disponible y no tiene valor.");

    public static BloqueDePantalla<T> ConValor(T valor)
    {
        ArgumentNullException.ThrowIfNull(valor);
        return new BloqueDePantalla<T>(EstadoDeBloque.Disponible, valor, null);
    }

    public static BloqueDePantalla<T> NoDisponible() => new(EstadoDeBloque.NoDisponible, default, null);

    public static BloqueDePantalla<T> Limitado(int esperaEnSegundos) => new(EstadoDeBloque.Limitado, default, esperaEnSegundos);

    /// <summary>Nunca imprime el dato.</summary>
    public override string ToString() => $"BloqueDePantalla {{ Estado = {Estado} }}";
}

/// <summary>Una página de una tabla (20 filas) y el total que cumple los filtros.</summary>
public sealed record PaginaEnPantalla<T>(IReadOnlyList<T> Elementos, int Pagina, int Tamano, int Total);

/// <summary>La sucursal de una pantalla o de una fila; <see cref="Nombre"/> es <see langword="null"/> si su fuente no respondió.</summary>
public sealed record SucursalEnPantalla(string Codigo, string? Nombre);

/// <summary>Una sucursal que se puede elegir en un filtro, un selector o una ruta.</summary>
public sealed record OpcionDeSucursal(string Codigo, string Nombre);

/// <summary>Título, autor e ISBN de una edición.</summary>
public sealed record FichaEnPantalla(string Titulo, string Autor, string Isbn, bool DadaDeBaja);

/// <summary>Una edición en una fila: sin <see cref="Ficha"/> (el catálogo no responde o no la conoce) la pantalla dice «título no disponible» con un identificador que la distingue.</summary>
public sealed record LibroEnPantalla(Guid EdicionId, FichaEnPantalla? Ficha);

public sealed record TotalesDeStock(int Fisico, int Reservado, int Vendible);

/// <summary>Cómo va la búsqueda de un libro por título, autor o ISBN: sin texto, completa, recortada a las primeras 50 coincidencias (hay que afinarla), sin coincidencias o no disponible.</summary>
public enum EstadoDeLaBusqueda
{
    SinTexto,
    Completa,
    Recortada,
    SinCoincidencias,
    NoDisponible,
}

/// <summary>Cómo terminó una escritura: aplicada, rechazada sin aplicar nada, o sin confirmar porque la respuesta no llegó (PNL-24: ni hecha ni fallida).</summary>
public enum DesenlaceDeEscritura
{
    Aplicada,
    Rechazada,
    SinConfirmar,
}

/// <summary>El motivo de un rechazo, que la Presentación traduce a su mensaje.</summary>
public enum MotivoDeRechazoEnPantalla
{
    DatoInvalido,
    LimiteExcedido,
    NoEncontrado,
    StockInsuficiente,
    ConteoMenorQueReservas,
    SinCambios,
    EdicionNoImpresa,
    EnvioEnConflicto,
    EnvioEnCurso,
    ServicioNoDisponible,
    EstadoDeTrasladoCambiado,
    TrasladoDePedidoNoSeDetiene,
    SucursalDuplicada,
    RutaInvalida,
    Otro,
}

/// <summary>Un pedido que reserva las unidades: solo su número, y <see langword="null"/> es «compra en curso u otro pedido» (PNL-28).</summary>
public sealed record PedidoQueReserva(string? Numero);

/// <summary>Cuántos pedidos reservan las unidades y los que se muestran (hasta 20; ninguno si Pedidos no responde).</summary>
public sealed record PedidosQueReservan(int Total, IReadOnlyList<PedidoQueReserva> Mostrados);

/// <summary>Por qué se rechazó una escritura: su motivo, los campos inválidos, la espera de un límite y, en un conteo, los pedidos que reservan. Nunca dice cuánto stock tiene otra sucursal (PNL-29).</summary>
public sealed record RechazoEnPantalla(MotivoDeRechazoEnPantalla Causa, IReadOnlyList<ErrorDeCampo> Campos, int? EsperaEnSegundos = null, PedidosQueReservan? Pedidos = null);

/// <summary>El resultado de una escritura de una pantalla.</summary>
public sealed record EscrituraEnPantalla<T>
{
    private EscrituraEnPantalla(DesenlaceDeEscritura desenlace, T? valor, RechazoEnPantalla? rechazo)
    {
        Desenlace = desenlace;
        Valor = valor;
        Rechazo = rechazo;
    }

    public DesenlaceDeEscritura Desenlace { get; }

    /// <summary>Lo que quedó, solo cuando <see cref="Desenlace"/> es aplicada.</summary>
    public T? Valor { get; }

    /// <summary>Solo cuando se rechazó.</summary>
    public RechazoEnPantalla? Rechazo { get; }

    public static EscrituraEnPantalla<T> Aplicada(T valor)
    {
        ArgumentNullException.ThrowIfNull(valor);
        return new EscrituraEnPantalla<T>(DesenlaceDeEscritura.Aplicada, valor, null);
    }

    public static EscrituraEnPantalla<T> Rechazada(RechazoEnPantalla rechazo)
    {
        ArgumentNullException.ThrowIfNull(rechazo);
        return new EscrituraEnPantalla<T>(DesenlaceDeEscritura.Rechazada, default, rechazo);
    }

    public static EscrituraEnPantalla<T> SinConfirmar() => new(DesenlaceDeEscritura.SinConfirmar, default, null);

    public override string ToString() => $"EscrituraEnPantalla {{ Desenlace = {Desenlace} }}";
}
