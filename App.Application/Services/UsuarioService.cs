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

    // Categorias criadas junto com a conta do usuário (mesmas do sistema anterior).
    public static readonly IReadOnlyList<(string Descricao, TipoCategoria Tipo)> CategoriasPadrao =
    [
        ("Salário", TipoCategoria.Receita),
        ("Freelance", TipoCategoria.Receita),
        ("Alimentação", TipoCategoria.Despesa),
        ("Moradia", TipoCategoria.Despesa),
        ("Transporte", TipoCategoria.Despesa),
        ("Lazer", TipoCategoria.Despesa),
        (CategoriaService.DescricaoTransferencia, TipoCategoria.Ambos)
    ];

    private readonly IRepositoryBase<Usuario> _usuarioRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;

    public UsuarioService(
        IRepositoryBase<Usuario> usuarioRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        IUnitOfWork unitOfWork,
        ILogService logService)
    {
        _usuarioRepository = usuarioRepository;
        _categoriaRepository = categoriaRepository;
        _unitOfWork = unitOfWork;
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

        // Usuário e categorias padrão juntos: sem categorias o primeiro lançamento não teria onde cair.
        _unitOfWork.ExecuteInTransaction(() =>
        {
            _usuarioRepository.Insert(usuario);
            _categoriaRepository.InsertRange(CategoriasPadrao.Select(x => new Categoria
            {
                Descricao = x.Descricao,
                Tipo = x.Tipo,
                UsuarioId = usuario.Id
            }).ToList());
        });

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
