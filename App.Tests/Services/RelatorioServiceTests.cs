using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class RelatorioServiceTests
{
    private readonly Cenario _cenario = new();
    private readonly RelatorioService _service;

    public RelatorioServiceTests()
    {
        var log = Substitute.For<ILogService>();
        var transacaoService = new TransacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, MockHelper.CriarUnitOfWork(), log);
        var agendaService = new AgendaService(_cenario.DiasSemGasto, _cenario.Transacoes, _cenario.ContasPagar, transacaoService, Substitute.For<ILancamentoFixoService>(), log);
        _service = new RelatorioService(transacaoService, agendaService, _cenario.Contas, _cenario.Categorias, log);

        var transferencia = Guid.NewGuid();
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Salario, TipoTransacao.Receita, 1000m, new DateTime(2026, 1, 30));
        _cenario.Lancar(2, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 300m, new DateTime(2026, 1, 10));
        _cenario.Lancar(3, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 100m, new DateTime(2026, 2, 5));
        _cenario.Lancar(4, _cenario.Corrente, _cenario.Transferencia, TipoTransacao.Despesa, 400m, new DateTime(2026, 2, 6), transferenciaId: transferencia);
        _cenario.Lancar(5, _cenario.Poupanca, _cenario.Transferencia, TipoTransacao.Receita, 400m, new DateTime(2026, 2, 6), transferenciaId: transferencia);
    }

    [Fact]
    public void Extrato_TotaisPorCategoriaEPorMes()
    {
        var r = _service.Extrato(new TransacaoFiltroDTO(), MockHelper.Auth(), null);

        Assert.Equal(5, r.Quantidade);
        Assert.Equal(1400m, r.TotalReceitas);
        Assert.Equal(800m, r.TotalDespesas);
        Assert.Equal(600m, r.Saldo);

        var mercado = r.PorCategoria.Single(x => x.Categoria == "Mercado");
        Assert.Equal(400m, mercado.Total);
        Assert.Equal(2, mercado.Quantidade);
        Assert.Equal(50m, mercado.Percentual);
        Assert.Equal("D", r.PorCategoria[0].Tipo);

        Assert.Equal(["2026-01", "2026-02"], r.PorMes.Select(x => x.Mes));
        Assert.Equal(700m, r.PorMes[0].Saldo);
    }

    [Fact]
    public void Extrato_SemTransferencias_TiraAsDuasPontas()
    {
        var r = _service.Extrato(new TransacaoFiltroDTO { SemTransferencias = true }, MockHelper.Auth(), null);

        Assert.Equal(3, r.Quantidade);
        Assert.Equal(1000m, r.TotalReceitas);
        Assert.Equal(400m, r.TotalDespesas);
        Assert.DoesNotContain(r.PorCategoria, x => x.Categoria == "Transferência");
    }

    [Fact]
    public void Extrato_DescreveOsFiltrosComNomes()
    {
        var r = _service.Extrato(new TransacaoFiltroDTO
        {
            ContaId = _cenario.Corrente.Id,
            CategoriaId = _cenario.Mercado.Id,
            Tipo = "d",
            DataInicio = new DateOnly(2026, 1, 1),
            DataFim = new DateOnly(2026, 1, 31)
        }, MockHelper.Auth(), null);

        Assert.Equal("Conta Corrente", r.Conta);
        Assert.Equal("Mercado", r.Categoria);
        Assert.Equal("Saídas", r.Tipo);
        Assert.Equal(2, Assert.Single(r.Lancamentos).Id);
    }

    [Fact]
    public void Extrato_ContaDeOutroUsuarioNoFiltro_NaoMostraONome()
    {
        var r = _service.Extrato(new TransacaoFiltroDTO { ContaId = _cenario.ContaDoOutro.Id }, MockHelper.Auth(), null);

        Assert.Null(r.Conta);
        Assert.Equal(0, r.Quantidade);
    }

    [Fact]
    public void Extrato_PorDia_IncluiOsDiasMarcadosSemGastos()
    {
        _cenario.DiasSemGasto.Dados.Add(new DiaSemGasto { Id = 1, Data = new DateOnly(2026, 1, 15), UsuarioId = Cenario.Usuario });
        _cenario.DiasSemGasto.Dados.Add(new DiaSemGasto { Id = 2, Data = new DateOnly(2026, 1, 16), UsuarioId = Cenario.OutroUsuario });

        var r = _service.Extrato(new TransacaoFiltroDTO
        {
            DataInicio = new DateOnly(2026, 1, 1),
            DataFim = new DateOnly(2026, 1, 31),
            SemTransferencias = true
        }, MockHelper.Auth(), null);

        Assert.Equal([new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 15), new DateOnly(2026, 1, 30)], r.PorDia.Select(x => x.Data));
        Assert.Equal(300m, r.PorDia[0].Despesas);
        Assert.True(r.PorDia[1].SemGastos);
        Assert.Equal(1, r.DiasSemGastos);
    }

    [Fact]
    public void Extrato_ComFiltroDeCategoria_NaoInformaDiasSemGastos()
    {
        _cenario.DiasSemGasto.Dados.Add(new DiaSemGasto { Id = 1, Data = new DateOnly(2026, 1, 15), UsuarioId = Cenario.Usuario });

        var r = _service.Extrato(new TransacaoFiltroDTO { CategoriaId = _cenario.Mercado.Id }, MockHelper.Auth(), null);

        Assert.Equal(0, r.DiasSemGastos);
        Assert.DoesNotContain(r.PorDia, x => x.SemGastos);
    }
}
