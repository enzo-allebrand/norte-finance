namespace App.Common;

// Regras dos valores monetários (colunas numeric(12,2)).
public static class Valores
{
    public const decimal Maximo = 9_999_999_999.99m;

    public static bool TemAteDuasCasas(decimal valor)
        => decimal.Round(valor, 2) == valor;

    public static bool DentroDoLimite(decimal valor)
        => Math.Abs(valor) <= Maximo;

    public static string FormatarReais(decimal valor)
        => valor.ToString("C", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
}
