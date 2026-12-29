using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

// Contas a pagar, orçamento e painel.
public class PlanejamentoServiceTests
{
    private readonly Cenario _cenario = new();
    private readonly RepositorioFake<Orcamento> _orcamentos = new();
    private readonly ContaPagarService _contasPagar;
    private readonly OrcamentoService _orcamento;
    private readonly PainelService _painel;

    public PlanejamentoServiceTests()
    {
        var log = Substitute.For<ILogService>();
        var uow = MockHelper.CriarUnitOfWork();
        var transacoes = new TransacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, uow, log);
        _contasPagar = new ContaPagarService(_cenario.ContasPagar, _cenario.Categorias, transacoes, uow, log);
        _orcamento = new OrcamentoService(_orcamentos, _cenario.Categorias, _cenario.Transacoes, log);
        _painel = new PainelService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias);
    }

    private ContaPagar CadastrarConta(bool mensal, DateOnly vencimento)
    {
        _contasPagar.Incluir(new ContaPagarRequestDTO
        {
            Descricao = "Aluguel",
            Valor = 900m,
            Vencimento = vencimento,
            CategoriaId = 31,
            Mensal = mensal
        }, MockHelper.Auth(), null);
        return _cenario.ContasPagar.Dados[^1];
    }

    [Fact]
    public void Pagar_Mensal_LancaDespesaECriaAProximaMantendoODia()
    {
        var conta = CadastrarConta(true, new DateOnly(2026, 1, 31));

        _contasPagar.Pagar(conta.Id, new PagarContaRequestDTO { ContaId = 10, Valor = 910m }, MockHelper.Auth(), null);
        var fevereiro = _cenario.ContasPagar.Dados[^1];
        _contasPagar.Pagar(fevereiro.Id, new PagarContaRequestDTO { ContaId = 10 }, MockHelper.Auth(), null);

        Assert.Equal([910m, 900m], _cenario.Transacoes.Dados.Select(x => x.Valor));
        Assert.Equal(new DateOnly(2026, 2, 28), fevereiro.Vencimento);
        Assert.Equal(new DateOnly(2026, 3, 31), _cenario.ContasPagar.Dados[^1].Vencimento);
    }

    [Fact]
    public void Pagar_DeNovoDepoisDeReaberta_NaoDuplicaAProxima()
    {
        var conta = CadastrarConta(true, new DateOnly(2026, 1, 10));
        _contasPagar.Pagar(conta.Id, new PagarContaRequestDTO { ContaId = 10 }, MockHelper.Auth(), null);

        // Lançamento excluído no extrato: o banco zera TransacaoId.
        conta.TransacaoId = null;
        _contasPagar.Pagar(conta.Id, new PagarContaRequestDTO { ContaId = 10 }, MockHelper.Auth(), null);

        Assert.Equal(2, _cenario.ContasPagar.Dados.Count);
    }

    [Fact]
    public void Pagar_JaPagaOuDeOutroUsuario_LancaRegraNegocio()
    {
        var conta = CadastrarConta(false, new DateOnly(2026, 1, 10));

        Assert.Throws<RegraNegocioException>(() => _contasPagar.Pagar(conta.Id, new PagarContaRequestDTO { ContaId = 20 }, MockHelper.Auth(Cenario.OutroUsuario), null));
        _contasPagar.Pagar(conta.Id, new PagarContaRequestDTO { ContaId = 10 }, MockHelper.Auth(), null);
        Assert.Throws<RegraNegocioException>(() => _contasPagar.Pagar(conta.Id, new PagarContaRequestDTO { ContaId = 10 }, MockHelper.Auth(), null));
        Assert.Single(_cenario.Transacoes.Dados);
    }

    [Fact]
    public void Incluir_CategoriaDeReceita_LancaRegraNegocio()
    {
        Assert.Throws<RegraNegocioException>(() => _contasPagar.Incluir(new ContaPagarRequestDTO
        {
            Descricao = "X",
            Valor = 1m,
            Vencimento = new DateOnly(2026, 1, 1),
            CategoriaId = 30
        }, MockHelper.Auth(), null));
    }

    [Fact]
    public void Orcamento_SalvarDeNovoSubstituiESomaSoOMesAtual()
    {
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 90m, DateTime.Today);
        _cenario.Lancar(2, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 500m, DateTime.Today.AddMonths(-2));

        _orcamento.Salvar(new OrcamentoRequestDTO { CategoriaId = 31, Valor = 500m }, MockHelper.Auth(), null);
        _orcamento.Salvar(new OrcamentoRequestDTO { CategoriaId = 31, Valor = 100m }, MockHelper.Auth(), null);

        var limite = Assert.Single(_orcamento.Listar(MockHelper.Auth()));
        Assert.Equal((100m, 90m, 90m), (limite.Valor, limite.Gasto, limite.Percentual));
        Assert.Empty(_orcamento.Listar(MockHelper.Auth(Cenario.OutroUsuario)));
    }

    [Fact]
    public void Painel_IgnoraTransferenciaEFuturoNosTotaisECarregaSaldoAnterior()
    {
        var hoje = new DateOnly(2026, 3, 15);
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Salario, TipoTransacao.Receita, 1000m, new DateTime(2025, 12, 5));
        _cenario.Lancar(2, _cenario.Corrente, _cenario.Salario, TipoTransacao.Receita, 400m, new DateTime(2026, 2, 5));
        _cenario.Lancar(3, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 100m, new DateTime(2026, 3, 2));
        _cenario.Lancar(4, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 70m, new DateTime(2026, 4, 2));
        _cenario.Lancar(5, _cenario.Corrente, _cenario.Transferencia, TipoTransacao.Despesa, 30m, new DateTime(2026, 3, 3), transferenciaId: Guid.NewGuid());
        _cenario.Lancar(6, _cenario.Poupanca, _cenario.Transferencia, TipoTransacao.Receita, 30m, new DateTime(2026, 3, 3), transferenciaId: Guid.NewGuid());

        var painel = _painel.Obter(2, MockHelper.Auth(), hoje);

        Assert.Equal((400m, 100m, 75m), (painel.TotalReceitas, painel.TotalDespesas, painel.PercentualPoupado));
        // 100 de saldo inicial + 1000 de dezembro + 400 de fevereiro.
        Assert.Equal([1500m, 1400m], painel.Meses.Select(x => x.Saldo));
        Assert.Equal((15, 28), (painel.AcumuladoMesAtual.Count, painel.AcumuladoMesAnterior.Count));
        Assert.Equal(100m, painel.AcumuladoMesAtual[^1]);
        Assert.Equal(100m, Assert.Single(painel.Categorias).Percentual);
        Assert.Equal(3, Assert.Single(painel.MaioresGastos).Id);
    }

    [Fact]
    public void Painel_SemLancamentos_NaoDivideporZero()
    {
        var painel = _painel.Obter(6, MockHelper.Auth());

        Assert.Null(painel.PercentualPoupado);
        Assert.Empty(painel.Categorias);
        Assert.Equal(6, painel.Meses.Count);
    }

    [Fact]
    public void Painel_SaldoDesde_MantemOSaldoDeHojeEReconstroiOAnterior()
    {
        _cenario.Corrente.SaldoDesde = new DateOnly(2026, 3, 10);
        _cenario.Lancar(901, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 40m, new DateTime(2026, 3, 5));
        _cenario.Lancar(902, _cenario.Corrente, _cenario.Salario, TipoTransacao.Receita, 10m, new DateTime(2026, 2, 5));
        _cenario.Lancar(903, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 15m, new DateTime(2026, 3, 12));

        var painel = _painel.Obter(3, MockHelper.Auth(), new DateOnly(2026, 3, 15));

        // 100 em 10/03: antes dos 40 gastos eram 140, e antes dos 10 recebidos, 130.
        Assert.Equal([130m, 140m, 85m], painel.Meses.Select(x => x.Saldo));
    }
}
