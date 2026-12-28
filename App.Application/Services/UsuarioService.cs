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

    // Por rede e e-mail em 24 horas. Menores que os limites por conta, para sobrar para o dono do e-mail.
    private const int MaximoPedidosRecuperacao = 5;
    private const int MaximoTentativasRedefinir = 10;

    private readonly IRepositoryBase<Usuario> _usuarioRepository;
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly ICodigoVerificacaoService _codigoService;
    private readonly IContaService _contaService;
    private readonly ICategoriaService _categoriaService;
    private readonly IRepositoryBase<InscricaoPush> _inscricaoRepository;
    private readonly IFilaRecuperacaoSenha _filaRecuperacao;
    private readonly LimiteSolicitante _limite;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;

    public UsuarioService(
        IRepositoryBase<Usuario> usuarioRepository,
        IRepositoryBase<Conta> contaRepository,
        ICodigoVerificacaoService codigoService,
        IContaService contaService,
        ICategoriaService categoriaService,
        IRepositoryBase<InscricaoPush> inscricaoRepository,
        IFilaRecuperacaoSenha filaRecuperacao,
        LimiteSolicitante limite,
        IUnitOfWork unitOfWork,
        ILogService logService)
    {
        _usuarioRepository = usuarioRepository;
        _contaRepository = contaRepository;
        _codigoService = codigoService;
        _contaService = contaService;
        _categoriaService = categoriaService;
        _inscricaoRepository = inscricaoRepository;
        _filaRecuperacao = filaRecuperacao;
        _limite = limite;
        _unitOfWork = unitOfWork;
        _logService = logService;
    }

    public async Task Cadastrar(CadastrarUsuarioRequestDTO request, string? ip, CancellationToken cancellationToken)
    {
        var nome = request.Nome?.Trim() ?? string.Empty;
        var email = Texto.NormalizarEmail(request.Email);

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

        var senha = ValidarSenha(request.Senha);
        var usuario = BuscarPorEmail(email);
        if (usuario is { EmailConfirmado: true })
        {
            throw new RegraNegocioException(MensagemEmailEmUso);
        }

        // Cadastro nunca confirmado: quem está cadastrando agora assume (o anterior não provou ser dono do e-mail).
        var novo = usuario is null;
        usuario ??= new Usuario { Email = email, DataCriacao = DateTime.Now };
        usuario.Nome = nome;
        usuario.SenhaHash = Criptografia.GeraHash(senha);

        if (novo)
        {
            _usuarioRepository.Insert(usuario);
        }
        else
        {
            _usuarioRepository.Update(usuario);
        }

        _logService.InsereLog(null, $"Cadastro com o e-mail {usuario.Email}, aguardando confirmação.", ip, usuarioAlvoId: usuario.Id);
        await _codigoService.Enviar(usuario, FinalidadeCodigo.ConfirmarEmail, cancellationToken);
    }

    public LoginResultadoDTO ConfirmarEmail(ConfirmarEmailRequestDTO request, string? ip)
    {
        var usuario = BuscarPorEmail(Texto.NormalizarEmail(request.Email));

        // Sem a senha certa o código não é nem conferido: um cadastro refeito por outra pessoa no meio do
        // caminho não é confirmado pelo dono do e-mail.
        if (usuario is null || usuario.EmailConfirmado
                            || !Criptografia.VerificarHash(request.Senha ?? string.Empty, usuario.SenhaHash, out _))
        {
            throw new RegraNegocioException(CodigoVerificacaoService.MensagemCodigoInvalido);
        }

        _codigoService.Validar(usuario.Id, FinalidadeCodigo.ConfirmarEmail, request.Codigo);

        usuario.EmailConfirmado = true;
        _usuarioRepository.Update(usuario);

        var auth = CriarAuth(usuario);
        _logService.InsereLog(auth, "Confirmou o e-mail do cadastro.", ip);
        return new LoginResultadoDTO { Auth = auth, Usuario = Mapear(usuario) };
    }

    public void SolicitarRecuperacao(string? email, string? ip)
    {
        var normalizado = Texto.NormalizarEmail(email);
        if (normalizado.Length > 180 || !Texto.EmailValido(normalizado))
        {
            throw new RegraNegocioException("Informe um endereço de e-mail válido.");
        }

        // Nada aqui depende de existir cadastro: a resposta não pode revelar.
        if (!_limite.Permitir("recuperar", normalizado, ip, MaximoPedidosRecuperacao))
        {
            throw new RegraNegocioException("Muitos pedidos de código para este e-mail. Tente novamente amanhã.");
        }

        if (!_filaRecuperacao.Enfileirar(new PedidoRecuperacao(normalizado, ip)))
        {
            throw new RegraNegocioException("Não foi possível enviar o e-mail agora. Tente novamente em instantes.");
        }
    }

    public async Task EnviarRecuperacao(PedidoRecuperacao pedido, CancellationToken cancellationToken)
    {
        var usuario = BuscarPorEmail(pedido.Email);
        if (usuario is null)
        {
            return;
        }

        _logService.InsereLog(null, "Pediu a recuperação de senha.", pedido.Ip, usuarioAlvoId: usuario.Id);
        try
        {
            await _codigoService.Enviar(usuario, FinalidadeCodigo.RecuperarSenha, cancellationToken);
        }
        catch (RegraNegocioException ex)
        {
            // Limite diário da conta ou falha do SMTP: a resposta já foi dada, fica no log.
            _logService.InsereLog(null, $"Código de recuperação não enviado: {ex.Message}", pedido.Ip, usuarioAlvoId: usuario.Id);
        }
    }

    public void RedefinirSenha(RedefinirSenhaRequestDTO request, string? ip)
    {
        // Antes do código, para uma senha curta não gastar tentativa.
        var senha = ValidarSenha(request.NovaSenha);
        var email = Texto.NormalizarEmail(request.Email);
        if (!_limite.Permitir("redefinir", email, ip, MaximoTentativasRedefinir))
        {
            throw new RegraNegocioException("Muitas tentativas para este e-mail. Tente novamente amanhã.");
        }

        var usuario = BuscarPorEmail(email)
                      ?? throw new RegraNegocioException(CodigoVerificacaoService.MensagemCodigoInvalido);

        _codigoService.Validar(usuario.Id, FinalidadeCodigo.RecuperarSenha, request.Codigo);

        // O código chegou no e-mail, então ele também fica confirmado.
        usuario.EmailConfirmado = true;
        TrocarSenha(usuario, senha, endpointMantido: null);
        _logService.InsereLog(null, "Redefiniu a senha com o código do e-mail.", ip, usuarioAlvoId: usuario.Id);
    }

    public AuthData AlterarSenha(AlterarSenhaRequestDTO request, AuthData auth, string? ip)
    {
        var usuario = BuscarPorId(auth);
        if (!Criptografia.VerificarHash(request.SenhaAtual ?? string.Empty, usuario.SenhaHash, out _))
        {
            throw new RegraNegocioException("A senha atual não confere.");
        }

        TrocarSenha(usuario, ValidarSenha(request.NovaSenha), request.EndpointAtual);
        _logService.InsereLog(auth, "Alterou a senha.", ip);

        // Mantém o teto do "Mantenha-me conectado" desta sessão.
        var novo = CriarAuth(usuario);
        novo.SessaoExpiraEm = auth.SessaoExpiraEm;
        return novo;
    }

    public UsuarioAutenticadoDTO ObterAutenticado(AuthData auth)
    {
        var dto = Mapear(BuscarPorId(auth));
        dto.PrimeiroAcesso = !_contaRepository.Query(x => x.UsuarioId == auth.IdUsuario).Any();
        return dto;
    }

    public void ConcluirPrimeiroAcesso(PrimeiroAcessoRequestDTO request, AuthData auth, string? ip)
    {
        var contas = request.Contas ?? [];
        var categorias = request.Categorias ?? [];
        if (contas.Count == 0 || categorias.Count == 0)
        {
            throw new RegraNegocioException("Informe ao menos uma conta e uma categoria.");
        }

        if (contas.Count > 20 || categorias.Count > 50)
        {
            throw new RegraNegocioException("Cadastre no máximo 20 contas e 50 categorias por vez.");
        }

        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            // Nome que já existe é pulado: repetir o envio não duplica.
            var nomesContas = _contaService.Listar(auth).Select(x => x.Descricao).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var conta in contas.Where(x => nomesContas.Add(x.Descricao?.Trim() ?? string.Empty)))
            {
                _contaService.Incluir(conta, auth, ip);
            }

            var nomesCategorias = _categoriaService.Listar(auth).Select(x => x.Descricao).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var categoria in categorias.Where(x => nomesCategorias.Add(x.Descricao?.Trim() ?? string.Empty)))
            {
                _categoriaService.Incluir(categoria, auth, ip);
            }
        });
    }

    public static AuthData CriarAuth(Usuario usuario)
        => new(usuario.Id, TipoUsuario.Usuario) { VersaoSessao = usuario.VersaoSessao };

    public static UsuarioAutenticadoDTO Mapear(Usuario usuario)
        => new() { Id = usuario.Id, Nome = usuario.Nome, Email = usuario.Email };

    // Os outros aparelhos perdem a sessão e as notificações.
    private void TrocarSenha(Usuario usuario, string senha, string? endpointMantido)
    {
        usuario.SenhaHash = Criptografia.GeraHash(senha);
        usuario.VersaoSessao++;
        _unitOfWork.ExecuteExclusivo(usuario.Id, () =>
        {
            _usuarioRepository.Update(usuario);
            var inscricoes = _inscricaoRepository.Query(x => x.UsuarioId == usuario.Id && x.Endpoint != endpointMantido).ToList();
            if (inscricoes.Count > 0)
            {
                _inscricaoRepository.RemoveRange(inscricoes);
            }
        });
    }

    private static string ValidarSenha(string? senha)
        => senha is { Length: >= 6 and <= 100 }
            ? senha
            : throw new RegraNegocioException("A senha deve ter entre 6 e 100 caracteres.");

    private Usuario? BuscarPorEmail(string email)
        => _usuarioRepository.Query(x => x.Email == email).FirstOrDefault();

    private Usuario BuscarPorId(AuthData auth)
        => _usuarioRepository.Query(x => x.Id == auth.IdUsuario).FirstOrDefault()
           ?? throw new NaoAutenticadoException("Sessão inválida ou expirada.");
}
