using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class ContaServiceTests
{
    private readonly Cenario _cenario = new();
    private readonly ILogService _log = Substitute.For<ILogService>();
    private readonly ContaService _service;

    public ContaServiceTests()
    {
        var transacaoService = new TransacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, MockHelper.CriarUnitOfWork(), _log);
        _service = new ContaService(_cenario.Contas, _cenario.Transacoes, _cenario.Fixos, transacaoService, MockHelper.CriarUnitOfWork(), _log);
    }

    [Fact]
    public void Listar_SaldoAtualSomaReceitasESubtraiDespesasIncluindoTransferencias()
    {
        var transferencia = Guid.NewGuid();
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Salario, TipoTransacao.Receita, 1000m, DateTime.Today);
        _cenario.Lancar(2, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 250.50m, DateTime.Today);
        _cenario.Lancar(3, _cenario.Corrente, _cenario.Transferencia, TipoTransacao.Despesa, 100m, DateTime.Today, transferenciaId: transferencia);
        _cenario.Lancar(4, _cenario.Poupanca, _cenario.Transferencia, TipoTransacao.Receita, 100m, DateTime.Today, transferenciaId: transferencia);

        var contas = _service.Listar(MockHelper.Auth());

        Assert.Equal(2, contas.Count);
        var corrente = contas.Single(x => x.Id == _cenario.Corrente.Id);
        Assert.Equal(1000m, corrente.TotalReceitas);
        Assert.Equal(350.50m, corrente.TotalDespesas);
        Assert.Equal(749.50m, corrente.SaldoAtual);
        Assert.Equal(100m, contas.Single(x => x.Id == _cenario.Poupanca.Id).SaldoAtual);
    }

    [Fact]
    public void Listar_LancamentoAnteriorAoSaldoInformado_NaoMudaOSaldo()
    {
        _cenario.Corrente.SaldoDesde = new DateOnly(2026, 3, 10);
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 40m, new DateTime(2026, 3, 9, 23, 59, 0));
        _cenario.Lancar(2, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 15m, new DateTime(2026, 3, 10));

        var corrente = _service.Listar(MockHelper.Auth()).Single(x => x.Id == _cenario.Corrente.Id);

        Assert.Equal((15m, 85m), (corrente.TotalDespesas, corrente.SaldoAtual));
    }

    [Fact]
    public void Alterar_SaldoDesde_GravaLimpaERecusaDataFutura()
    {
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        ContaRequestDTO Pedido(DateOnly? desde) => new() { Descricao = "Conta", SaldoInicial = 50m, SaldoDesde = desde };

        Assert.Equal(hoje, _service.Alterar(10, Pedido(hoje), MockHelper.Auth(), null).SaldoDesde);
        Assert.Throws<RegraNegocioException>(() => _service.Alterar(10, Pedido(hoje.AddDays(2)), MockHelper.Auth(), null));
        _service.Alterar(10, new ContaRequestDTO { Descricao = "Só o nome" }, MockHelper.Auth(), null);
        Assert.Equal(hoje, _cenario.Corrente.SaldoDesde);
        Assert.Null(_service.Alterar(10, Pedido(null), MockHelper.Auth(), null).SaldoDesde);
    }

    [Fact]
    public void Incluir_SemSaldo_ComecaZeradaELoga()
    {
        var conta = _service.Incluir(new ContaRequestDTO { Descricao = " Carteira " }, MockHelper.Auth(), MockHelper.IpTeste);

        Assert.Equal("Carteira", conta.Descricao);
        Assert.Equal(0m, conta.SaldoAtual);
        Assert.Equal(Cenario.Usuario, _cenario.Contas.FindById(conta.Id)!.UsuarioId);
        _log.Received(1).InsereLog(Arg.Any<App.Domain.DTO.Auth.AuthData>(), Arg.Is<string>(s => s.Contains("Cadastrou a conta")), MockHelper.IpTeste,
            Arg.Any<int?>(), Arg.Any<string?>(), Arg.Any<string?>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Incluir_SemNome_LancaRegraNegocio(string descricao)
    {
        Assert.Throws<RegraNegocioException>(() => _service.Incluir(new ContaRequestDTO { Descricao = descricao }, MockHelper.Auth(), null));
    }

    [Fact]
    public void Incluir_SaldoComTresCasas_LancaRegraNegocio()
    {
        Assert.Throws<RegraNegocioException>(() =>
            _service.Incluir(new ContaRequestDTO { Descricao = "Conta", SaldoInicial = 1.234m }, MockHelper.Auth(), null));
    }

    [Fact]
    public void Alterar_SemSaldo_MantemOSaldoInicial()
    {
        _service.Alterar(_cenario.Corrente.Id, new ContaRequestDTO { Descricao = "Nubank" }, MockHelper.Auth(), null);

        var conta = _cenario.Contas.FindById(_cenario.Corrente.Id)!;
        Assert.Equal("Nubank", conta.Descricao);
        Assert.Equal(100m, conta.SaldoInicial);
    }

    [Fact]
    public void Alterar_ContaDeOutroUsuario_LancaNaoEncontrada()
    {
        var ex = Assert.Throws<RegraNegocioException>(() =>
            _service.Alterar(_cenario.ContaDoOutro.Id, new ContaRequestDTO { Descricao = "Invasão" }, MockHelper.Auth(), null));

        Assert.Equal(ContaService.MensagemNaoEncontrada, ex.Message);
        Assert.Equal("Conta do outro", _cenario.ContaDoOutro.Descricao);
    }

    [Fact]
    public void Excluir_ContaComLancamentos_LancaRegraNegocioENaoRemove()
    {
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 1m, DateTime.Today);

        Assert.Throws<RegraNegocioException>(() => _service.Excluir(_cenario.Corrente.Id, MockHelper.Auth(), null));
        Assert.NotNull(_cenario.Contas.FindById(_cenario.Corrente.Id));
    }

    [Fact]
    public void Excluir_ContaSemLancamentos_Remove()
    {
        _service.Excluir(_cenario.Poupanca.Id, MockHelper.Auth(), null);

        Assert.Null(_cenario.Contas.FindById(_cenario.Poupanca.Id));
    }

    [Fact]
    public void Excluir_ContaUsadaEmLancamentoFixo_LancaRegraNegocio()
    {
        _cenario.Fixos.Dados.Add(new App.Domain.Entities.LancamentoFixo
        {
            Id = 1,
            Descricao = "Aluguel",
            ContaId = _cenario.Poupanca.Id,
            CategoriaId = _cenario.Mercado.Id,
            UsuarioId = Cenario.Usuario
        });

        var ex = Assert.Throws<RegraNegocioException>(() => _service.Excluir(_cenario.Poupanca.Id, MockHelper.Auth(), null));
        Assert.Contains("lançamentos fixos", ex.Message);
    }
}
