namespace App.Domain.Entities;

// Aparelho (navegador) que recebe notificações. O endpoint é único: se outra pessoa entrar no mesmo
// navegador e ativar as notificações, a inscrição passa para ela.
public class InscricaoPush
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public string Endpoint { get; set; } = string.Empty;

    // Chaves públicas do navegador (base64url) usadas para cifrar a mensagem.
    public string P256dh { get; set; } = string.Empty;
    public string Auth { get; set; } = string.Empty;
    public DateTime DataCriacao { get; set; }
}
