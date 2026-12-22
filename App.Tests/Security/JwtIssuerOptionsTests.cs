using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using App.Api.Auth;
using App.Domain.DTO.Auth;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Tests.Helpers;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace App.Tests.Security;

public class JwtIssuerOptionsTests
{
    private readonly JwtIssuerOptions _options = MockHelper.CriarJwtOptions();

    [Fact]
    public void Token_FazRoundTripPeloGetAuthData()
    {
        var token = _options.Token(new AuthData(42, TipoUsuario.Usuario));

        var auth = _options.GetAuthData("Bearer " + token);

        Assert.Equal(42, auth.IdUsuario);
        Assert.Equal(TipoUsuario.Usuario, auth.Permissao);
        Assert.Null(auth.SessaoExpiraEm);
    }

    [Fact]
    public void Token_SoLevaIdEPerfilSemDadoPessoal()
    {
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(_options.Token(new AuthData(42, TipoUsuario.Usuario)));

        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
        Assert.Equal("42.1", jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal("Usuario", jwt.Claims.Single(c => c.Type == JwtIssuerOptions.ClaimPermissao).Value);
        Assert.DoesNotContain(jwt.Claims, c => c.Type is ClaimTypes.Name or "name" or "email" or "unique_name");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bearer ")]
    [InlineData("Bearer nao-e-um-jwt")]
    public void GetAuthData_HeaderAusenteOuInvalido_LancaNaoAutenticado(string? header)
    {
        Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData(header));
    }

    [Fact]
    public void GetAuthData_TokenAssinadoComOutraChave_Rejeita()
    {
        var atacante = MockHelper.CriarJwtOptions("OutraChaveSecretaComMaisDeTrintaEDoisBytes_Atacante!");
        var forjado = atacante.Token(new AuthData(1, TipoUsuario.Usuario));

        Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData("Bearer " + forjado));
    }

    [Fact]
    public void GetAuthData_TokenSemAssinaturaAlgNone_Rejeita()
    {
        var cabecalho = Base64Url("{\"alg\":\"none\",\"typ\":\"JWT\"}");
        var exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds();
        var corpo = Base64Url($"{{\"sub\":\"1.1\",\"Permissao\":\"Usuario\",\"iss\":\"NorteFinance.Api\",\"aud\":\"NorteFinance.Web\",\"exp\":{exp}}}");

        Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData($"Bearer {cabecalho}.{corpo}."));
    }

    [Fact]
    public void GetAuthData_TokenExpirado_Rejeita()
    {
        var curto = MockHelper.CriarJwtOptions();
        curto.ValidFor = TimeSpan.FromSeconds(-30);
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: curto.Issuer,
            audience: curto.Audience,
            claims: [new Claim(JwtRegisteredClaimNames.Sub, "1.1")],
            notBefore: DateTime.UtcNow.AddMinutes(-10),
            expires: DateTime.UtcNow.AddMinutes(-5),
            signingCredentials: curto.SigningCredentials));

        var ex = Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData("Bearer " + token));
        Assert.Contains("expirada", ex.Message);
    }

    [Fact]
    public void ManterConectado_TokenReemitidoNaoPassaDoTetoDoLogin()
    {
        var teto = _options.NovoTetoSessao();
        var auth = new AuthData(5, TipoUsuario.Usuario) { SessaoExpiraEm = teto };

        var renovado = _options.Token(_options.GetAuthData(_options.Token(auth)));

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(renovado);
        Assert.Equal(teto, jwt.ValidTo);
        Assert.Equal(new DateTimeOffset(teto).ToUnixTimeSeconds().ToString(),
            jwt.Claims.Single(c => c.Type == JwtIssuerOptions.ClaimSessaoExpira).Value);
        Assert.True(teto > DateTime.UtcNow.AddDays(6));
    }

    [Fact]
    public void ManterConectado_TetoVencido_NaoEmiteNovoToken()
    {
        var auth = new AuthData(5, TipoUsuario.Usuario) { SessaoExpiraEm = DateTime.UtcNow.AddMinutes(-1) };

        Assert.Throws<NaoAutenticadoException>(() => _options.Token(auth));
    }

    private static string Base64Url(string json)
        => Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
