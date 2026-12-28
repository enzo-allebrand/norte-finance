using App.Application.Services;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Tests.Helpers;
using Xunit;

namespace App.Tests.Services;

public class CodigoVerificacaoServiceTests
{
    private static readonly Usuario Usuario = new() { Id = 7, Email = "enzo@email.com" };

    private readonly RepositorioFake<CodigoVerificacao> _codigos = new();
    private readonly EmailFake _email = new();
    private readonly CodigoVerificacaoService _service;

    public CodigoVerificacaoServiceTests()
    {
        _service = new CodigoVerificacaoService(_codigos, _email);
    }

    private Task Enviar() => _service.Enviar(Usuario, FinalidadeCodigo.RecuperarSenha, TestContext.Current.CancellationToken);
    private void Validar(string? codigo) => _service.Validar(7, FinalidadeCodigo.RecuperarSenha, codigo);
    private string CodigoErrado => _email.UltimoCodigo == "000000" ? "000001" : "000000";

    [Fact]
    public async Task Validar_CodigoCerto_ValeUmaVezSo()
    {
        await Enviar();
        var codigo = _email.UltimoCodigo;

        Validar($" {codigo} ");

        Assert.DoesNotContain(codigo, _codigos.Dados[0].CodigoHash);
        Assert.Throws<RegraNegocioException>(() => Validar(codigo));
    }

    [Fact]
    public async Task Validar_DepoisDoLimiteDeTentativas_RecusaAteOCerto()
    {
        await Enviar();
        for (var i = 0; i < CodigoVerificacaoService.MaximoTentativas; i++)
        {
            Assert.Throws<RegraNegocioException>(() => Validar(CodigoErrado));
        }

        Assert.Throws<RegraNegocioException>(() => Validar(_email.UltimoCodigo));
    }

    [Fact]
    public async Task Validar_Vencido_LancaRegraNegocio()
    {
        await Enviar();
        _codigos.Dados[0].ExpiraEm = DateTime.Now.AddSeconds(-1);

        Assert.Throws<RegraNegocioException>(() => Validar(_email.UltimoCodigo));
    }

    [Fact]
    public async Task Enviar_RepetidoEmSeguida_NaoMandaOutro()
    {
        await Enviar();
        await Enviar();

        Assert.Single(_email.Enviados);
    }

    [Fact]
    public async Task Enviar_LimiteDoDia_BloqueiaAteVirarAJanela()
    {
        for (var i = 0; i < CodigoVerificacaoService.MaximoEnviosPorDia; i++)
        {
            await Enviar();
            _codigos.Dados[0].EnviadoEm = DateTime.Now.AddMinutes(-2);
        }

        await Assert.ThrowsAsync<RegraNegocioException>(Enviar);

        _codigos.Dados[0].InicioJanela = DateTime.Now.AddHours(-25);
        await Enviar();
        Assert.Equal(1, _codigos.Dados[0].EnviosNaJanela);
    }

    [Fact]
    public async Task Enviar_FalhaNoEmail_PermitePedirDeNovoNaHora()
    {
        _email.Falhar = true;
        await Assert.ThrowsAsync<RegraNegocioException>(Enviar);

        _email.Falhar = false;
        await Enviar();

        Assert.Single(_email.Enviados);
    }
}
