namespace App.Domain.Entities;

// Titular das finanças. O e-mail (sempre em minúsculas) é o login e é único.
public class Usuario
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string SenhaHash { get; set; } = string.Empty;
    public DateTime DataCriacao { get; set; }

    // Só entra no sistema depois de informar o código enviado ao e-mail.
    public bool EmailConfirmado { get; set; }

    // Vai no token; mudar (troca de senha) encerra as sessões abertas.
    public int VersaoSessao { get; set; }

    // xmin: duas trocas de senha (ou um cadastro refeito durante a confirmação) não sobrescrevem uma à outra.
    public uint Versao { get; set; }
}
