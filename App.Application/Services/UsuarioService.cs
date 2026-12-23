using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

public class UsuarioService : IUsuarioService
{
    public const string MensagemEmailEmUso = "Já existe um usuário cadastrado com este e-mail.";

    private readonly IRepositoryBase<Usuario> _usuarioRepository;
    private readonly ILogService _logService;

    public UsuarioService(IRepositoryBase<Usuario> usuarioRepository, ILogService logService)
    {
        _usuarioRepository = usuarioRepository;
        _logService = logService;
    }

    public LoginResultadoDTO Cadastrar(CadastrarUsuarioRequestDTO request, string? ip)
    {
        var nome = request.Nome?.Trim() ?? string.Empty;
        var email = Texto.NormalizarEmail(request.Email);
        var senha = request.Senha ?? string.Empty;

        if (nome.Length == 0)
        {
            throw new RegraNegocioException("Informe seu nome.");
        }

        if (nome.Length > 120)
        {
            throw new RegraNegocioException("O nome deve ter no máximo 120 caracteres.");
        }

        if (email.Length > 180 || !Texto.EmailValido(email))
        {
            throw new RegraNegocioException("Informe um endereço de e-mail válido.");
        }

        if (senha.Length < 6 || senha.Length > 100)
        {
            throw new RegraNegocioException("A senha deve ter entre 6 e 100 caracteres.");
        }

        if (_usuarioRepository.Query(x => x.Email == email).Any())
        {
            throw new RegraNegocioException(MensagemEmailEmUso);
        }

        var usuario = new Usuario
        {
            Nome = nome,
            Email = email,
            SenhaHash = Criptografia.GeraHash(senha),
            DataCriacao = DateTime.Now
        };

        // Conta nova começa sem categorias (sem dados pré-cadastrados): o usuário cria as dele. A de
        // transferência é criada automaticamente na primeira transferência (TransacaoService).
        _usuarioRepository.Insert(usuario);

        var auth = new AuthData(usuario.Id, TipoUsuario.Usuario);
        _logService.InsereLog(auth, $"Cadastrou-se com o e-mail {usuario.Email}.", ip);

        return new LoginResultadoDTO { Auth = auth, Usuario = Mapear(usuario) };
    }

    public UsuarioAutenticadoDTO ObterAutenticado(AuthData auth)
    {
        var usuario = _usuarioRepository.Query(x => x.Id == auth.IdUsuario).FirstOrDefault()
                      ?? throw new NaoAutenticadoException("Sessão inválida ou expirada.");

        return Mapear(usuario);
    }

    public static UsuarioAutenticadoDTO Mapear(Usuario usuario)
        => new() { Id = usuario.Id, Nome = usuario.Nome, Email = usuario.Email };
}
