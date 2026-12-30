using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Infrastructure;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class CofrinhoServiceTests
{
    // Segunda, 02/03/2026. Taxa de 0,05% ao dia.
    private static readonly DateOnly Segunda = new(2026, 3, 2);
    private const decimal Taxa = 0.05m;

    private readonly Cenario _cenario = new();
    private readonly RepositorioFake<TaxaCdi> _taxas = new();
    private readonly ITaxaCdiClient _cliente = Substitute.For<ITaxaCdiClient>();
    private readonly CofrinhoService _service;
    private readonly TransacaoService _transacoes;
    private readonly ContaService _contas;
    private readonly LancamentoExclusaoService _exclusao;
    private readonly Conta _cofrinho = new()
    {
        Id = 12,
        Descricao = "Cofrinho",
        Tipo = TipoConta.Cofrinho,
        SaldoInicial = 10_000m,
        UsuarioId = Cenario.Usuario,
        PercentualCdi = 100m,
        RendimentoAte = Segunda.AddDays(-1),
        TrocoContaId = 10,
        TrocoMultiplicador = 5
    };

    public CofrinhoServiceTests()
    {
        _cenario.Contas.Dados.Add(_cofrinho);
        var log = Substitute.For<ILogService>();
        var uow = MockHelper.CriarUnitOfWork();
        _service = new CofrinhoService(_cenario.Contas, _cenario.Transacoes, _cenario.Categorias, _taxas, _cliente, uow, log, Substitute.For<ILogErroService>());
        _transacoes = new TransacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, uow, log);
        _contas = new ContaService(_cenario.Contas, _cenario.Transacoes, _cenario.Fixos, _transacoes, uow, log);
        _exclusao = new LancamentoExclusaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, _cenario.Fixos,
            _cenario.ContasPagar, new LancamentosExcluidos(), uow, log);
        Publicar(Segunda, Segunda.AddDays(1), Segunda.AddDays(2), Segunda.AddDays(3), Segunda.AddDays(4), Segunda.AddDays(7));
    }

    // O Banco Central só devolve os dias publicados dentro do período pedido.
    private void Publicar(params DateOnly[] dias)
        => _cliente.Buscar(default, default, default).ReturnsForAnyArgs(c => dias
            .Where(d => d >= c.ArgAt<DateOnly>(0) && d <= c.ArgAt<DateOnly>(1)).Select(d => (d, Taxa)).ToList());

    private Task<int> Render(DateOnly hoje) => _service.Render(hoje, TestContext.Current.CancellationToken);

    private TransacaoDTO Gastar(decimal valor, DateTime? data = null, int conta = 10, string tipo = "D")
        => _transacoes.Incluir(new TransacaoRequestDTO
        {
            Descricao = "Mercado",
            Valor = valor,
            Tipo = tipo,
            ContaId = conta,
            CategoriaId = tipo == "D" ? 31 : 30,
            DataTransacao = data
        }, MockHelper.Auth(), null);

    private List<Transacao> DoTroco() => _cenario.Transacoes.Dados.Where(x => x.TrocoDeId is not null).ToList();

    [Fact]
    public async Task Render_VariosDias_CompoeEmUmLancamentoPorMes()
    {
        Assert.Equal(1, await Render(Segunda.AddDays(3)));

        // 5,00 + 5,0025 + 5,005: os centavos truncados voltam nos dias seguintes.
        var rendimento = Assert.Single(_cenario.Transacoes.Dados);
        Assert.Equal((15.00m, TipoTransacao.Receita, 12, new DateTime(2026, 3, 4)), (rendimento.Valor, rendimento.Tipo, rendimento.ContaId, rendimento.DataTransacao));

        await Render(Segunda.AddDays(4));
        Assert.Equal((20.01m, new DateTime(2026, 3, 5)), (Assert.Single(_cenario.Transacoes.Dados).Valor, rendimento.DataTransacao));
    }

    [Fact]
    public async Task Render_DeNovoNoMesmoDia_NaoRendeDuasVezes()
    {
        await Render(Segunda.AddDays(1));
        Assert.Equal(0, await Render(Segunda.AddDays(1)));
        Assert.Equal(5m, Assert.Single(_cenario.Transacoes.Dados).Valor);
    }

    [Fact]
    public async Task Render_TaxaAindaNaoPublicada_EsperaSemPularODia()
    {
        Publicar();
        Assert.Equal(0, await Render(Segunda.AddDays(1)));
        Assert.Equal(Segunda.AddDays(-1), _cofrinho.RendimentoAte);

        Publicar(Segunda);
        Assert.Equal(1, await Render(Segunda.AddDays(1)));
    }

    [Fact]
    public async Task Render_FimDeSemana_NaoConsultaONovoDia()
    {
        _cofrinho.RendimentoAte = Segunda.AddDays(4);
        Assert.Equal(0, await Render(Segunda.AddDays(7)));
        await _cliente.DidNotReceiveWithAnyArgs().Buscar(default, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Render_SaldoBaixo_AcumulaFracaoDeCentavo()
    {
        _cofrinho.SaldoInicial = 8m; // 0,004 por dia

        await Render(Segunda.AddDays(1));
        Assert.Empty(_cenario.Transacoes.Dados);

        await Render(Segunda.AddDays(3));
        Assert.Equal(0.01m, Assert.Single(_cenario.Transacoes.Dados).Valor);
    }

    [Fact]
    public async Task Render_DepositoNoMeio_SoRendeAPartirDele_EPercentualConta()
    {
        _cofrinho.SaldoInicial = 0m;
        _cofrinho.PercentualCdi = 110m;
        _cenario.Lancar(1, _cofrinho, _cenario.Transferencia, TipoTransacao.Receita, 10_000m, Segunda.AddDays(1).ToDateTime(new TimeOnly(9, 0)));

        await Render(Segunda.AddDays(2));
        Assert.Equal(5.50m, _cenario.Transacoes.Dados.Single(x => x.IdentificadorBanco is not null).Valor);
    }

    [Fact]
    public async Task Render_SemPercentual_Ignora()
    {
        _cofrinho.PercentualCdi = null;
        Assert.Equal(0, await Render(Segunda.AddDays(3)));
    }

    [Theory]
    [InlineData(10_030.5, TipoTransacao.Receita, 30.5)]
    [InlineData(9_990, TipoTransacao.Despesa, 10)]
    public void Ajustar_LancaADiferenca(decimal saldo, TipoTransacao tipo, decimal valor)
    {
        _service.Ajustar(12, new AjustarCofrinhoRequestDTO { Saldo = saldo }, MockHelper.Auth(), null);

        var ajuste = Assert.Single(_cenario.Transacoes.Dados);
        Assert.Equal((tipo, valor), (ajuste.Tipo, ajuste.Valor));
        Assert.Equal(saldo, _contas.Listar(MockHelper.Auth()).Single(x => x.Id == 12).SaldoAtual);
        Assert.Equal(DateOnly.FromDateTime(DateTime.Today).AddDays(-1), _cofrinho.RendimentoAte);
    }

    [Fact]
    public void Ajustar_DeOutroUsuarioOuContaComum_Recusa()
    {
        var request = new AjustarCofrinhoRequestDTO { Saldo = 1m };
        Assert.Throws<RegraNegocioException>(() => _service.Ajustar(12, request, MockHelper.Auth(Cenario.OutroUsuario), null));
        Assert.Throws<RegraNegocioException>(() => _service.Ajustar(10, request, MockHelper.Auth(), null));
        Assert.Empty(_cenario.Transacoes.Dados);
    }

    [Fact]
    public void Troco_Despesa_GuardaVezesOMultiplicador()
    {
        Assert.Equal(0.50m, Gastar(29.90m).Troco);

        var pontas = DoTroco();
        Assert.Equal([(TipoTransacao.Despesa, 10, 0.50m), (TipoTransacao.Receita, 12, 0.50m)], pontas.Select(x => (x.Tipo, x.ContaId, x.Valor)));
        Assert.Single(pontas.Select(x => x.TransferenciaId).Distinct());
        Assert.NotNull(pontas[0].TransferenciaId);
    }

    [Fact]
    public void Troco_SoDespesaQueMudaOSaldo()
    {
        _cenario.Corrente.SaldoDesde = DateOnly.FromDateTime(DateTime.Today);

        Assert.Null(Gastar(30m).Troco);
        Assert.Null(Gastar(29.90m, DateTime.Today.AddDays(-1)).Troco);
        Assert.Null(Gastar(29.90m, DateTime.Today.AddDays(1)).Troco);
        Assert.Null(Gastar(29.90m, conta: 11).Troco);
        Assert.Null(Gastar(29.90m, tipo: "R").Troco);
        Assert.Empty(DoTroco());
    }

    [Fact]
    public void Troco_AlterarDespesa_RefazSoSeMudouOValor()
    {
        var id = Gastar(30m).Id;
        TransacaoRequestDTO Pedido(decimal valor, string descricao = "Mercado")
            => new() { Descricao = descricao, Valor = valor, Tipo = "D", ContaId = 10, CategoriaId = 31 };

        Assert.Equal(0.50m, _transacoes.Alterar(id, Pedido(29.90m), MockHelper.Auth(), null).Troco);
        var transferencia = DoTroco()[0].TransferenciaId;

        _transacoes.Alterar(id, Pedido(29.90m, "Feira"), MockHelper.Auth(), null);
        Assert.Equal(transferencia, DoTroco()[0].TransferenciaId);

        _transacoes.Alterar(id, Pedido(29.80m), MockHelper.Auth(), null);
        Assert.Equal([1.00m, 1.00m], DoTroco().Select(x => x.Valor));

        _transacoes.Alterar(id, Pedido(29m), MockHelper.Auth(), null);
        Assert.Empty(DoTroco());
    }

    [Fact]
    public void Troco_AlterarLancamentoImportado_NaoGera()
    {
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 30m, DateTime.Today);
        _transacoes.Alterar(1, new TransacaoRequestDTO { Descricao = "x", Valor = 29.90m, Tipo = "D", ContaId = 10, CategoriaId = 31 }, MockHelper.Auth(), null);
        Assert.Empty(DoTroco());
    }

    [Fact]
    public void Troco_ExcluirDespesa_LevaOTroco_EDesfazerTrazDeVolta()
    {
        var id = Gastar(29.90m).Id;

        var codigo = _exclusao.Excluir(id, true, MockHelper.Auth(), null);
        Assert.Empty(_cenario.Transacoes.Dados);

        _exclusao.Desfazer(codigo, MockHelper.Auth(), null);
        Assert.Equal(3, _cenario.Transacoes.Dados.Count);
        Assert.All(DoTroco(), x => Assert.Equal(id, x.TrocoDeId));
    }

    [Fact]
    public void Cofrinho_NaoRecebeLancamentoDireto_NemPagaCartao()
    {
        Assert.Throws<RegraNegocioException>(() => Gastar(10m, conta: 12));

        _cenario.Poupanca.Tipo = TipoConta.Cartao;
        Assert.Throws<RegraNegocioException>(() => _transacoes.Transferir(
            new TransferenciaRequestDTO { ContaOrigemId = 12, ContaDestinoId = 11, Valor = 5m }, MockHelper.Auth(), null));
    }

    [Fact]
    public void Conta_CofrinhoNovo_ComecaARenderHoje_EValidaOTroco()
    {
        ContaRequestDTO Pedido(int? conta, int? vezes = 2) => new() { Descricao = "Viagem", Cofrinho = true, PercentualCdi = 102m, TrocoContaId = conta, TrocoMultiplicador = vezes };
        void Recusa(ContaRequestDTO pedido) => Assert.Throws<RegraNegocioException>(() => _contas.Incluir(pedido, MockHelper.Auth(), null));

        Recusa(Pedido(10));      // já guarda em outro cofrinho
        Recusa(Pedido(12));      // cofrinho não gera troco
        Recusa(Pedido(20));      // conta de outro usuário
        Recusa(Pedido(11, 11));  // acima do máximo
        Recusa(Pedido(11, null));

        var id = _contas.Incluir(Pedido(11), MockHelper.Auth(), null).Id;
        Assert.Equal(DateOnly.FromDateTime(DateTime.Today).AddDays(-1), _cenario.Contas.FindById(id)!.RendimentoAte);
    }
}
