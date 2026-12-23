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

public class LancamentoFixoServiceTests
{
    private readonly Cenario _cenario = new();
    private readonly ILogErroService _logErro = Substitute.For<ILogErroService>();
    private readonly LancamentoFixoService _service;

    public LancamentoFixoServiceTests()
    {
        _service = new LancamentoFixoService(_cenario.Fixos, _cenario.Transacoes, _cenario.Contas, _cenario.Categorias,
            MockHelper.CriarUnitOfWork(), Substitute.For<ILogService>(), _logErro);
    }

    private LancamentoFixo Salario(DateOnly inicio, DateOnly? fim = null)
    {
        var fixo = new LancamentoFixo
        {
            Id = 50,
            Descricao = "Salário",
            Valor = 5000m,
            Tipo = TipoTransacao.Receita,
            ContaId = _cenario.Corrente.Id,
            CategoriaId = _cenario.Salario.Id,
            Regra = RegraRecorrencia.UltimoDiaUtil,
            DataInicio = inicio,
            DataFim = fim,
            Ativo = true,
            UsuarioId = Cenario.Usuario
        };
        _cenario.Fixos.Dados.Add(fixo);
        return fixo;
    }

    [Fact]
    public void GerarPendentes_LancaCadaOcorrenciaAteHojeComOVinculo()
    {
        var fixo = Salario(new DateOnly(2026, 1, 1));

        var criados = _service.GerarPendentes(new DateOnly(2026, 3, 31));

        Assert.Equal(3, criados);
        Assert.Equal(
            [new DateTime(2026, 1, 30), new DateTime(2026, 2, 27), new DateTime(2026, 3, 31)],
            _cenario.Transacoes.Dados.Select(x => x.DataTransacao).Order());
        Assert.All(_cenario.Transacoes.Dados, x =>
        {
            Assert.Equal(fixo.Id, x.LancamentoFixoId);
            Assert.Equal(5000m, x.Valor);
            Assert.Equal(TipoTransacao.Receita, x.Tipo);
            Assert.Equal(Cenario.Usuario, x.UsuarioId);
        });
        Assert.Equal(new DateOnly(2026, 3, 31), fixo.UltimaOcorrencia);
    }

    [Fact]
    public void GerarPendentes_RodarDeNovoNoMesmoDiaNaoDuplica()
    {
        Salario(new DateOnly(2026, 1, 1));

        _service.GerarPendentes(new DateOnly(2026, 2, 27));
        var segunda = _service.GerarPendentes(new DateOnly(2026, 2, 27));

        Assert.Equal(0, segunda);
        Assert.Equal(2, _cenario.Transacoes.Dados.Count);
    }

    [Fact]
    public void GerarPendentes_FixoJaProcessadoHojeOuEncerradoNemEGravado()
    {
        Salario(new DateOnly(2026, 1, 1));
        var encerrado = Salario(new DateOnly(2026, 1, 1), fim: new DateOnly(2026, 1, 31));
        encerrado.Id = 51;
        _service.GerarPendentes(new DateOnly(2026, 2, 27));
        var gravacoes = _cenario.Fixos.QuantidadeSaves;

        _service.GerarPendentes(new DateOnly(2026, 2, 27));

        Assert.Equal(gravacoes, _cenario.Fixos.QuantidadeSaves);
    }

    [Fact]
    public void GerarPendentes_LancamentoExcluidoPeloUsuarioNaoVolta()
    {
        Salario(new DateOnly(2026, 1, 1));
        _service.GerarPendentes(new DateOnly(2026, 1, 31));
        _cenario.Transacoes.Dados.Clear();

        _service.GerarPendentes(new DateOnly(2026, 2, 10));

        Assert.Empty(_cenario.Transacoes.Dados);
    }

    [Fact]
    public void GerarPendentes_ParaNaDataFinalEIgnoraInativos()
    {
        Salario(new DateOnly(2026, 1, 1), fim: new DateOnly(2026, 2, 28));
        var pausado = Salario(new DateOnly(2026, 1, 1));
        pausado.Id = 51;
        pausado.Ativo = false;

        _service.GerarPendentes(new DateOnly(2026, 6, 30));

        Assert.Equal(2, _cenario.Transacoes.Dados.Count);
        Assert.All(_cenario.Transacoes.Dados, x => Assert.Equal(50, x.LancamentoFixoId));
    }

    [Fact]
    public void GerarPendentes_FalhaEmUmFixoNaoImpedeOsOutros()
    {
        var quebrado = Salario(new DateOnly(2026, 1, 1));
        quebrado.Regra = (RegraRecorrencia)99;
        var bom = Salario(new DateOnly(2026, 1, 1));
        bom.Id = 51;

        var criados = _service.GerarPendentes(new DateOnly(2026, 1, 31));

        Assert.Equal(1, criados);
        _logErro.Received(1).RegistrarInterno(Arg.Any<Exception>(), Arg.Any<App.Domain.DTO.Auth.AuthData?>());
    }

