using App.Api.Erros;
using App.Domain.DTO;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;
using Xunit;

namespace App.Tests.Api;

public class ErroApiTests
{
    private readonly ILogErroService _logErro = Substitute.For<ILogErroService>();
    private readonly ErroApi _erroApi;

    public ErroApiTests()
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");
        _erroApi = new ErroApi(_logErro, Options.Create(MockHelper.CriarJwtOptions()), env);
    }

    private static DbUpdateException ErroBanco(string sqlState)
        => new("falha", new PostgresException("detalhe", "ERROR", "ERROR", sqlState));

    [Fact]
    public void Tratar_RegraDeNegocio_Devolve400ComAMensagemESemLog()
    {
        var resultado = _erroApi.Tratar(new RegraNegocioException("Conta não encontrada."), new DefaultHttpContext());

        Assert.Equal(StatusCodes.Status400BadRequest, resultado.StatusCode);
        Assert.Equal("Conta não encontrada.", ((RetornoApi)resultado.Value!).Message);
        _logErro.DidNotReceiveWithAnyArgs().Registrar(default!, default!);
    }

    [Fact]
    public void Tratar_IndiceUnico_Devolve409ComAMensagemDaAction()
    {
        var resultado = _erroApi.Tratar(ErroBanco(PostgresErrorCodes.UniqueViolation), new DefaultHttpContext(), "E-mail em uso.");

        Assert.Equal(StatusCodes.Status409Conflict, resultado.StatusCode);
        Assert.Equal("E-mail em uso.", ((RetornoApi)resultado.Value!).Message);
    }

    [Fact]
    public void Tratar_RegistroAlteradoPorOutraOperacao_Devolve409SemLog()
    {
        var concorrencia = _erroApi.Tratar(new DbUpdateConcurrencyException("versão mudou"), new DefaultHttpContext());
        var chaveEstrangeira = _erroApi.Tratar(ErroBanco(PostgresErrorCodes.ForeignKeyViolation), new DefaultHttpContext());

        Assert.All([concorrencia, chaveEstrangeira], resultado =>
        {
            Assert.Equal(StatusCodes.Status409Conflict, resultado.StatusCode);
            Assert.Equal(ErroApi.MensagemRegistroAlterado, ((RetornoApi)resultado.Value!).Message);
        });
        _logErro.DidNotReceiveWithAnyArgs().Registrar(default!, default!);
    }

    [Fact]
    public void Tratar_ErroReal_Devolve500GenericoComOCodigoDoLog()
    {
        _logErro.Registrar(Arg.Any<Exception>(), Arg.Any<ContextoErro>()).Returns("ABCD2345");

        var resultado = _erroApi.Tratar(new InvalidOperationException("detalhe interno"), new DefaultHttpContext());
        var retorno = (RetornoApi)resultado.Value!;

        Assert.Equal(StatusCodes.Status500InternalServerError, resultado.StatusCode);
        Assert.Equal(ErroApi.MensagemGenerica, retorno.Message);
        Assert.Equal("ABCD2345", retorno.CodigoErro);
    }
}
