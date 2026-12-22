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
        SenhaHash = Criptografia.GeraHash("segredo123")
    });

    private readonly ILogService _log = Substitute.For<ILogService>();
    private readonly LoginService _service;

    public LoginServiceTests()
    {
        _service = new LoginService(_usuarios, _log);
    }

    [Fact]
    public void Logar_CredenciaisCorretas_DevolveAuthDoUsuario()
    {
        var resultado = _service.Logar(new LoginRequestDTO { Email = " ENZO@email.com", Senha = "segredo123" }, MockHelper.IpTeste);

        Assert.Equal(7, resultado.Auth.IdUsuario);
        Assert.Equal(TipoUsuario.Usuario, resultado.Auth.Permissao);
        Assert.Equal("Enzo", resultado.Usuario.Nome);
        _log.Received(1).InsereLog(Arg.Is<AuthData?>(a => a != null && a.IdUsuario == 7), "Login realizado.", MockHelper.IpTeste,
            Arg.Any<int?>(), Arg.Any<string?>(), Arg.Any<string?>());
    }

    [Fact]
    public void Logar_SenhaErrada_LancaNaoAutenticadoERegistraTentativa()
    {
        var ex = Assert.Throws<NaoAutenticadoException>(() =>
            _service.Logar(new LoginRequestDTO { Email = "enzo@email.com", Senha = "errada" }, MockHelper.IpTeste));

        Assert.Equal(LoginService.MensagemCredenciaisInvalidas, ex.Message);
        _log.Received(1).InsereLog(null, "Login recusado: senha inválida.", MockHelper.IpTeste, 7, Arg.Any<string?>(), Arg.Any<string?>());
    }

    [Fact]
    public void Logar_EmailInexistente_MesmaMensagemDaSenhaErrada()
    {
        var ex = Assert.Throws<NaoAutenticadoException>(() =>
            _service.Logar(new LoginRequestDTO { Email = "ninguem@email.com", Senha = "segredo123" }, null));

        Assert.Equal(LoginService.MensagemCredenciaisInvalidas, ex.Message);
    }

    [Theory]
    [InlineData(null, "x")]
    [InlineData("enzo@email.com", null)]
    [InlineData("", "")]
    public void Logar_CamposVazios_LancaNaoAutenticado(string? email, string? senha)
    {
        Assert.Throws<NaoAutenticadoException>(() => _service.Logar(new LoginRequestDTO { Email = email, Senha = senha }, null));
    }
}
