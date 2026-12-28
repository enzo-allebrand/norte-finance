using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Entrada no sistema: valida e-mail/senha e devolve o AuthData para a controller emitir o token.
// Mesma mensagem para e-mail inexistente e senha errada (não revela quais e-mails têm cadastro).
public class LoginService : ILoginService
{
    public const string MensagemCredenciaisInvalidas = "E-mail ou senha inválidos.";

    private static readonly Lazy<string> HashFicticio = new(() => Criptografia.GeraHash(Guid.NewGuid().ToString()));

    private readonly IRepositoryBase<Usuario> _usuarioRepository;
    private readonly ICodigoVerificacaoService _codigoService;
    private readonly ILogService _logService;

    public LoginService(IRepositoryBase<Usuario> usuarioRepository, ICodigoVerificacaoService codigoService, ILogService logService)
    {
        _usuarioRepository = usuarioRepository;
        _codigoService = codigoService;
        _logService = logService;
    }

    public async Task<LoginResultadoDTO> Logar(LoginRequestDTO request, string? ip, CancellationToken cancellationToken)
    {
        var email = Texto.NormalizarEmail(request.Email);
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(request.Senha))
        {
            throw new NaoAutenticadoException(MensagemCredenciaisInvalidas);
        }

        var usuario = _usuarioRepository.Query(x => x.Email == email).FirstOrDefault();
        if (usuario is null)
        {
            // Mesmo custo de uma senha errada: o tempo de resposta não revela se o e-mail existe.
            Criptografia.VerificarHash(request.Senha, HashFicticio.Value, out _);
            throw new NaoAutenticadoException(MensagemCredenciaisInvalidas);
        }

        if (!Criptografia.VerificarHash(request.Senha, usuario.SenhaHash, out var precisaAtualizarHash))
        {
            _logService.InsereLog(null, "Login recusado: senha inválida.", ip, usuarioAlvoId: usuario.Id);
            throw new NaoAutenticadoException(MensagemCredenciaisInvalidas);
        }

        // Hash com menos iterações que o padrão atual: regrava com a senha que acabou de conferir.
        if (precisaAtualizarHash)
        {
            var rastreado = _usuarioRepository.FindById(usuario.Id);
            if (rastreado is not null)
            {
                rastreado.SenhaHash = Criptografia.GeraHash(request.Senha);
                _usuarioRepository.Update(rastreado);
            }
        }

        if (!usuario.EmailConfirmado)
        {
            await _codigoService.Enviar(usuario, FinalidadeCodigo.ConfirmarEmail, cancellationToken);
            return new LoginResultadoDTO { Usuario = UsuarioService.Mapear(usuario) };
        }

        var auth = UsuarioService.CriarAuth(usuario);
        _logService.InsereLog(auth, request.ManterConectado ? "Login realizado (mantenha-me conectado)." : "Login realizado.", ip);

        return new LoginResultadoDTO
        {
            Auth = auth,
            Usuario = UsuarioService.Mapear(usuario)
        };
    }
}
