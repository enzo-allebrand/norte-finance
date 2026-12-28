using App.Application.Services;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class AgendaServiceTests
{
    private readonly Cenario _cenario = new();
    private readonly AgendaService _service;
    private readonly DateOnly _hoje = LancamentoFixoService.Hoje();

    public AgendaServiceTests()
    {
        var log = Substitute.For<ILogService>();
        var uow = MockHelper.CriarUnitOfWork();
        var transacoes = new TransacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, uow, log);
        var fixos = new LancamentoFixoService(_cenario.Fixos, _cenario.Transacoes, _cenario.Contas, _cenario.Categorias,
            uow, log, Substitute.For<ILogErroService>());
        _service = new AgendaService(_cenario.DiasSemGasto, _cenario.Transacoes, _cenario.ContasPagar, transacoes, fixos, log);
    }

    private Transacao Gasto(int id, DateOnly dia, decimal valor, int hora = 12)
        => _cenario.Lancar(id, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, valor, dia.ToDateTime(new TimeOnly(hora, 0)));

    private LancamentoFixo Aluguel(DateOnly inicio, int dia, DateOnly? ultima, bool ativo = true, DateOnly? fim = null, int usuario = Cenario.Usuario)
    {
        var fixo = new LancamentoFixo
        {
            Id = 60 + _cenario.Fixos.Dados.Count,
            Descricao = "Aluguel",
            Valor = 1500m,
            Tipo = TipoTransacao.Despesa,
            ContaId = _cenario.Corrente.Id,
            CategoriaId = _cenario.Mercado.Id,
            Regra = RegraRecorrencia.DiaDoMes,
            Dia = dia,
            DataInicio = inicio,
            DataFim = fim,
            UltimaOcorrencia = ultima,
            Ativo = ativo,
            UsuarioId = usuario
        };
        _cenario.Fixos.Dados.Add(fixo);
        return fixo;
    }

    [Fact]
    public void Mes_TrazTodosOsDias_SomaVariosLancamentosDoMesmoDia()
    {
        var dia = new DateOnly(2026, 2, 10);
        Gasto(1, dia, 30m, hora: 0);
        Gasto(2, dia, 20.5m, hora: 23);
        _cenario.Lancar(3, _cenario.Corrente, _cenario.Salario, TipoTransacao.Receita, 1000m, dia.ToDateTime(new TimeOnly(9, 0)));

        var mes = _service.Mes(2026, 2, MockHelper.Auth());

        Assert.Equal(28, mes.Dias.Count);
        var agenda = mes.Dias.Single(x => x.Data == dia);
        Assert.Equal(3, agenda.Lancamentos.Count);
        Assert.Equal(50.5m, agenda.TotalGastos);
        Assert.Equal(1000m, agenda.TotalReceitas);
        Assert.Equal(50.5m, mes.TotalGastos);
        Assert.Empty(mes.Dias[0].Lancamentos);
    }

    [Fact]
    public void Mes_IgnoraTransferenciasEOutroUsuario()
    {
        var data = new DateTime(2026, 2, 10);
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Transferencia, TipoTransacao.Despesa, 400m, data, transferenciaId: Guid.NewGuid());
        _cenario.Lancar(2, _cenario.ContaDoOutro, _cenario.CategoriaDoOutro, TipoTransacao.Despesa, 99m, data);

        var mes = _service.Mes(2026, 2, MockHelper.Auth());

        Assert.Equal(0m, mes.TotalGastos);
        Assert.All(mes.Dias, x => Assert.Empty(x.Lancamentos));
    }

    [Fact]
    public void Mes_FixoFuturo_ApareceComoPrevistoSemGravarNemSomarNosGastos()
    {
        var futuro = _hoje.AddMonths(2);
        Aluguel(_hoje.AddMonths(-1), 10, ultima: _hoje);

        var mes = _service.Mes(futuro.Year, futuro.Month, MockHelper.Auth());

        var previsto = Assert.Single(mes.Dias.Single(x => x.Data.Day == 10).Previstos);
        Assert.Equal(1500m, previsto.Valor);
        Assert.Equal("Conta Corrente", previsto.ContaDescricao);
        Assert.Equal(1500m, mes.TotalPrevisto);
        Assert.Equal(0m, mes.TotalGastos);
        Assert.Empty(_cenario.Transacoes.Dados);
    }

    [Fact]
    public void Mes_FixoJaGerado_NaoRepeteComoPrevisto()
    {
        var fixo = Aluguel(new DateOnly(2026, 1, 1), 10, ultima: new DateOnly(2026, 2, 28));
        Gasto(1, new DateOnly(2026, 2, 10), 1500m).LancamentoFixoId = fixo.Id;

        var mes = _service.Mes(2026, 2, MockHelper.Auth());

        Assert.All(mes.Dias, x => Assert.Empty(x.Previstos));
        Assert.Equal(1500m, mes.TotalGastos);
    }

    [Fact]
    public void Mes_FixoPausadoEncerradoOuDeOutroUsuario_NaoApareceComoPrevisto()
    {
        var futuro = _hoje.AddMonths(2);
        Aluguel(_hoje, 10, ultima: _hoje, ativo: false);
        Aluguel(_hoje, 10, ultima: _hoje, fim: _hoje.AddDays(1));
        Aluguel(_hoje, 10, ultima: _hoje, usuario: Cenario.OutroUsuario);

        var mes = _service.Mes(futuro.Year, futuro.Month, MockHelper.Auth());

        Assert.Equal(0m, mes.TotalPrevisto);
    }

    [Theory]
    [InlineData(2026, 13)]
    [InlineData(2026, 0)]
    [InlineData(1500, 1)]
    public void Mes_Invalido_Avisa(int ano, int mes)
        => Assert.Throws<RegraNegocioException>(() => _service.Mes(ano, mes, MockHelper.Auth()));

    [Fact]
    public void MarcarSemGastos_DiaAntigo_NaoCriaLancamentoENaoDuplica()
    {
        var dia = new DateOnly(2026, 2, 3);

        _service.MarcarSemGastos(dia, MockHelper.Auth(), null);
        _service.MarcarSemGastos(dia, MockHelper.Auth(), null);

        Assert.Single(_cenario.DiasSemGasto.Dados);
        Assert.Empty(_cenario.Transacoes.Dados);
        var mes = _service.Mes(2026, 2, MockHelper.Auth());
        Assert.True(mes.Dias[2].SemGastos);
        Assert.False(mes.Dias[2].PodeMarcarSemGastos);
        Assert.Equal(1, mes.DiasSemGastos);
        Assert.Equal(0, _service.Mes(2026, 2, MockHelper.Auth(Cenario.OutroUsuario)).DiasSemGastos);
    }

    [Fact]
    public void MarcarSemGastos_DiaFuturoOuVazio_Avisa()
    {
        Assert.Throws<RegraNegocioException>(() => _service.MarcarSemGastos(LancamentoFixoService.Hoje().AddDays(1), MockHelper.Auth(), null));
        Assert.Throws<RegraNegocioException>(() => _service.MarcarSemGastos(null, MockHelper.Auth(), null));
        Assert.Empty(_cenario.DiasSemGasto.Dados);
    }

    [Fact]
    public void MarcarSemGastos_ComDespesaDigitada_Avisa_MasDeFixoPermite()
    {
        var digitado = new DateOnly(2026, 2, 3);
        var comFixo = new DateOnly(2026, 2, 4);
        Gasto(1, digitado, 10m);
        Gasto(2, comFixo, 1500m).LancamentoFixoId = 60;

        Assert.Throws<RegraNegocioException>(() => _service.MarcarSemGastos(digitado, MockHelper.Auth(), null));
        _service.MarcarSemGastos(comFixo, MockHelper.Auth(), null);

        Assert.Equal([comFixo], _service.DiasSemGastos(null, null, MockHelper.Auth()));
    }

    [Fact]
    public void DespesaRegistradaDepois_PrevaleceSobreAMarca()
    {
        var dia = new DateOnly(2026, 2, 3);
        _service.MarcarSemGastos(dia, MockHelper.Auth(), null);

        Gasto(1, dia, 10m);

        Assert.Empty(_service.DiasSemGastos(null, null, MockHelper.Auth()));
        Assert.False(_service.Mes(2026, 2, MockHelper.Auth()).Dias[2].SemGastos);
    }

    [Fact]
    public void DesmarcarSemGastos_NaoAlteraAMarcaDeOutroUsuario()
    {
        var dia = new DateOnly(2026, 2, 3);
        _service.MarcarSemGastos(dia, MockHelper.Auth(), null);

        _service.DesmarcarSemGastos(dia, MockHelper.Auth(Cenario.OutroUsuario), null);
        Assert.Single(_cenario.DiasSemGasto.Dados);

        _service.DesmarcarSemGastos(dia, MockHelper.Auth(), null);
        Assert.Empty(_cenario.DiasSemGasto.Dados);
    }
}
