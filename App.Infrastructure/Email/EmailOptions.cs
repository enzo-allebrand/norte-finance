using System.Diagnostics.CodeAnalysis;

namespace App.Infrastructure.Email;

// Seção "Email" (Email__Usuario, Email__Senha... no .env). Padrão: Gmail com senha de app.
public class EmailOptions
{
    public const string SecaoConfiguracao = "Email";

    public string Smtp { get; set; } = "smtp.gmail.com";
    public int Porta { get; set; } = 587;
    public string? Usuario { get; set; }
    public string? Senha { get; set; }

    // Endereço do remetente, quando for diferente do usuário do SMTP.
    public string? Remetente { get; set; }

    [MemberNotNullWhen(true, nameof(Usuario), nameof(Senha))]
    public bool Configurado => !string.IsNullOrWhiteSpace(Usuario) && !string.IsNullOrWhiteSpace(Senha);
}
