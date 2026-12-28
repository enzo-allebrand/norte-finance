using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

// Entrada no sistema. O token é emitido pela controller (JwtIssuerOptions.Token) a partir do AuthData
// devolvido; credencial inválida = NaoAutenticadoException. E-mail não confirmado: Auth null e um código novo enviado.
public interface ILoginService
{
    Task<LoginResultadoDTO> Logar(LoginRequestDTO request, string? ip, CancellationToken cancellationToken);
}
