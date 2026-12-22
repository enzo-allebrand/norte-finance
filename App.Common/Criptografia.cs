using System.Security.Cryptography;
using System.Text;

namespace App.Common;

// Hash de senha com PBKDF2-SHA256 e salt aleatório: "pbkdf2-sha256${iteracoes}${salt}${hash}".
// As iterações ficam no próprio hash: ao aumentar IteracoesPadrao, VerificarHash pede a regravação
// (precisaAtualizar) no próximo login bem-sucedido.
public static class Criptografia
{
    private const string PrefixoPbkdf2 = "pbkdf2-sha256";
    private const int TamanhoSalt = 16;
    private const int TamanhoHash = 32;
    private const int IteracoesPadrao = 210_000;

    public static string GeraHash(string valor)
    {
        var salt = RandomNumberGenerator.GetBytes(TamanhoSalt);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(valor),
            salt,
            IteracoesPadrao,
            HashAlgorithmName.SHA256,
            TamanhoHash);

        return $"{PrefixoPbkdf2}${IteracoesPadrao}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool VerificarHash(string valorPlano, string hashArmazenado, out bool precisaAtualizar)
    {
        precisaAtualizar = false;

        if (string.IsNullOrEmpty(valorPlano) || string.IsNullOrEmpty(hashArmazenado)
            || !hashArmazenado.StartsWith(PrefixoPbkdf2 + "$", StringComparison.Ordinal))
        {
            return false;
        }

        var partes = hashArmazenado.Split('$');
        if (partes.Length != 4 || !int.TryParse(partes[1], out var iteracoes) || iteracoes <= 0)
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(partes[2]);
            var hashEsperado = Convert.FromBase64String(partes[3]);
            var hashCalculado = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(valorPlano),
                salt,
                iteracoes,
                HashAlgorithmName.SHA256,
                hashEsperado.Length);

            // Comparação em tempo constante (não vaza por tempo quantos bytes conferem).
            var valido = CryptographicOperations.FixedTimeEquals(hashCalculado, hashEsperado);
            precisaAtualizar = valido && iteracoes < IteracoesPadrao;
            return valido;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
