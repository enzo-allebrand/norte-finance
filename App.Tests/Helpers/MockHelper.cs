using System.Text;
using App.Api.Auth;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Interfaces.Repositories;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace App.Tests.Helpers;

public static class MockHelper
{
    public const string ChaveJwtTeste = "ChaveSecretaDeTesteComMaisDeTrintaEDoisBytes_2026!";
    public const string IpTeste = "10.0.0.1";

    public static AuthData Auth(int idUsuario = 1)
        => new(idUsuario, TipoUsuario.Usuario);

    // IUnitOfWork que executa de verdade o delegate passado para ExecuteInTransaction.
    // Com NSubstitute o overload genérico precisa ser configurado para cada T usado pelos services.
    public static IUnitOfWork CriarUnitOfWork()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.When(x => x.ExecuteInTransaction(Arg.Any<Action>())).Do(c => c.Arg<Action>()());
        uow.When(x => x.ExecuteExclusivo(Arg.Any<int>(), Arg.Any<Action>())).Do(c => c.Arg<Action>()());
        uow.ExecuteInTransaction(Arg.Any<Func<List<Transacao>>>()).Returns(c => c.Arg<Func<List<Transacao>>>()());
        uow.ExecuteInTransaction(Arg.Any<Func<int>>()).Returns(c => c.Arg<Func<int>>()());
        return uow;
    }

    public static JwtIssuerOptions CriarJwtOptions(string chave = ChaveJwtTeste)
        => new()
        {
            Issuer = "NorteFinance.Api",
            Audience = "NorteFinance.Web",
            ValidFor = TimeSpan.FromHours(5),
            ValidForManterConectado = TimeSpan.FromDays(7),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave)),
                SecurityAlgorithms.HmacSha256)
        };
}
