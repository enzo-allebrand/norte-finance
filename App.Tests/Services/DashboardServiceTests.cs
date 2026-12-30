using App.Application.Services;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class DashboardServiceTests
{
    private readonly Cenario _cenario = new();
    private readonly RepositorioFake<App.Domain.Entities.Orcamento> _orcamentos = new();
    private readonly DashboardService _service;

    public DashboardServiceTests()
    {
        var log = Substitute.For<ILogService>();
        var transacaoService = new TransacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, MockHelper.CriarUnitOfWork(), log);
        var contaService = new ContaService(_cenario.Contas, _cenario.Transacoes, _cenario.Fixos, transacaoService, MockHelper.CriarUnitOfWork(), log);
        var contaPagar = new ContaPagarService(_cenario.ContasPagar, _cenario.Categorias, transacaoService, MockHelper.CriarUnitOfWork(), log);
        var orcamento = new OrcamentoService(_orcamentos, _cenario.Categorias, _cenario.Transacoes, log);
        _service = new DashboardService(contaService, transacaoService, contaPagar, orcamento);
    }

    [Fact]
    public void Resumo_TotaisNaoContamTransferenciasMasOSaldoGeralSim()
    {
        var transferencia = Guid.NewGuid();
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Salario, TipoTransacao.Receita, 500m, new DateTime(2026, 1, 1));
        _cenario.Lancar(2, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 120m, new DateTime(2026, 1, 2));
        _cenario.Lancar(3, _cenario.Corrente, _cenario.Transferencia, TipoTransacao.Despesa, 200m, new DateTime(2026, 1, 3), transferenciaId: transferencia);
        _cenario.Lancar(4, _cenario.Poupanca, _cenario.Transferencia, TipoTransacao.Receita, 200m, new DateTime(2026, 1, 3), transferenciaId: transferencia);

        var resumo = _service.Resumo(MockHelper.Auth());

        Assert.Equal(500m, resumo.TotalReceitas);
        Assert.Equal(120m, resumo.TotalDespesas);
        // Saldo inicial 100 + 500 - 120 (a transferência só move entre as contas).
        Assert.Equal(480m, resumo.SaldoGeral);
        Assert.Equal(2, resumo.Contas.Count);
        Assert.Equal(4, resumo.UltimasTransacoes.Count);
    }

    [Fact]
    public void Resumo_SomaOsLancamentosUmaVezSo()
    {
        var transacaoService = Substitute.For<ITransacaoService>();
        transacaoService.AgregarSaldos(Cenario.Usuario).Returns([]);
        transacaoService.ListarUltimas(Arg.Any<App.Domain.DTO.Auth.AuthData>(), Arg.Any<int>()).Returns([]);
        var contaService = new ContaService(_cenario.Contas, _cenario.Transacoes, _cenario.Fixos, transacaoService, MockHelper.CriarUnitOfWork(), Substitute.For<ILogService>());

        var contaPagar = Substitute.For<IContaPagarService>();
        var orcamento = Substitute.For<IOrcamentoService>();
        orcamento.Listar(Arg.Any<App.Domain.DTO.Auth.AuthData>()).Returns([]);

        new DashboardService(contaService, transacaoService, contaPagar, orcamento).Resumo(MockHelper.Auth());

        transacaoService.Received(1).AgregarSaldos(Cenario.Usuario);
    }

    [Fact]
    public void Resumo_LimitaAsUltimasMovimentacoes()
    {
        for (var i = 1; i <= 12; i++)
        {
            _cenario.Lancar(i, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 1m, new DateTime(2026, 1, i));
        }

        var resumo = _service.Resumo(MockHelper.Auth());

        Assert.Equal(DashboardService.QuantidadeUltimas, resumo.UltimasTransacoes.Count);
        Assert.Equal(12, resumo.UltimasTransacoes[0].Id);
    }
}