    [Fact]
    public void Incluir_ComInicioNoPassado_JaLancaAsOcorrenciasVencidas()
    {
        var hoje = LancamentoFixoService.Hoje();
        var inicio = new DateOnly(hoje.Year, hoje.Month, 1).AddMonths(-2);

        var dto = _service.Incluir(new LancamentoFixoRequestDTO
        {
            Descricao = "Aluguel",
            Valor = 1500m,
            Tipo = "D",
            ContaId = _cenario.Corrente.Id,
            CategoriaId = _cenario.Mercado.Id,
            Regra = (int)RegraRecorrencia.DiaDoMes,
            Dia = 1,
            DataInicio = inicio
        }, MockHelper.Auth(), null);

        Assert.Equal(3, _cenario.Transacoes.Dados.Count);
        Assert.Equal("Todo dia 1 do mês", dto.RegraDescricao);
        Assert.Equal(new DateOnly(hoje.Year, hoje.Month, 1).AddMonths(1), dto.ProximaOcorrencia);
    }

    [Fact]
    public void Incluir_InicioHaMaisDeUmAno_LancaRegraNegocio()
    {
        var request = new LancamentoFixoRequestDTO
        {
            Descricao = "Antigo",
            Valor = 10m,
            Tipo = "D",
            ContaId = _cenario.Corrente.Id,
            CategoriaId = _cenario.Mercado.Id,
            Regra = (int)RegraRecorrencia.DiaDoMes,
            Dia = 5,
            DataInicio = LancamentoFixoService.Hoje().AddMonths(-13)
        };

        Assert.Throws<RegraNegocioException>(() => _service.Incluir(request, MockHelper.Auth(), null));
        Assert.Empty(_cenario.Fixos.Dados);
    }

    [Fact]
    public void Incluir_CategoriaIncompativel_LancaRegraNegocio()
    {
        var request = new LancamentoFixoRequestDTO
        {
            Descricao = "Salário",
            Valor = 10m,
            Tipo = "R",
            ContaId = _cenario.Corrente.Id,
            CategoriaId = _cenario.Mercado.Id,
            Regra = (int)RegraRecorrencia.UltimoDiaUtil
        };

        Assert.Throws<RegraNegocioException>(() => _service.Incluir(request, MockHelper.Auth(), null));
    }

    [Fact]
    public void Incluir_ContaDeOutroUsuario_LancaNaoEncontrada()
    {
        var request = new LancamentoFixoRequestDTO
        {
            Descricao = "x",
            Valor = 10m,
            Tipo = "D",
            ContaId = _cenario.ContaDoOutro.Id,
            CategoriaId = _cenario.Mercado.Id,
            Regra = (int)RegraRecorrencia.UltimoDiaUtil
        };

        var ex = Assert.Throws<RegraNegocioException>(() => _service.Incluir(request, MockHelper.Auth(), null));
        Assert.Equal(ContaService.MensagemNaoEncontrada, ex.Message);
    }

    [Fact]
    public void Reativar_NaoLancaOQueFicouParaTrasEnquantoPausado()
    {
        var hoje = LancamentoFixoService.Hoje();
        var fixo = Salario(hoje.AddMonths(-6));
        fixo.Regra = RegraRecorrencia.DiaDoMes;
        fixo.Dia = Math.Min(hoje.Day, 28) == hoje.Day ? hoje.Day : 28;
        fixo.Ativo = false;
        fixo.UltimaOcorrencia = hoje.AddMonths(-5);

        _service.AlterarStatus(fixo.Id, true, MockHelper.Auth(), null);

        Assert.True(fixo.Ativo);
        Assert.All(_cenario.Transacoes.Dados, x => Assert.Equal(hoje.ToDateTime(TimeOnly.MinValue), x.DataTransacao));
    }

    [Fact]
    public void Excluir_FixoDeOutroUsuario_LancaNaoEncontrado()
    {
        var fixo = Salario(new DateOnly(2026, 1, 1));
        fixo.UsuarioId = Cenario.OutroUsuario;

        Assert.Throws<RegraNegocioException>(() => _service.Excluir(fixo.Id, MockHelper.Auth(), null));
        Assert.Single(_cenario.Fixos.Dados);
    }

    [Fact]
    public void Simular_DevolveAsProximasDatas()
    {
        var simulacao = _service.Simular((int)RegraRecorrencia.UltimoDiaUtil, 0, new DateOnly(2026, 1, 1), 3);

        Assert.Equal([new DateOnly(2026, 1, 30), new DateOnly(2026, 2, 27), new DateOnly(2026, 3, 31)], simulacao.ProximasDatas);
    }
}
