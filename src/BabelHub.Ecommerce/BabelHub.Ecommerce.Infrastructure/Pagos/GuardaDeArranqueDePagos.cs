using System.Text.RegularExpressions;

namespace BabelHub.Ecommerce.Infrastructure.Pagos;

/// <summary>Se rechaza el arranque: el mensaje nombra la variable y el motivo (enumerado), nunca un valor secreto (PAG-12).</summary>
public sealed class ConfiguracionDePagosInvalidaException : InvalidOperationException
{
    public ConfiguracionDePagosInvalidaException(string mensaje)
        : base(mensaje)
    {
    }

    public ConfiguracionDePagosInvalidaException()
    {
    }

    public ConfiguracionDePagosInvalidaException(string mensaje, Exception interna)
        : base(mensaje, interna)
    {
    }
}

/// <summary>
/// Lo que decide el arranque del módulo <c>Pagos</c>: la pasarela elegida, el entorno, si el modo prohíbe llamadas reales (<c>Restauracion</c> y <c>Ensayo</c>) y si el adaptador que se va a registrar es el nulo, si hay un
/// módulo Pedidos, y los secretos. Los secretos no se imprimen: el texto del registro no los repite.
/// </summary>
public sealed record OpcionesDeArranqueDePagos(
    string? Pasarela,
    string Entorno,
    bool SinLlamadasReales,
    bool PasarelaEsNula,
    bool PedidosDisponible,
    [property: System.Text.Json.Serialization.JsonIgnore] string? LlavePrivada,
    [property: System.Text.Json.Serialization.JsonIgnore] string? ClaveDeIntentos,
    [property: System.Text.Json.Serialization.JsonIgnore] string? ClaveDeIntentosAnterior,
    string? LlavePublica = null,
    string? Ambiente = null)
{
    public override string ToString() => $"OpcionesDeArranqueDePagos {{ Pasarela = {Pasarela}, Entorno = {Entorno} }}";
}

/// <summary>
/// La guarda de arranque de Pagos (PAG-12, PAG-34, AC-PAG-10, AC-PAG-30; D05, D14): la lista blanca por entorno decide qué pasarela y qué llave se aceptan. <c>ninguna</c> (sin pasarela: no se cobra nada y la pantalla dice que el pago en
/// línea estará disponible pronto, DD-110) solo en <c>Development</c>, <c>Test</c> y <c>Staging</c>, sin llave y con el adaptador nulo. <c>simulador</c> solo en <c>Development</c>, <c>Test</c> y
/// <c>Staging</c> (el entorno de revisión de la tienda, que no cobra nada); <c>sk_test_</c> solo en <c>Development</c> y <c>Test</c>; <c>sk_live_</c> solo en <c>Production</c>; cualquier otro entorno rechaza el
/// simulador y toda credencial, y <c>Staging</c> rechaza además toda credencial (no hay un adaptador real en revisión). <c>mercadopago</c> exige Pedidos, la llave pública, el Access Token (llave privada), el ambiente declarado (<c>pruebas</c> solo en <c>Development</c> y <c>Test</c>, <c>produccion</c> solo en <c>Production</c>, PAG-62) y la clave de intentos; los secretos no pueden faltar, ser
/// cortos ni repetirse, y con un modo que prohíbe llamadas reales el adaptador es el nulo. Una variable ausente falla el arranque: no hay valor por defecto que cobre.
/// </summary>
public static class GuardaDeArranqueDePagos
{
    public const string VariablePasarela = "Pagos:Pasarela";
    public const string VariableLlavePrivada = "BABELHUB__Pagos__LlavePrivada";
    public const string VariableClaveDeIntentos = "BABELHUB__Pagos__ClaveDeIntentos";
    public const string VariableClaveDeIntentosAnterior = "BABELHUB__Pagos__ClaveDeIntentosAnterior";
    public const string VariableLlavePublica = "BABELHUB__Pagos__LlavePublica";
    public const string VariableAmbiente = "BABELHUB__Pagos__Ambiente";

    public const string AmbientePruebas = "pruebas";
    public const string AmbienteProduccion = "produccion";

    public const string Simulador = "simulador";
    public const string MercadoPago = "mercadopago";

    /// <summary>Sin pasarela (DD-110): el cobro está cerrado.</summary>
    public const string Ninguna = "ninguna";

