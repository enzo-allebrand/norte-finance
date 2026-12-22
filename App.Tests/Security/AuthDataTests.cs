using App.Domain.DTO.Auth;
using App.Domain.Enums;
using App.Domain.Exceptions;
using Xunit;

namespace App.Tests.Security;

public class AuthDataTests
{
    [Fact]
    public void Parse_SubValido_LeIdEPerfil()
    {
        var auth = AuthData.Parse("15.1");

        Assert.Equal(15, auth.IdUsuario);
        Assert.Equal(TipoUsuario.Usuario, auth.Permissao);
        Assert.Equal("15.1", auth.ToTokenSubject());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("15")]
    [InlineData("0.1")]
    [InlineData("-3.1")]
    [InlineData("15.99")]
    [InlineData("abc.1")]
    [InlineData("15.1.2")]
    public void Parse_SubInvalido_LancaNaoAutenticado(string? sub)
    {
        Assert.Throws<NaoAutenticadoException>(() => AuthData.Parse(sub));
    }
}
