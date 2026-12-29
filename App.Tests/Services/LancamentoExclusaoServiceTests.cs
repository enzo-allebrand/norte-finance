using App.Application.Services;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class LancamentoExclusaoServiceTests
{
    private readonly Cenario _cenario = new();
    private readonly LancamentoExclusaoService _service;

    public LancamentoExclusaoServiceTests()
    {
        _service = new LancamentoExclusaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, _cenario.Fixos,
            _cenario.ContasPagar, new LancamentosExcluidos(), MockHelper.CriarUnitOfWork(), Substitute.For<ILogService>());
    }

    private Transacao Gasto(int id = 1)
        => _cenario.Lancar(id, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 5m, DateTime.Today);

    [Fact]
    public void Excluir_Transferencia_RemoveEDesfazTrazAsDuasPontas()
    {
        var id = Guid.NewGuid();
        var saida = _cenario.Lancar(1, _cenario.Corrente, _cenario.Transferencia, TipoTransacao.Despesa, 30m, DateTime.Today, transferenciaId: id);
        _cenario.Lancar(2, _cenario.Poupanca, _cenario.Transferencia, TipoTransacao.Receita, 30m, DateTime.Today, transferenciaId: id);
        Gasto(3);

        var codigo = _service.Excluir(saida.Id, excluirPar: true, MockHelper.Auth(), null);
        Assert.Equal(3, Assert.Single(_cenario.Transacoes.Dados).Id);

        _service.Desfazer(codigo, MockHelper.Auth(), null);
        Assert.Equal([1, 2, 3], _cenario.Transacoes.Dados.Select(x => x.Id).Order());
    }

    [Fact]
    public void Excluir_Parcela_RemoveEDesfazTrazACompraInteira()
    {
        var compra = Guid.NewGuid();
        for (var i = 1; i <= 3; i++)
        {
            Gasto(i).ParcelamentoId = compra;
        }

        var codigo = _service.Excluir(2, true, MockHelper.Auth(), null);
        Assert.Empty(_cenario.Transacoes.Dados);

        _service.Desfazer(codigo, MockHelper.Auth(), null);
        Assert.Equal(3, _cenario.Transacoes.Dados.Count);
    }

    [Fact]
    public void Excluir_LancamentoDeOutroUsuario_NaoRemove()
    {
        var t = _cenario.Lancar(1, _cenario.ContaDoOutro, _cenario.CategoriaDoOutro, TipoTransacao.Despesa, 10m, DateTime.Today);

        Assert.Throws<RegraNegocioException>(() => _service.Excluir(t.Id, true, MockHelper.Auth(), null));
        Assert.Single(_cenario.Transacoes.Dados);
    }

    [Fact]
    public void Desfazer_DuasVezesOuPorOutroUsuario_LancaRegraNegocio()
    {
        var codigo = _service.Excluir(Gasto().Id, true, MockHelper.Auth(), null);

        Assert.Throws<RegraNegocioException>(() => _service.Desfazer(codigo, MockHelper.Auth(Cenario.OutroUsuario), null));
        _service.Desfazer(codigo, MockHelper.Auth(), null);
        Assert.Throws<RegraNegocioException>(() => _service.Desfazer(codigo, MockHelper.Auth(), null));
        Assert.Single(_cenario.Transacoes.Dados);
    }

    [Fact]
    public void Desfazer_PagamentoDeConta_VoltaAFicarPaga()
    {
        var gasto = Gasto();
        var conta = new ContaPagar { Id = 7, UsuarioId = Cenario.Usuario, TransacaoId = gasto.Id };
        _cenario.ContasPagar.Dados.Add(conta);
        var codigo = _service.Excluir(gasto.Id, true, MockHelper.Auth(), null);
        conta.TransacaoId = null; // a FK faz isto no banco

        _service.Desfazer(codigo, MockHelper.Auth(), null);

        Assert.Equal(gasto.Id, conta.TransacaoId);
    }

    [Fact]
    public void Desfazer_ContaPagaDeNovo_LancaRegraNegocio()
    {
        var gasto = Gasto();
        var conta = new ContaPagar { Id = 7, UsuarioId = Cenario.Usuario, TransacaoId = gasto.Id };
        _cenario.ContasPagar.Dados.Add(conta);
        var codigo = _service.Excluir(gasto.Id, true, MockHelper.Auth(), null);
        conta.TransacaoId = 99;

        Assert.Throws<RegraNegocioException>(() => _service.Desfazer(codigo, MockHelper.Auth(), null));
        Assert.Empty(_cenario.Transacoes.Dados);
    }

    [Fact]
    public void Desfazer_FixoExcluidoDepois_VoltaSemOVinculo()
    {
        var gasto = Gasto();
        gasto.LancamentoFixoId = 50;
        var codigo = _service.Excluir(gasto.Id, true, MockHelper.Auth(), null);

        _service.Desfazer(codigo, MockHelper.Auth(), null);

        Assert.Null(Assert.Single(_cenario.Transacoes.Dados).LancamentoFixoId);
    }

    [Fact]
    public void Desfazer_ContaExcluidaDepois_LancaRegraNegocio()
    {
        var codigo = _service.Excluir(Gasto().Id, true, MockHelper.Auth(), null);
        _cenario.Contas.Dados.Remove(_cenario.Corrente);

        Assert.Throws<RegraNegocioException>(() => _service.Desfazer(codigo, MockHelper.Auth(), null));
        Assert.Empty(_cenario.Transacoes.Dados);
    }
}
