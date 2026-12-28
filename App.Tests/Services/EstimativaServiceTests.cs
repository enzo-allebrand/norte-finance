using App.Application.Services;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class EstimativaServiceTests
{
    private static readonly DateOnly Hoje = new(2026, 3, 15);
    private readonly Cenario _cenario = new();
    private readonly Conta _cartao = new()
    {
        Id = 12,
        Descricao = "Cartão",
        Tipo = TipoConta.Cartao,
        DiaFechamento = 3,
        DiaVencimento = 10,
        UsuarioId = Cenario.Usuario
    };
    private readonly EstimativaService _service;

    public EstimativaServiceTests()
    {
        _cenario.Contas.Dados.Add(_cartao);
        var fixos = new LancamentoFixoService(_cenario.Fixos, _cenario.Transacoes, _cenario.Contas, _cenario.Categorias,
            MockHelper.CriarUnitOfWork(), Substitute.For<ILogService>(), Substitute.For<ILogErroService>());
        _service = new EstimativaService(_cenario.Transacoes, _cenario.Contas, _cenario.ContasPagar, fixos);
    }

    private void Fixo(int conta, decimal valor, int dia, TipoTransacao tipo = TipoTransacao.Despesa, bool ativo = true, int usuario = Cenario.Usuario)
        => _cenario.Fixos.Dados.Add(new LancamentoFixo
        {
            Id = 60 + _cenario.Fixos.Dados.Count,
            Descricao = "Fixo",
            Valor = valor,
            Tipo = tipo,
            ContaId = conta,
            CategoriaId = 31,
            Regra = RegraRecorrencia.DiaDoMes,
            Dia = dia,
            DataInicio = new DateOnly(2026, 1, 1),
            UltimaOcorrencia = Hoje,
            Ativo = ativo,
            UsuarioId = usuario
        });

    private Transacao Compra(int id, Conta conta, decimal valor, DateOnly data, int? fixo = null)
    {
        var t = _cenario.Lancar(id, conta, _cenario.Mercado, TipoTransacao.Despesa, valor, data.ToDateTime(new TimeOnly(10, 0)));
        t.LancamentoFixoId = fixo;
        return t;
    }

    private ContaPagar Conta(decimal valor, DateOnly vencimento, bool mensal = false, int? transacao = null, bool proximaGerada = false)
    {
        var conta = new ContaPagar
        {
            Id = 80 + _cenario.ContasPagar.Dados.Count,
            Descricao = "Luz",
            Valor = valor,
            Vencimento = vencimento,
            DiaVencimento = vencimento.Day,
            Mensal = mensal,
            TransacaoId = transacao,
            ProximaGerada = proximaGerada,
            CategoriaId = 31,
            UsuarioId = Cenario.Usuario
        };
        _cenario.ContasPagar.Dados.Add(conta);
        return conta;
    }

    [Fact]
    public void Obter_MesAtual_SomaFixoLancadoEPrevistoSemAvulsoNemReceita()
    {
        Fixo(10, 100m, dia: 5);
        Fixo(10, 200m, dia: 20);
        Fixo(10, 5000m, dia: 20, TipoTransacao.Receita);
        Fixo(10, 7m, dia: 20, ativo: false);
        Fixo(20, 9m, dia: 20, usuario: Cenario.OutroUsuario);
        Compra(1, _cenario.Corrente, 110m, new DateOnly(2026, 3, 5), fixo: 60);
        Compra(2, _cenario.Corrente, 999m, new DateOnly(2026, 3, 6));

        var estimativa = _service.Obter(null, MockHelper.Auth(), Hoje);

        Assert.Equal(("2026-03", 310m, 310m), (estimativa.Mes, estimativa.Total, estimativa.TotalFixos));
    }

    [Fact]
    public void Obter_FaturaEntraNoMesDoVencimentoComFixoDoCartao()
    {
        Fixo(12, 40m, dia: 20);
        Compra(1, _cartao, 100m, new DateOnly(2026, 3, 2));
        Compra(2, _cartao, 70m, new DateOnly(2026, 3, 3));
        Compra(3, _cartao, 30m, new DateOnly(2026, 4, 2));
        _cenario.Lancar(4, _cartao, _cenario.Transferencia, TipoTransacao.Receita, 100m, new DateTime(2026, 3, 9), transferenciaId: Guid.NewGuid());

        var marco = _service.Obter("2026-03", MockHelper.Auth(), Hoje);
        var abril = _service.Obter("2026-04", MockHelper.Auth(), Hoje);

        Assert.Equal((100m, 100m), (marco.Total, marco.TotalFaturas));
        Assert.Equal((140m, 140m, 0m), (abril.Total, abril.TotalFaturas, abril.TotalFixos));
        Assert.Equal(new DateOnly(2026, 4, 10), Assert.Single(abril.Itens).Data);
    }

    [Fact]
    public void Obter_VencimentoAntesDoFechamento_UsaAFaturaDoMesAnterior()
    {
        _cartao.DiaFechamento = 25;
        _cartao.DiaVencimento = 5;
        Compra(1, _cartao, 100m, new DateOnly(2026, 3, 10));

        Assert.Equal(0m, _service.Obter("2026-03", MockHelper.Auth(), Hoje).Total);
        Assert.Equal(new DateOnly(2026, 4, 5), Assert.Single(_service.Obter("2026-04", MockHelper.Auth(), Hoje).Itens).Data);
    }

    [Fact]
    public void Obter_ContaMensal_RepeteNosProximosMesesSemDuplicar()
    {
        Conta(90m, new DateOnly(2026, 1, 31), mensal: true, transacao: 1, proximaGerada: true);
        Compra(1, _cenario.Corrente, 95m, new DateOnly(2026, 1, 30));
        Conta(90m, new DateOnly(2026, 2, 28), mensal: true).DiaVencimento = 31;
        Conta(50m, new DateOnly(2026, 2, 10));

        Assert.Equal(95m, _service.Obter("2026-01", MockHelper.Auth(), Hoje).TotalContasPagar);
        Assert.Equal(140m, _service.Obter("2026-02", MockHelper.Auth(), Hoje).TotalContasPagar);
        var maio = Assert.Single(_service.Obter("2026-05", MockHelper.Auth(), Hoje).Itens);
        Assert.Equal((new DateOnly(2026, 5, 31), 90m), (maio.Data, maio.Valor));
    }

    [Fact]
    public void Obter_ContaPagaNoCartao_ContaSoNaFatura()
    {
        Conta(90m, new DateOnly(2026, 3, 2), transacao: 1);
        Compra(1, _cartao, 90m, new DateOnly(2026, 3, 2));

        var marco = _service.Obter("2026-03", MockHelper.Auth(), Hoje);

        Assert.Equal((90m, 90m, 0m), (marco.Total, marco.TotalFaturas, marco.TotalContasPagar));
    }

    [Theory]
    [InlineData("2026-13")]
    [InlineData("abc")]
    [InlineData("2028-04")]
    public void Obter_MesInvalidoOuDistante_LancaRegraNegocio(string mes)
        => Assert.Throws<RegraNegocioException>(() => _service.Obter(mes, MockHelper.Auth(), Hoje));

    [Fact]
    public void Obter_VencidasNaoPagas_EntramSoNoMesAtual()
    {
        Conta(500m, new DateOnly(2026, 2, 10));
        Conta(90m, new DateOnly(2026, 1, 20), mensal: true);
        Conta(70m, new DateOnly(2026, 2, 5), transacao: 9);

        var marco = _service.Obter("2026-03", MockHelper.Auth(), Hoje);

        Assert.Equal(500m + 3 * 90m, marco.TotalContasPagar);
        Assert.Equal(90m, _service.Obter("2026-04", MockHelper.Auth(), Hoje).TotalContasPagar);
    }
}
