namespace App.Domain.DTO.Auth;

// Resultado do login/cadastro: a controller emite o token a partir do Auth e devolve o Usuario.
public class LoginResultadoDTO
{
    public AuthData Auth { get; set; } = null!;
    public UsuarioAutenticadoDTO Usuario { get; set; } = null!;
}
