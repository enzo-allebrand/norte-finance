using System.Net.Mail;

namespace App.Common;

public static class Texto
{
    // Corta o texto no tamanho máximo da coluna (null continua null).
    public static string? Limitar(string? texto, int tamanho)
        => texto is null || texto.Length <= tamanho ? texto : texto[..tamanho];

    // Trim e minúsculas: o e-mail é o login e é único sem diferenciar caixa.
    public static string NormalizarEmail(string? email)
        => (email ?? string.Empty).Trim().ToLowerInvariant();

    // Formato básico de e-mail (local@dominio.tld), sem espaços nem nome de exibição.
    public static bool EmailValido(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        try
        {
            var endereco = new MailAddress(email);
            return endereco.Address == email && endereco.Host.Contains('.');
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
