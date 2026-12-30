using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Infrastructure;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class LembreteServiceTests
{
    private const string Endpoint = "https://fcm.googleapis.com/fcm/send/abc";
    private static readonly DateTime Noite = new(2026, 3, 10, 20, 0, 5);

    private readonly RepositorioFake<LembreteConfiguracao> _configuracoes = new();
    private readonly RepositorioFake<InscricaoPush> _inscricoes = new();
    private readonly RepositorioFake<DiaSemGasto> _dias = new();
    private readonly IPushSender _push = Substitute.For<IPushSender>();
    private readonly ILogErroService _logErro = Substitute.For<ILogErroService>();
    private readonly RepositorioFake<ContaPagar> _contasPagar = new();
    private readonly Cenario _cenario = new();
    private readonly LembreteService _service;

    public LembreteServiceTests()
    {
        _push.Configurado.Returns(true);
        Responder(ResultadoPush.Enviado);
        _service = new LembreteService(_configuracoes, _inscricoes, _dias, _contasPagar, _cenario.Transacoes, _push, MockHelper.CriarUnitOfWork(),
            Substitute.For<ILogService>(), _logErro);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private void Responder(ResultadoPush resultado)
        => _push.Enviar(Arg.Any<InscricaoPush>(), Arg.Any<NotificacaoPush>(), Arg.Any<CancellationToken>()).Returns(resultado);

    private int Envios()
        => _push.ReceivedCalls().Count(x => x.GetMethodInfo().Name == nameof(IPushSender.Enviar));

    private LembreteConfiguracao Configurar(int usuario = Cenario.Usuario, bool ativo = true, DateOnly? ultimo = null)
    {
        var configuracao = new LembreteConfiguracao { Id = usuario, UsuarioId = usuario, Ativo = ativo, Horario = new TimeOnly(20, 0), UltimoEnvio = ultimo };
        _configuracoes.Dados.Add(configuracao);
        _inscricoes.Dados.Add(new InscricaoPush { Id = usuario, UsuarioId = usuario, Endpoint = $"{Endpoint}{usuario}" });
        return configuracao;
    }

    private static InscricaoPushRequestDTO Inscricao(string endpoint = Endpoint)
    {
        var chave = new byte[65];
        chave[0] = 0x04;
        return new InscricaoPushRequestDTO
        {
            Endpoint = endpoint,
            P256dh = System.Buffers.Text.Base64Url.EncodeToString(chave),
            Auth = System.Buffers.Text.Base64Url.EncodeToString(new byte[16])
        };
    }

    [Fact]
    public async Task EnviarPendentes_MandaUmaVezPorDia()
    {
        Configurar();

        Assert.Equal(0, await _service.EnviarPendentes(Noite.AddMinutes(-1), Token));
        Assert.Equal(1, await _service.EnviarPendentes(Noite, Token));
        Assert.Equal(0, await _service.EnviarPendentes(Noite.AddMinutes(1), Token));
        Assert.Equal(1, await _service.EnviarPendentes(Noite.AddDays(1), Token));
        Assert.Equal(2, Envios());
    }

    [Fact]
    public async Task EnviarPendentes_AbreAAgendaNoDia()
    {
        Configurar();

        await _service.EnviarPendentes(Noite, Token);

        await _push.Received(1).Enviar(Arg.Any<InscricaoPush>(), Arg.Is<NotificacaoPush>(x => x!.Url == "/agenda?data=2026-03-10&novo=1" && x.UrlSemGastos == "/agenda?data=2026-03-10&semGastos=1"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnviarPendentes_DiaMarcadoSemGastos_SoNaoEnviaParaQuemMarcou()
    {
        Configurar();
        _configuracoes.Dados[0].LembrarSempre = false;
        Configurar(Cenario.OutroUsuario).LembrarSempre = false;
        _dias.Dados.Add(new DiaSemGasto { Id = 1, UsuarioId = Cenario.Usuario, Data = DateOnly.FromDateTime(Noite) });

        Assert.Equal(1, await _service.EnviarPendentes(Noite, Token));

        await _push.Received(1).Enviar(Arg.Is<InscricaoPush>(x => x!.UsuarioId == Cenario.OutroUsuario), Arg.Any<NotificacaoPush>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnviarPendentes_DesligadoOuSemChaves_NaoEnvia()
    {
        var configuracao = Configurar(ativo: false);
        Assert.Equal(0, await _service.EnviarPendentes(Noite, Token));

        configuracao.Ativo = true;
        _push.Configurado.Returns(false);
        Assert.Equal(0, await _service.EnviarPendentes(Noite, Token));
        Assert.Equal(0, Envios());
    }

    [Fact]
    public async Task EnviarPendentes_InscricaoExpirada_ERemovida()
    {
        Configurar();
        Responder(ResultadoPush.InscricaoExpirada);

        Assert.Equal(0, await _service.EnviarPendentes(Noite, Token));
        Assert.Empty(_inscricoes.Dados);
    }

    [Fact]
    public async Task EnviarPendentes_FalhaDeUmUsuario_NaoImpedeOsOutros()
    {
        Configurar();
        Configurar(Cenario.OutroUsuario);
        _push.Enviar(Arg.Is<InscricaoPush>(x => x!.UsuarioId == Cenario.Usuario), Arg.Any<NotificacaoPush>(), Arg.Any<CancellationToken>())
            .Returns<ResultadoPush>(_ => throw new InvalidOperationException());

        Assert.Equal(1, await _service.EnviarPendentes(Noite, Token));
        Assert.Single(_logErro.ReceivedCalls());
    }

    [Fact]
    public void Salvar_HorarioQueJaPassou_ComecaAmanha()
    {
        var dto = _service.Salvar(new LembreteRequestDTO { Ativo = true, Horario = "00:00" }, MockHelper.Auth(), null);

        Assert.True(dto.Ativo);
        Assert.Equal("00:00", dto.Horario);
        Assert.NotNull(Assert.Single(_configuracoes.Dados).UltimoEnvio);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("25:00")]
    [InlineData("8h")]
    public void Salvar_HorarioInvalido_Avisa(string? horario)
        => Assert.Throws<RegraNegocioException>(() => _service.Salvar(new LembreteRequestDTO { Ativo = true, Horario = horario }, MockHelper.Auth(), null));

    [Fact]
    public void InscreverAparelho_PrimeiraVezLigaOLembrete_RepetirNaoDuplicaNemReliga()
    {
        var dto = _service.InscreverAparelho(Inscricao(), MockHelper.Auth(), null);
        Assert.True(dto.Ativo);
        Assert.Equal("20:00", dto.Horario);

        _service.Salvar(new LembreteRequestDTO { Ativo = false, Horario = "20:00" }, MockHelper.Auth(), null);
        dto = _service.InscreverAparelho(Inscricao(), MockHelper.Auth(), null);

        Assert.False(dto.Ativo);
        Assert.Equal([Endpoint], dto.Endpoints);
    }

    [Fact]
    public void InscreverAparelho_MesmoNavegadorComOutroUsuario_TrocaODono()
    {
        _service.InscreverAparelho(Inscricao(), MockHelper.Auth(), null);
        _service.InscreverAparelho(Inscricao(), MockHelper.Auth(Cenario.OutroUsuario), null);

        Assert.Equal(Cenario.OutroUsuario, Assert.Single(_inscricoes.Dados).UsuarioId);
        Assert.Empty(_service.Obter(MockHelper.Auth()).Endpoints);
    }

    [Theory]
    [InlineData("http://fcm.googleapis.com/fcm/send/abc")]
    [InlineData("https://localhost/admin")]
    [InlineData("https://169.254.169.254/latest")]
    [InlineData("https://fcm.googleapis.com.invasor.com/x")]
    [InlineData("https://invasorpush.apple.com/x")]
    [InlineData("https://fcm.googleapis.com:8443/x")]
    [InlineData("https://a@fcm.googleapis.com/x")]
    [InlineData("")]
    public void InscreverAparelho_EndpointForaDosServicosDePush_Avisa(string endpoint)
    {
        Assert.Throws<RegraNegocioException>(() => _service.InscreverAparelho(Inscricao(endpoint), MockHelper.Auth(), null));
        Assert.Empty(_inscricoes.Dados);
    }

    [Theory]
    [InlineData("https://web.push.apple.com/abc")]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc")]
    [InlineData("https://wns2-bl2p.notify.windows.com/w/?token=abc")]
    public void InscreverAparelho_AceitaSafariFirefoxEEdge(string endpoint)
        => Assert.Equal([endpoint], _service.InscreverAparelho(Inscricao(endpoint), MockHelper.Auth(), null).Endpoints);

    [Fact]
    public void InscreverAparelho_ChaveInvalida_Avisa()
    {
        var request = Inscricao();
        request.P256dh = "abc";
        Assert.Throws<RegraNegocioException>(() => _service.InscreverAparelho(request, MockHelper.Auth(), null));
    }

    [Fact]
    public void RemoverAparelho_DeOutroUsuario_NaoRemove()
    {
        _service.InscreverAparelho(Inscricao(), MockHelper.Auth(), null);

        _service.RemoverAparelho(Endpoint, MockHelper.Auth(Cenario.OutroUsuario), null);
        Assert.Single(_inscricoes.Dados);

        _service.RemoverAparelho(Endpoint, MockHelper.Auth(), null);
        Assert.Empty(_inscricoes.Dados);
    }

    [Fact]
    public async Task EnviarTeste_SemAparelho_Avisa()
        => await Assert.ThrowsAsync<RegraNegocioException>(() => _service.EnviarTeste(MockHelper.Auth(), Token));

    [Fact]
    public void Salvar_NovoHorarioAindaHoje_ValeHoje()
    {
        var hoje = DateOnly.FromDateTime(DateTime.Now);
        _configuracoes.Dados.Add(new LembreteConfiguracao { Id = 1, UsuarioId = Cenario.Usuario, Ativo = true, Horario = new TimeOnly(0, 0), UltimoEnvio = hoje });

        _service.Salvar(new LembreteRequestDTO { Ativo = true, Horario = "23:59" }, MockHelper.Auth(), null);

        Assert.Null(Assert.Single(_configuracoes.Dados).UltimoEnvio);
    }

    private NotificacaoPush? Enviada()
        => _push.ReceivedCalls().Where(x => x.GetMethodInfo().Name == nameof(IPushSender.Enviar)).Select(x => (NotificacaoPush)x.GetArguments()[1]!).SingleOrDefault();

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task EnviarPendentes_DiaRegistrado_SoLembraComAOpcaoLigada(bool sempre, bool pelaMarca)
    {
        Configurar().LembrarSempre = sempre;
        if (pelaMarca)
        {
            _dias.Dados.Add(new DiaSemGasto { Id = 1, UsuarioId = Cenario.Usuario, Data = DateOnly.FromDateTime(Noite) });
        }
        else
        {
            _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 5m, Noite);
        }

        Assert.Equal(sempre ? 1 : 0, await _service.EnviarPendentes(Noite, Token));
        Assert.Equal(sempre ? "Registrou todos os lançamentos de hoje?" : null, Enviada()?.Titulo);
        Assert.Null(Enviada()?.UrlSemGastos);
    }

    [Fact]
    public async Task EnviarPendentes_OpcaoDesligada_FixoTransferenciaEOutroDiaNaoContam()
    {
        Configurar().LembrarSempre = false;
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 5m, Noite);
        _cenario.Lancar(2, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 5m, Noite);
        _cenario.Lancar(3, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 5m, Noite.AddDays(-1));
        _cenario.Transacoes.Dados[0].LancamentoFixoId = 1;
        _cenario.Transacoes.Dados[1].TransferenciaId = Guid.NewGuid();

        await _service.EnviarPendentes(Noite, Token);
        Assert.Equal("Como foram os gastos de hoje?", Enviada()?.Titulo);
    }

    [Fact]
    public async Task EnviarPendentes_OpcaoDesligadaEDiaRegistrado_AindaAvisaContaAPagar()
    {
        Configurar().LembrarSempre = false;
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 5m, Noite);
        _contasPagar.Dados.Add(new ContaPagar { Id = 1, Descricao = "Luz", UsuarioId = Cenario.Usuario, Vencimento = DateOnly.FromDateTime(Noite).AddDays(3) });

        await _service.EnviarPendentes(Noite, Token);
        Assert.Equal("Contas a pagar", Enviada()?.Titulo);
    }

    [Fact]
    public void Salvar_GuardaAOpcaoDeLembrarSempre()
    {
        Assert.True(_service.Obter(MockHelper.Auth()).LembrarSempre);
        Assert.False(_service.Salvar(new LembreteRequestDTO { Ativo = true, Horario = "20:00", LembrarSempre = false }, MockHelper.Auth(), null).LembrarSempre);
        Assert.False(_service.Obter(MockHelper.Auth()).LembrarSempre);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    [InlineData(-1, true)]
    public async Task EnviarPendentes_ContaAPagar_AvisaFaltando5_3_1(int dias, bool avisa)
    {
        Configurar();
        _contasPagar.Dados.Add(new ContaPagar { Id = 1, Descricao = "Luz", UsuarioId = Cenario.Usuario, Vencimento = DateOnly.FromDateTime(Noite).AddDays(dias) });

        await _service.EnviarPendentes(Noite, Token);

        var notificacao = (NotificacaoPush)_push.ReceivedCalls().Single(x => x.GetMethodInfo().Name == nameof(IPushSender.Enviar)).GetArguments()[1]!;
        Assert.Equal(avisa, notificacao.ToString().Contains("Contas a pagar"));
    }
}
