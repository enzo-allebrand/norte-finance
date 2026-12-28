using App.Application.Services;
using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class LoginServiceTests
{
    private readonly RepositorioFake<Usuario> _usuarios = new(new Usuario
    {
        Id = 7,
        Nome = "Enzo",
        Email = "enzo@email.com",
        SenhaHash = Criptografia.GeraHash("segredo123"),
        EmailConfirmado = true,
        VersaoSessao = 3
    });

    private readonly ILogService _log = Substitute.For<ILogService>();
    private readonly ICodigoVerificacaoService _codigos = Substitute.For<ICodigoVerificacaoService>();
    private readonly LoginService _service;

    public LoginServiceTests()
    {
        _service = new LoginService(_usuarios, _codigos, _log);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Logar_CredenciaisCorretas_DevolveAuthDoUsuario()
    {
        var resultado = await _service.Logar(new LoginRequestDTO { Email = " ENZO@email.com", Senha = "segredo123" }, MockHelper.IpTeste, Token);

        Assert.Equal(7, resultado.Auth!.IdUsuario);
        Assert.Equal(3, resultado.Auth.VersaoSessao);
        Assert.Equal(TipoUsuario.Usuario, resultado.Auth!.Permissao);
        Assert.Equal("Enzo", resultado.Usuario.Nome);
        _log.Received(1).InsereLog(Arg.Is<AuthData?>(a => a != null && a.IdUsuario == 7), "Login realizado.", MockHelper.IpTeste,
            Arg.Any<int?>(), Arg.Any<string?>(), Arg.Any<string?>());
    }

    [Fact]
    public async Task Logar_SenhaErrada_LancaNaoAutenticadoERegistraTentativa()
    {
        var ex = await Assert.ThrowsAsync<NaoAutenticadoException>(() =>
            _service.Logar(new LoginRequestDTO { Email = "enzo@email.com", Senha = "errada" }, MockHelper.IpTeste, Token));

        Assert.Equal(LoginService.MensagemCredenciaisInvalidas, ex.Message);
        _log.Received(1).InsereLog(null, "Login recusado: senha inválida.", MockHelper.IpTeste, 7, Arg.Any<string?>(), Arg.Any<string?>());
    }

    [Fact]
    public async Task Logar_EmailInexistente_MesmaMensagemDaSenhaErrada()
    {
        var ex = await Assert.ThrowsAsync<NaoAutenticadoException>(() =>
            _service.Logar(new LoginRequestDTO { Email = "ninguem@email.com", Senha = "segredo123" }, null, Token));

        Assert.Equal(LoginService.MensagemCredenciaisInvalidas, ex.Message);
    }

    [Theory]
    [InlineData(null, "x")]
    [InlineData("enzo@email.com", null)]
    [InlineData("", "")]
    public async Task Logar_CamposVazios_LancaNaoAutenticado(string? email, string? senha)
    {
        await Assert.ThrowsAsync<NaoAutenticadoException>(() => _service.Logar(new LoginRequestDTO { Email = email, Senha = senha }, null, Token));
    }

    [Fact]
    public async Task Logar_EmailNaoConfirmado_NaoAbreSessaoEEnviaCodigo()
    {
        _usuarios.Dados[0].EmailConfirmado = false;

        var resultado = await _service.Logar(new LoginRequestDTO { Email = "enzo@email.com", Senha = "segredo123" }, null, Token);

        Assert.Null(resultado.Auth);
        await _codigos.Received(1).Enviar(Arg.Is<Usuario>(x => x.Id == 7), FinalidadeCodigo.ConfirmarEmail, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Logar_EmailNaoConfirmadoComSenhaErrada_NaoEnviaCodigo()
    {
        _usuarios.Dados[0].EmailConfirmado = false;

        await Assert.ThrowsAsync<NaoAutenticadoException>(() =>
            _service.Logar(new LoginRequestDTO { Email = "enzo@email.com", Senha = "errada" }, null, Token));

        await _codigos.DidNotReceiveWithAnyArgs().Enviar(default!, default, Token);
    }
}
