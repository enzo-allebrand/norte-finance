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

public class FaturaServiceTests
{
    private readonly Cenario _cenario = new();
    private readonly Conta _cartao = new()
    {
        Id = 12,
        Descricao = "Cartão",
        UsuarioId = Cenario.Usuario,
        Tipo = TipoConta.Cartao,
        Limite = 1000m,
        DiaFechamento = 10,
        DiaVencimento = 17
    };
    private readonly TransacaoService _transacoes;
    private readonly FaturaService _service;

    public FaturaServiceTests()
    {
        _cenario.Contas.Dados.Add(_cartao);
        _transacoes = new TransacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, MockHelper.CriarUnitOfWork(), Substitute.For<ILogService>());
        _service = new FaturaService(_cenario.Contas, _cenario.Transacoes, _transacoes);
    }

    private void Comprar(int id, decimal valor, DateTime data)
        => _cenario.Lancar(id, _cartao, _cenario.Mercado, TipoTransacao.Despesa, valor, data);

    private void Pagar(int id, decimal valor, DateTime data)
        => _cenario.Lancar(id, _cartao, _cenario.Transferencia, TipoTransacao.Receita, valor, data, transferenciaId: Guid.NewGuid());

    [Theory]
    [InlineData("2026-03-09", 10, "2026-03-01")]
    [InlineData("2026-03-10", 10, "2026-04-01")]
    [InlineData("2026-12-20", 10, "2027-01-01")]
    [InlineData("2026-02-27", 31, "2026-02-01")]
    [InlineData("2026-02-28", 31, "2026-03-01")]
    public void MesDaFatura_CompraNoFechamentoVaiParaASeguinte(string compra, int fechamento, string esperado)
    {
        Assert.Equal(DateOnly.Parse(esperado), FaturaService.MesDaFatura(DateOnly.Parse(compra), fechamento));
    }

    [Theory]
    [InlineData(10, 17, "2026-03-17")]
    [InlineData(25, 5, "2026-04-05")]
    public void Vencimento_EOPrimeiroDiaDepoisDoFechamento(int fechamento, int vencimento, string esperado)
    {
        Assert.Equal(DateOnly.Parse(esperado), FaturaService.Vencimento(new DateOnly(2026, 3, 1), fechamento, vencimento));
    }

    [Fact]
    public void Obter_SemMes_EscolheAMaisAntigaPorPagar()
    {
        Comprar(1, 100m, new DateTime(2026, 2, 20));
        Comprar(2, 50m, new DateTime(2026, 3, 15));

        var fatura = _service.Obter(12, null, MockHelper.Auth(), new DateOnly(2026, 3, 20));

        Assert.Equal(("2026-03", "fechada", 100m), (fatura.Mes, fatura.Situacao, fatura.Restante));
        Assert.Equal(850m, fatura.LimiteDisponivel);
        Assert.Equal(1, Assert.Single(fatura.Lancamentos).Id);
    }

    [Fact]
    public void Obter_PagamentoQuitaDaMaisAntigaParaANova()
    {
        Comprar(1, 100m, new DateTime(2026, 2, 20));
        Comprar(2, 50m, new DateTime(2026, 3, 15));
        Pagar(3, 120m, new DateTime(2026, 3, 17));
        var hoje = new DateOnly(2026, 3, 20);

        var marco = _service.Obter(12, "2026-03", MockHelper.Auth(), hoje);
        var abril = _service.Obter(12, null, MockHelper.Auth(), hoje);

        Assert.Equal(("paga", 0m), (marco.Situacao, marco.Restante));
        Assert.Equal(("2026-04", "aberta", 20m, 30m), (abril.Mes, abril.Situacao, abril.Pago, abril.Restante));
    }

    [Fact]
    public void Obter_ContaComumOuDeOutroUsuario_LancaRegraNegocio()
    {
        Assert.Throws<RegraNegocioException>(() => _service.Obter(_cenario.Corrente.Id, null, MockHelper.Auth()));
        Assert.Throws<RegraNegocioException>(() => _service.Obter(12, null, MockHelper.Auth(Cenario.OutroUsuario)));
    }

    [Fact]
    public void Pagar_ViraTransferenciaDaConta()
    {
        _service.Pagar(new PagarFaturaRequestDTO { ContaId = 12, ContaOrigemId = 10, Valor = 80m }, MockHelper.Auth(), null);

        Assert.Equal(2, _cenario.Transacoes.Dados.Count);
        Assert.All(_cenario.Transacoes.Dados, x => Assert.NotNull(x.TransferenciaId));
    }

    [Fact]
    public void Incluir_Parcelado_SomaOTotalComCentavosNaPrimeira()
    {
        _transacoes.Incluir(new TransacaoRequestDTO
        {
            Descricao = "Geladeira",
            Valor = 100m,
            Tipo = "D",
            ContaId = 12,
            CategoriaId = 31,
            Parcelas = 3,
            DataTransacao = new DateTime(2026, 1, 31, 10, 0, 0)
        }, MockHelper.Auth(), null);

        var parcelas = _cenario.Transacoes.Dados;
        Assert.Equal([33.34m, 33.33m, 33.33m], parcelas.Select(x => x.Valor));
        Assert.Equal([31, 28, 31], parcelas.Select(x => x.DataTransacao.Day));
        Assert.Single(parcelas.Select(x => x.ParcelamentoId).Distinct());
    }

    [Fact]
    public void Incluir_ParceladoForaDoCartao_LancaRegraNegocio()
    {
        Assert.Throws<RegraNegocioException>(() => _transacoes.Incluir(new TransacaoRequestDTO
        {
            Descricao = "X",
            Valor = 100m,
            Tipo = "D",
            ContaId = 10,
            CategoriaId = 31,
            Parcelas = 3
        }, MockHelper.Auth(), null));
    }

    [Fact]
    public void Excluir_UmaParcela_RemoveACompraInteira()
    {
        var primeira = _transacoes.Incluir(new TransacaoRequestDTO
        {
            Descricao = "TV",
            Valor = 90m,
            Tipo = "D",
            ContaId = 12,
            CategoriaId = 31,
            Parcelas = 3
        }, MockHelper.Auth(), null);
        Comprar(5, 10m, DateTime.Now);

        new LancamentoExclusaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, _cenario.Fixos, _cenario.ContasPagar,
                new LancamentosExcluidos(), MockHelper.CriarUnitOfWork(), Substitute.For<ILogService>())
            .Excluir(primeira.Id, false, MockHelper.Auth(), null);

        Assert.Equal(5, Assert.Single(_cenario.Transacoes.Dados).Id);
    }

    [Fact]
    public void ParcelasFuturas_FicamForaDasUltimasEDoExtratoAteHoje()
    {
        _transacoes.Incluir(new TransacaoRequestDTO
        {
            Descricao = "TV",
            Valor = 90m,
            Tipo = "D",
            ContaId = 12,
            CategoriaId = 31,
            Parcelas = 3
        }, MockHelper.Auth(), null);
        _cenario.Transacoes.Dados.ForEach(x => { x.Conta = _cartao; x.Categoria = _cenario.Mercado; });

        Assert.Single(_transacoes.ListarUltimas(MockHelper.Auth(), 8));
        Assert.Equal(1, _transacoes.ListarPagina(new TransacaoFiltroDTO { SemFuturos = true }, 1, 50, MockHelper.Auth()).Quantidade);
        Assert.Equal((3, 90m), _transacoes.ListarPagina(new TransacaoFiltroDTO(), 1, 2, MockHelper.Auth()) is var p ? (p.Quantidade, p.TotalDespesas) : default);
    }

    [Fact]
    public void Transferir_APartirDoCartao_LancaRegraNegocio()
    {
        Assert.Throws<RegraNegocioException>(() => _transacoes.Transferir(
            new TransferenciaRequestDTO { ContaOrigemId = 12, ContaDestinoId = 10, Valor = 10m, Descricao = "x" }, MockHelper.Auth(), null));
    }

    [Theory]
    [InlineData(30, "2026-01-29")]
    [InlineData(30, "2026-02-28")]
    [InlineData(30, "2026-01-30")]
    [InlineData(31, "2026-01-31")]
    [InlineData(29, "2027-02-28")]
    [InlineData(10, "2026-01-10")]
    public void Parcelas_CaemUmaEmCadaFatura(int fechamento, string compra)
    {
        _cartao.DiaFechamento = fechamento;
        _transacoes.Incluir(new TransacaoRequestDTO
        {
            Descricao = "TV",
            Valor = 1400m,
            Tipo = "D",
            ContaId = 12,
            CategoriaId = 31,
            Parcelas = 14,
            DataTransacao = DateTime.Parse(compra + "T10:00:00")
        }, MockHelper.Auth(), null);

        var faturas = _cenario.Transacoes.Dados.OrderBy(x => x.Parcela)
            .Select(x => FaturaService.MesDaFatura(DateOnly.FromDateTime(x.DataTransacao), fechamento)).ToList();
        Assert.Equal(Enumerable.Range(0, 14).Select(faturas[0].AddMonths), faturas);
        Assert.Equal(DateTime.Parse(compra + "T10:00:00"), _cenario.Transacoes.Dados.Min(x => x.DataTransacao));
    }

    [Fact]
    public void Saldo_ContaIgnoraFuturoECartaoNao()
    {
        var agregados = new[]
        {
            new SaldoAgregadoDTO(10, TipoTransacao.Receita, false, 3000m, true),
            new SaldoAgregadoDTO(10, TipoTransacao.Despesa, false, 40m, false),
            new SaldoAgregadoDTO(12, TipoTransacao.Despesa, false, 200m, true)
        };

        Assert.Equal(60m, ContaService.MontarSaldo(_cenario.Corrente, agregados).SaldoAtual);
        Assert.Equal(800m, ContaService.MontarSaldo(_cartao, agregados).LimiteDisponivel);
    }
}
