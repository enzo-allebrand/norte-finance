using System.Buffers.Text;
using App.Domain.DTO;
using App.Domain.Exceptions;

namespace App.Application.Services;

// A API faz POST no endpoint informado pelo navegador: só aceita os serviços de push conhecidos, senão
// qualquer usuário faria o servidor chamar endereços internos (SSRF).
public static class InscricaoPushValidador
{
    private const int TamanhoEndpoint = 1000;
    private static readonly string[] HostsExatos = ["fcm.googleapis.com", "jmt17.google.com"];
    private static readonly string[] SufixosPermitidos = [".push.services.mozilla.com", ".push.apple.com", ".notify.windows.com"];

    public static void Validar(InscricaoPushRequestDTO request)
    {
        if (!EndpointPermitido(request.Endpoint))
        {
            throw new RegraNegocioException("Este navegador usa um serviço de notificações não suportado.");
        }

        // Ponto público P-256 não comprimido (65 bytes) e segredo de autenticação (16 bytes).
        if (Decodificar(request.P256dh) is not { Length: 65 } chave || chave[0] != 0x04
            || Decodificar(request.Auth) is not { Length: 16 })
        {
            throw new RegraNegocioException("Inscrição de notificações inválida. Ative novamente neste aparelho.");
        }
    }

    private static bool EndpointPermitido(string? endpoint)
        => endpoint is { Length: > 0 and <= TamanhoEndpoint }
           && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
           && uri.Scheme == Uri.UriSchemeHttps
           && uri.IsDefaultPort
           && uri.UserInfo.Length == 0
           && (HostsExatos.Contains(uri.Host) || SufixosPermitidos.Any(x => uri.Host.EndsWith(x, StringComparison.Ordinal)));

    private static byte[]? Decodificar(string? valor)
    {
        if (valor is not { Length: > 0 and <= 100 })
        {
            return null;
        }

        try
        {
            return Base64Url.DecodeFromChars(valor);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
