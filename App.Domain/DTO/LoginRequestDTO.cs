namespace App.Domain.DTO;

public class LoginRequestDTO
{
    public string? Email { get; set; }
    public string? Senha { get; set; }

    // Sessão com teto fixo (Jwt:ManterConectadoHoras) e cookie persistente no navegador.
    public bool ManterConectado { get; set; }
}
