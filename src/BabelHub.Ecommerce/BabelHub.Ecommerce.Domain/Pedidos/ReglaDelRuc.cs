namespace BabelHub.Ecommerce.Domain.Pedidos;

/// <summary>El RUC válido de <c>ecommerce-comprobantes</c> §5: 11 dígitos que empiezan con 10, 15, 16, 17 o 20 y con dígito verificador correcto (módulo 11).</summary>
public static class ReglaDelRuc
{
    private static readonly string[] Prefijos = ["10", "15", "16", "17", "20"];

    private static readonly int[] Pesos = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];

    public static bool EsValido(string? ruc)
    {
        if (ruc is not { Length: 11 } || !ruc.All(char.IsAsciiDigit) || !Prefijos.Contains(ruc[..2]))
        {
            return false;
        }

        var suma = 0;
        for (var i = 0; i < Pesos.Length; i++)
        {
            suma += (ruc[i] - '0') * Pesos[i];
        }

        // 11 menos el resto; 10 se escribe 0 y 11 se escribe 1.
        var verificador = (11 - (suma % 11)) % 10;
        return ruc[10] - '0' == verificador;
    }
}
