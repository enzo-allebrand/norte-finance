namespace App.Domain.DTO.Auth;

// Resultado do login: a controller emite o token a partir do Auth e devolve o Usuario.
public class LoginResultadoDTO
{
    // Null = senha certa, mas o e-mail ainda não foi confirmado (um código novo foi enviado).
    public AuthData? Auth { get; set; }
    public UsuarioAutenticadoDTO Usuario { get; set; } = null!;
}
