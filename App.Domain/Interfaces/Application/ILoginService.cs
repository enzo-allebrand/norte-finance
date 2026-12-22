using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

// Entrada no sistema. O token é emitido pela controller (JwtIssuerOptions.Token) a partir do AuthData
// devolvido; credencial inválida = NaoAutenticadoException.
public interface ILoginService
{
    LoginResultadoDTO Logar(LoginRequestDTO request, string? ip);
}