    public const int LargoMinimoDeLaClaveDeIntentos = 32;

    // Las formas que observó la spike (anexo §9): la Public Key es `APP_USR-`/`TEST-` más un UUID; el Access Token es `APP_USR-<dígitos>-<mmddhh>-<hex>-<dígitos>`.
    private const string FormaDeLaLlavePublica = "^(APP_USR|TEST)-[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$";
    private const string FormaDelAccessToken = "^(APP_USR|TEST)-[0-9]+-[0-9]{6}-[0-9a-fA-F]{32}-[0-9]+$";
    public const int LargoMinimoDeLaLlavePrivada = 16;

    /// <summary>Los entornos donde la pasarela simulada (o ninguna, DD-110) puede correr: los de desarrollo y pruebas y <c>Staging</c>, el entorno de revisión de la tienda (PAG-34). <c>Production</c> y cualquier otro nombre quedan fuera.</summary>
    public static bool AdmiteElSimulador(string? entorno) =>
        entorno is not null && (entorno.Equals("Development", StringComparison.OrdinalIgnoreCase) || entorno.Equals("Test", StringComparison.OrdinalIgnoreCase) || entorno.Equals("Staging", StringComparison.OrdinalIgnoreCase));

    public static void Exigir(OpcionesDeArranqueDePagos opciones)
    {
        ArgumentNullException.ThrowIfNull(opciones);

        if (opciones.Pasarela is not (Ninguna or Simulador or MercadoPago))
        {
            throw Rechazo(VariablePasarela, "ausente o desconocida: solo «ninguna», «simulador» o «mercadopago»");
        }

        var entorno = opciones.Entorno ?? string.Empty;
        var esDePruebas = entorno.Equals("Development", StringComparison.OrdinalIgnoreCase) || entorno.Equals("Test", StringComparison.OrdinalIgnoreCase);
        var esProduccion = entorno.Equals("Production", StringComparison.OrdinalIgnoreCase);

        Secreto(VariableClaveDeIntentos, opciones.ClaveDeIntentos, LargoMinimoDeLaClaveDeIntentos);
        if (opciones.ClaveDeIntentosAnterior is not null)
        {
            Secreto(VariableClaveDeIntentosAnterior, opciones.ClaveDeIntentosAnterior, LargoMinimoDeLaClaveDeIntentos);
        }

        // Un modo que prohíbe llamadas reales (Restauracion y Ensayo) solo admite el adaptador nulo: ninguna llamada a un proveedor, así que no se exige la llave, su prefijo, Pedidos ni un entorno de pruebas (PAG-12).
        if (opciones.SinLlamadasReales)
        {
            if (!opciones.PasarelaEsNula)
            {
                throw Rechazo(VariablePasarela, "en Restauracion y Ensayo solo se acepta el adaptador nulo de la pasarela");
            }

            return;
        }

        if (opciones.Pasarela == Ninguna)
        {
            SinPasarela(opciones, entorno);
        }
        else if (opciones.Pasarela == Simulador)
        {
            if (!AdmiteElSimulador(entorno))
            {
                throw Rechazo(VariablePasarela, "«simulador» solo se acepta en Development, Test y Staging");
            }
        }
        else
        {
            if (!opciones.PedidosDisponible)
            {
                throw Rechazo(VariablePasarela, "«mercadopago» exige el módulo Pedidos");
            }

            Secreto(VariableLlavePrivada, opciones.LlavePrivada, LargoMinimoDeLaLlavePrivada);
            Secreto(VariableLlavePublica, opciones.LlavePublica, LargoMinimoDeLaLlavePrivada);
            AmbienteSegunElEntorno(opciones.Ambiente, esDePruebas, esProduccion);

            // La llave pública sale en el HTML de cada cliente (PAG-62): si se intercambiaron las dos, el Access Token quedaría expuesto. Ni se repiten entre sí ni con una clave de intentos, y cada una tiene la forma de lo que es.
            if (string.Equals(opciones.LlavePublica, opciones.LlavePrivada, StringComparison.Ordinal)
                || string.Equals(opciones.LlavePublica, opciones.ClaveDeIntentos, StringComparison.Ordinal)
                || (opciones.ClaveDeIntentosAnterior is not null && string.Equals(opciones.LlavePublica, opciones.ClaveDeIntentosAnterior, StringComparison.Ordinal)))
            {
                throw Rechazo(VariableLlavePublica, "no puede repetir el Access Token ni una clave de intentos");
            }

            if (Regex.IsMatch(opciones.LlavePublica!, FormaDelAccessToken, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250)))
            {
                throw Rechazo(VariableLlavePublica, "tiene la forma del Access Token (¿se intercambiaron?): la llave pública llega al navegador");
            }

            if (Regex.IsMatch(opciones.LlavePrivada!, FormaDeLaLlavePublica, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250)))
            {
                throw Rechazo(VariableLlavePrivada, "tiene la forma de la llave pública (¿se intercambiaron?)");
            }
            if (string.Equals(opciones.LlavePrivada, opciones.ClaveDeIntentos, StringComparison.Ordinal)
                || (opciones.ClaveDeIntentosAnterior is not null && (string.Equals(opciones.LlavePrivada, opciones.ClaveDeIntentosAnterior, StringComparison.Ordinal))))
            {
                throw Rechazo(VariableLlavePrivada, "no puede repetir una clave de intentos");
            }
        }

        if (opciones.ClaveDeIntentosAnterior is not null && string.Equals(opciones.ClaveDeIntentos, opciones.ClaveDeIntentosAnterior, StringComparison.Ordinal))
        {
            throw Rechazo(VariableClaveDeIntentosAnterior, "no puede repetir la clave actual");
        }

        if (opciones.SinLlamadasReales && !opciones.PasarelaEsNula)
        {
            throw Rechazo(VariablePasarela, "en Restauracion y Ensayo solo se acepta el adaptador nulo de la pasarela");
        }
    }

    /// <summary>Sin pasarela: los mismos entornos que el simulador, sin ninguna llave (sería un secreto sin uso) y con el adaptador nulo (ninguna llamada a un proveedor).</summary>
    private static void SinPasarela(OpcionesDeArranqueDePagos opciones, string entorno)
    {
        if (!AdmiteElSimulador(entorno))
        {
            throw Rechazo(VariablePasarela, "«ninguna» solo se acepta en Development, Test y Staging");
        }

        if (opciones.LlavePrivada is not null || opciones.LlavePublica is not null)
        {
            throw Rechazo(opciones.LlavePrivada is not null ? VariableLlavePrivada : VariableLlavePublica, "sin pasarela («ninguna») no se admite ninguna credencial");
        }

        if (!opciones.PasarelaEsNula)
        {
            throw Rechazo(VariablePasarela, "«ninguna» solo admite el adaptador nulo de la pasarela");
        }
    }

    /// <summary>
    /// El ambiente declarado decide qué credenciales se aceptan (PAG-62, D30): <c>pruebas</c> solo en Development y Test, <c>produccion</c> solo en Production; en Staging y en cualquier otro entorno, ninguno. Los prefijos de las
    /// credenciales no distinguen pruebas de producción (las de prueba de Perú también empiezan con <c>APP_USR-</c>), por eso el ambiente se declara y, antes del primer cobro, se comprueba contra la cuenta (AC-PAG-62).
    /// </summary>
    private static void AmbienteSegunElEntorno(string? ambiente, bool esDePruebas, bool esProduccion)
    {
        if (ambiente is not (AmbientePruebas or AmbienteProduccion))
        {
            throw Rechazo(VariableAmbiente, "ausente o desconocido: solo «pruebas» o «produccion»");
        }

        if (ambiente == AmbientePruebas && !esDePruebas)
        {
            throw Rechazo(VariableAmbiente, "«pruebas» solo se acepta en Development y Test");
        }

        if (ambiente == AmbienteProduccion && !esProduccion)
        {
            throw Rechazo(VariableAmbiente, "«produccion» solo se acepta en Production");
        }
    }

    private static void Secreto(string variable, string? valor, int largoMinimo)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw Rechazo(variable, "ausente");
        }

        if (valor.Length < largoMinimo)
        {
            throw Rechazo(variable, $"demasiado corta (mínimo {largoMinimo} caracteres)");
        }
    }

    private static ConfiguracionDePagosInvalidaException Rechazo(string variable, string motivo) =>
        new($"Configuración de Pagos inválida: {variable} {motivo}.");
}
