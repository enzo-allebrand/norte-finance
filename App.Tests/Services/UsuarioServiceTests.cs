using App.Application.Services;
using App.Common;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class UsuarioServiceTests
{
    private const string Senha = "segredo123";

    private readonly RepositorioFake<Usuario> _usuarios = new();
    private readonly RepositorioFake<CodigoVerificacao> _codigos = new();
    private readonly EmailFake _email = new();
    private readonly Cenario _cenario = new();
    private readonly RepositorioFake<InscricaoPush> _inscricoes = new();
    private readonly FilaRecuperacaoSenha _fila = new();
    private readonly UsuarioService _service;

    public UsuarioServiceTests()
    {
        var log = Substitute.For<ILogService>();
        var uow = MockHelper.CriarUnitOfWork();
        var transacoes = new TransacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, uow, log);
        _service = new UsuarioService(_usuarios, _cenario.Contas, new CodigoVerificacaoService(_codigos, _email),
            new ContaService(_cenario.Contas, _cenario.Transacoes, _cenario.Fixos, transacoes, MockHelper.CriarUnitOfWork(), log),
            new CategoriaService(_cenario.Categorias, _cenario.Transacoes, _cenario.Fixos, _cenario.ContasPagar, new RepositorioFake<Orcamento>(), log),
            _inscricoes, _fila, new LimiteSolicitante(), uow, log);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static CadastrarUsuarioRequestDTO Cadastro(string email = "Enzo@Email.com ", string senha = Senha)
        => new() { Nome = " Enzo Allebrand ", Email = email, Senha = senha };

    private ConfirmarEmailRequestDTO Confirmacao(string senha = Senha)
        => new() { Email = "enzo@email.com", Codigo = _email.UltimoCodigo, Senha = senha };

    private async Task<Usuario> CadastrarEConfirmar()
    {
        await _service.Cadastrar(Cadastro(), null, Token);
        _service.ConfirmarEmail(Confirmacao(), null);
        return _usuarios.Dados.Single();
    }

    [Fact]
    public async Task Cadastrar_NormalizaEmailGuardaHashEFicaPendente()
    {
        await _service.Cadastrar(Cadastro(), null, Token);

        var usuario = Assert.Single(_usuarios.Dados);
        Assert.Equal("enzo@email.com", usuario.Email);
        Assert.Equal("Enzo Allebrand", usuario.Nome);
        Assert.True(Criptografia.VerificarHash(Senha, usuario.SenhaHash, out _));
        Assert.False(usuario.EmailConfirmado);
        Assert.Equal("enzo@email.com", Assert.Single(_email.Enviados).Destinatario);
    }

    [Fact]
    public async Task ConfirmarEmail_CodigoCerto_AbreSessao()
    {
        await _service.Cadastrar(Cadastro(), null, Token);

        var resultado = _service.ConfirmarEmail(Confirmacao(), null);

        Assert.True(_usuarios.Dados.Single().EmailConfirmado);
        Assert.Equal(_usuarios.Dados.Single().Id, resultado.Auth!.IdUsuario);
    }

    [Fact]
    public async Task ConfirmarEmail_SenhaDeOutroCadastro_NaoConfirma()
    {
        // Alguém refez o cadastro com o e-mail da pessoa e outra senha.
        await _service.Cadastrar(Cadastro(), null, Token);
        await _service.Cadastrar(Cadastro(senha: "do-invasor"), null, Token);

        Assert.Throws<RegraNegocioException>(() => _service.ConfirmarEmail(Confirmacao(), null));
        Assert.False(_usuarios.Dados.Single().EmailConfirmado);
    }

    [Fact]
    public async Task Cadastrar_EmailConfirmadoEmOutraCaixa_LancaRegraNegocio()
    {
        await CadastrarEConfirmar();

        var ex = await Assert.ThrowsAsync<RegraNegocioException>(() => _service.Cadastrar(Cadastro("ENZO@email.com"), null, Token));
        Assert.Equal(UsuarioService.MensagemEmailEmUso, ex.Message);
        Assert.Single(_usuarios.Dados);
    }

    [Theory]
    [InlineData("sem-arroba")]
    [InlineData("a@b")]
    [InlineData("nome com espaco@email.com")]
    [InlineData("")]
    public async Task Cadastrar_EmailInvalido_LancaRegraNegocio(string email)
    {
        await Assert.ThrowsAsync<RegraNegocioException>(() => _service.Cadastrar(Cadastro(email), null, Token));
    }

    [Fact]
    public async Task Cadastrar_SenhaCurta_LancaRegraNegocio()
    {
        await Assert.ThrowsAsync<RegraNegocioException>(() => _service.Cadastrar(Cadastro(senha: "12345"), null, Token));
    }

    [Fact]
    public async Task RedefinirSenha_CodigoCerto_TrocaSenhaEEncerraSessoes()
    {
        var usuario = await CadastrarEConfirmar();
        await Recuperar("ENZO@email.com");

        _service.RedefinirSenha(new RedefinirSenhaRequestDTO { Email = "enzo@email.com", Codigo = _email.UltimoCodigo, NovaSenha = "nova-senha" }, null);

        Assert.True(Criptografia.VerificarHash("nova-senha", usuario.SenhaHash, out _));
        Assert.Equal(1, usuario.VersaoSessao);
    }

    [Fact]
    public async Task RedefinirSenha_CodigoDeConfirmacao_NaoServe()
    {
        await _service.Cadastrar(Cadastro(), null, Token);

        Assert.Throws<RegraNegocioException>(() => _service.RedefinirSenha(
            new RedefinirSenhaRequestDTO { Email = "enzo@email.com", Codigo = _email.UltimoCodigo, NovaSenha = "nova-senha" }, null));
    }

    [Fact]
    public async Task SolicitarRecuperacao_EmailSemCadastro_NaoEnviaNemAvisa()
    {
        await Recuperar("ninguem@email.com");

        Assert.Empty(_email.Enviados);
    }

    [Fact]
    public async Task AlterarSenha_MantemTetoDaSessaoEMudaVersao()
    {
        var usuario = await CadastrarEConfirmar();
        var auth = MockHelper.Auth(usuario.Id);
        auth.SessaoExpiraEm = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var novo = _service.AlterarSenha(new AlterarSenhaRequestDTO { SenhaAtual = Senha, NovaSenha = "nova-senha" }, auth, null);

        Assert.Equal(1, novo.VersaoSessao);
        Assert.Equal(auth.SessaoExpiraEm, novo.SessaoExpiraEm);
    }

    [Fact]
    public async Task AlterarSenha_SenhaAtualErrada_LancaRegraNegocio()
    {
        var usuario = await CadastrarEConfirmar();

        Assert.Throws<RegraNegocioException>(() =>
            _service.AlterarSenha(new AlterarSenhaRequestDTO { SenhaAtual = "errada", NovaSenha = "nova-senha" }, MockHelper.Auth(usuario.Id), null));
        Assert.Equal(0, usuario.VersaoSessao);
    }

    [Fact]
    public void ObterAutenticado_UsuarioRemovido_LancaNaoAutenticado()
    {
        Assert.Throws<NaoAutenticadoException>(() => _service.ObterAutenticado(MockHelper.Auth(999)));
    }

    [Fact]
    public async Task ConcluirPrimeiroAcesso_CriaContasECategoriasSemDuplicarAoRepetir()
    {
        var usuario = await CadastrarEConfirmar();
        var auth = MockHelper.Auth(usuario.Id);
        var request = new PrimeiroAcessoRequestDTO
        {
            Contas = [new ContaRequestDTO { Descricao = "Banco", SaldoInicial = 50m }],
            Categorias = [new CategoriaRequestDTO { Descricao = "Mercado", Tipo = "D" }, new CategoriaRequestDTO { Descricao = "Salário", Tipo = "R" }]
        };
        Assert.True(_service.ObterAutenticado(auth).PrimeiroAcesso);

        _service.ConcluirPrimeiroAcesso(request, auth, null);
        _service.ConcluirPrimeiroAcesso(request, auth, null);

        Assert.False(_service.ObterAutenticado(auth).PrimeiroAcesso);
        Assert.Single(_cenario.Contas.Dados, x => x.UsuarioId == usuario.Id);
        Assert.Equal(2, _cenario.Categorias.Dados.Count(x => x.UsuarioId == usuario.Id));
    }

    // Pedido + o que o RecuperacaoSenhaWorker faz.
    private async Task Recuperar(string email, string? ip = null)
    {
        _service.SolicitarRecuperacao(email, ip);
        await foreach (var pedido in _fila.Ler(Token))
        {
            await _service.EnviarRecuperacao(pedido, Token);
            return;
        }
    }

    [Fact]
    public async Task SolicitarRecuperacao_LimitePorRede_NaoGastaODoDonoNemRevelaCadastro()
    {
        await CadastrarEConfirmar();
        foreach (var email in new[] { "enzo@email.com", "ninguem@email.com" })
        {
            for (var i = 0; i < 5; i++)
            {
                await Recuperar(email, $"2001:db8:0:1::{i + 1}");
            }

            Assert.Throws<RegraNegocioException>(() => _service.SolicitarRecuperacao(email, "2001:db8:0:1::99"));
            await Recuperar(email, "203.0.113.7");
        }
    }

    [Fact]
    public async Task RedefinirSenha_MuitasTentativasDeUmaRede_NaoBloqueiaADoDono()
    {
        await CadastrarEConfirmar();
        for (var i = 0; i < 12; i++)
        {
            Assert.Throws<RegraNegocioException>(() => Redefinir("xxxxxx", "198.51.100.1"));
        }

        await Recuperar("enzo@email.com", "203.0.113.7");
        Assert.Contains("Muitas tentativas", Assert.Throws<RegraNegocioException>(() => Redefinir(_email.UltimoCodigo, "198.51.100.1")).Message);
        Redefinir(_email.UltimoCodigo, "203.0.113.7");
    }

    private void Redefinir(string codigo, string ip)
        => _service.RedefinirSenha(new RedefinirSenhaRequestDTO { Email = "enzo@email.com", Codigo = codigo, NovaSenha = "nova-senha" }, ip);

    [Fact]
    public async Task TrocaDeSenha_CancelaNotificacoesDosOutrosAparelhos()
    {
        var usuario = await CadastrarEConfirmar();
        _inscricoes.Dados.Add(new InscricaoPush { Id = 1, UsuarioId = usuario.Id, Endpoint = "este" });
        _inscricoes.Dados.Add(new InscricaoPush { Id = 2, UsuarioId = usuario.Id, Endpoint = "outro" });
        _inscricoes.Dados.Add(new InscricaoPush { Id = 3, UsuarioId = usuario.Id + 1, Endpoint = "alheio" });

        _service.AlterarSenha(new AlterarSenhaRequestDTO { SenhaAtual = Senha, NovaSenha = "nova-senha", EndpointAtual = "este" }, MockHelper.Auth(usuario.Id), null);
        Assert.Equal(["este", "alheio"], _inscricoes.Dados.Select(x => x.Endpoint));

        await Recuperar("enzo@email.com");
        Redefinir(_email.UltimoCodigo, "203.0.113.7");
        Assert.Equal(["alheio"], _inscricoes.Dados.Select(x => x.Endpoint));
    }
}
