namespace App.Infrastructure.Push;

// Seção "WebPush": par de chaves VAPID (base64url) que identifica este servidor nos serviços de push.
// Trocar as chaves invalida as inscrições existentes (cada aparelho precisa ativar de novo).
public class WebPushOptions
{
    public const string SecaoConfiguracao = "WebPush";

    public string? PublicKey { get; set; }
    public string? PrivateKey { get; set; }

    // Contato do responsável: "https://..." ou "mailto:..." (a Apple recusa sem ele).
    public string? Subject { get; set; }

    public bool Vazia
        => string.IsNullOrWhiteSpace(PublicKey) && string.IsNullOrWhiteSpace(PrivateKey);
}
