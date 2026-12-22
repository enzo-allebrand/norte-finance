using App.Application.Services;
using App.Common;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class UsuarioServiceTests
{
    private readonly RepositorioFake<Usuario> _usuarios = new();
    private readonly RepositorioFake<Categoria> _categorias = new();
    private readonly UsuarioService _service;

    public UsuarioServiceTests()
    {
        _service = new UsuarioService(_usuarios, _categorias, MockHelper.CriarUnitOfWork(), Substitute.For<ILogService>());
    }

    private static CadastrarUsuarioRequestDTO Cadastro(string email = "Enzo@Email.com ")
        => new() { Nome = " Enzo Allebrand ", Email = email, Senha = "segredo123" };

    [Fact]
    public void Cadastrar_NormalizaEmailGuardaHashECriaCategoriasPadrao()
    {
        var resultado = _service.Cadastrar(Cadastro(), null);

        var usuario = Assert.Single(_usuarios.Dados);
        Assert.Equal("enzo@email.com", usuario.Email);
        Assert.Equal("Enzo Allebrand", usuario.Nome);
        Assert.NotEqual("segredo123", usuario.SenhaHash);
        Assert.True(Criptografia.VerificarHash("segredo123", usuario.SenhaHash, out _));

        Assert.Equal(UsuarioService.CategoriasPadrao.Count, _categorias.Dados.Count);
        Assert.All(_categorias.Dados, c => Assert.Equal(usuario.Id, c.UsuarioId));
        Assert.Contains(_categorias.Dados, c => c.Descricao == CategoriaService.DescricaoTransferencia);

        Assert.Equal(usuario.Id, resultado.Auth.IdUsuario);
        Assert.Equal("enzo@email.com", resultado.Usuario.Email);
    }

    [Fact]
    public void Cadastrar_EmailJaUsadoEmOutraCaixa_LancaRegraNegocio()
    {
        _service.Cadastrar(Cadastro("enzo@email.com"), null);

        var ex = Assert.Throws<RegraNegocioException>(() => _service.Cadastrar(Cadastro("ENZO@email.com"), null));
        Assert.Equal(UsuarioService.MensagemEmailEmUso, ex.Message);
        Assert.Single(_usuarios.Dados);
    }

    [Theory]
    [InlineData("sem-arroba")]
    [InlineData("a@b")]
    [InlineData("nome com espaco@email.com")]
    [InlineData("")]
    public void Cadastrar_EmailInvalido_LancaRegraNegocio(string email)
    {
        Assert.Throws<RegraNegocioException>(() => _service.Cadastrar(Cadastro(email), null));
    }

    [Fact]
    public void Cadastrar_SenhaCurta_LancaRegraNegocio()
    {
        var request = Cadastro();
        request.Senha = "12345";

        Assert.Throws<RegraNegocioException>(() => _service.Cadastrar(request, null));
    }

    [Fact]
    public void ObterAutenticado_UsuarioRemovido_LancaNaoAutenticado()
    {
        Assert.Throws<NaoAutenticadoException>(() => _service.ObterAutenticado(MockHelper.Auth(999)));
    }
}
