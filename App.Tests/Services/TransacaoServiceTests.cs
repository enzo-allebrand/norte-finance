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

public class TransacaoServiceTests
{
    private readonly Cenario _cenario = new();
    private readonly ILogService _log = Substitute.For<ILogService>();
    private readonly TransacaoService _service;

    public TransacaoServiceTests()
    {
        _service = new TransacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, MockHelper.CriarUnitOfWork(), _log);
    }

    private TransacaoRequestDTO Despesa(decimal? valor = 50m, int? contaId = null, int? categoriaId = null)
        => new()
        {
            Descricao = "  Supermercado  ",
            Valor = valor,
            Tipo = "D",
            DataTransacao = new DateTime(2026, 12, 20, 10, 30, 15),
            ContaId = contaId ?? _cenario.Corrente.Id,
            CategoriaId = categoriaId ?? _cenario.Mercado.Id
        };

    [Fact]
    public void Incluir_Valido_GravaComDescricaoLimpaELogaAOperacao()
    {
        var dto = _service.Incluir(Despesa(), MockHelper.Auth(), MockHelper.IpTeste);

        var gravada = Assert.Single(_cenario.Transacoes.Dados);
        Assert.Equal("Supermercado", gravada.Descricao);
        Assert.Equal(TipoTransacao.Despesa, gravada.Tipo);
        Assert.Equal(Cenario.Usuario, gravada.UsuarioId);
        Assert.Equal("D", dto.Tipo);
        Assert.Equal("Conta Corrente", dto.ContaDescricao);
        _log.Received(1).InsereLog(Arg.Any<App.Domain.DTO.Auth.AuthData>(), Arg.Is<string>(s => s.Contains($"lançamento {gravada.Id}")), MockHelper.IpTeste,
            Arg.Any<int?>(), Arg.Any<string?>(), Arg.Any<string?>());
    }

    [Fact]
    public void Incluir_SemData_UsaAgora()
    {
        var request = Despesa();
        request.DataTransacao = null;

        _service.Incluir(request, MockHelper.Auth(), null);

        Assert.True((DateTime.Now - _cenario.Transacoes.Dados.Single().DataTransacao).Duration() < TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void Incluir_CategoriaDeReceitaEmDespesa_LancaRegraNegocio()
    {
        var ex = Assert.Throws<RegraNegocioException>(() =>
            _service.Incluir(Despesa(categoriaId: _cenario.Salario.Id), MockHelper.Auth(), null));

        Assert.Contains("não é compatível", ex.Message);
        Assert.Empty(_cenario.Transacoes.Dados);
    }

    [Fact]
    public void Incluir_CategoriaAmbos_AceitaDespesa()
    {
        _service.Incluir(Despesa(categoriaId: _cenario.Transferencia.Id), MockHelper.Auth(), null);

        Assert.Single(_cenario.Transacoes.Dados);
    }

    [Fact]
    public void Incluir_ContaDeOutroUsuario_LancaNaoEncontrada()
    {
        var ex = Assert.Throws<RegraNegocioException>(() =>
            _service.Incluir(Despesa(contaId: _cenario.ContaDoOutro.Id), MockHelper.Auth(), null));

        Assert.Equal(ContaService.MensagemNaoEncontrada, ex.Message);
    }

    [Fact]
    public void Incluir_CategoriaDeOutroUsuario_LancaNaoEncontrada()
    {
        var ex = Assert.Throws<RegraNegocioException>(() =>
            _service.Incluir(Despesa(categoriaId: _cenario.CategoriaDoOutro.Id), MockHelper.Auth(), null));

        Assert.Equal(CategoriaService.MensagemNaoEncontrada, ex.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0d)]
    [InlineData(-10d)]
    [InlineData(10.555)]
    [InlineData(10_000_000_000d)]
    public void Incluir_ValorInvalido_LancaRegraNegocio(double? valor)
    {
        Assert.Throws<RegraNegocioException>(() =>
            _service.Incluir(Despesa(valor: valor.HasValue ? (decimal)valor.Value : null), MockHelper.Auth(), null));
    }

    [Theory]
    [InlineData("X")]
    [InlineData("")]
    [InlineData("RD")]
    public void Incluir_TipoInvalido_LancaRegraNegocio(string tipo)
    {
        var request = Despesa();
        request.Tipo = tipo;

        Assert.Throws<RegraNegocioException>(() => _service.Incluir(request, MockHelper.Auth(), null));
    }

    [Fact]
    public void Alterar_Transferencia_LancaRegraNegocio()
    {
        var t = _cenario.Lancar(1, _cenario.Corrente, _cenario.Transferencia, TipoTransacao.Despesa, 10m, DateTime.Today, transferenciaId: Guid.NewGuid());

        var ex = Assert.Throws<RegraNegocioException>(() => _service.Alterar(t.Id, Despesa(), MockHelper.Auth(), null));
        Assert.Contains("transferência", ex.Message);
    }

    [Fact]
    public void Alterar_LancamentoDeOutroUsuario_LancaNaoEncontrado()
    {
        var t = _cenario.Lancar(1, _cenario.ContaDoOutro, _cenario.CategoriaDoOutro, TipoTransacao.Despesa, 10m, DateTime.Today);

        var ex = Assert.Throws<RegraNegocioException>(() => _service.Alterar(t.Id, Despesa(), MockHelper.Auth(), null));
        Assert.Equal(TransacaoService.MensagemNaoEncontrada, ex.Message);
    }

    [Fact]
    public void Alterar_SemData_MantemADataOriginal()
    {
        var original = new DateTime(2026, 1, 5, 8, 0, 0);
        var t = _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 10m, original);
        var request = Despesa(valor: 99.9m);
        request.DataTransacao = null;

        _service.Alterar(t.Id, request, MockHelper.Auth(), null);

        var alterada = _cenario.Transacoes.Dados.Single();
        Assert.Equal(original, alterada.DataTransacao);
        Assert.Equal(99.9m, alterada.Valor);
    }

    private Guid Transferir(DateTime data)
        => _service.Transferir(new TransferenciaRequestDTO
        {
            ContaOrigemId = _cenario.Corrente.Id,
            ContaDestinoId = _cenario.Poupanca.Id,
            Valor = 30m,
            Descricao = "Reserva",
            DataTransacao = data
        }, MockHelper.Auth(), null);

    [Fact]
    public void AlterarTransferencia_MudaAsDuasPontas()
    {
        var data = new DateTime(2026, 3, 10, 9, 0, 0);
        var id = Transferir(data);

        _service.AlterarTransferencia(id, new TransferenciaRequestDTO
        {
            ContaOrigemId = _cenario.Poupanca.Id,
            ContaDestinoId = _cenario.Corrente.Id,
            Valor = 45.5m,
            Descricao = "Resgate"
        }, MockHelper.Auth(), null);

        Assert.Equal(2, _cenario.Transacoes.Dados.Count);
        Assert.All(_cenario.Transacoes.Dados, x => Assert.Equal((45.5m, data, id), (x.Valor, x.DataTransacao, x.TransferenciaId!.Value)));
        var saida = _cenario.Transacoes.Dados.Single(x => x.Tipo == TipoTransacao.Despesa);
        var entrada = _cenario.Transacoes.Dados.Single(x => x.Tipo == TipoTransacao.Receita);
        Assert.Equal((_cenario.Poupanca.Id, "Resgate (para Conta Corrente)"), (saida.ContaId, saida.Descricao));
        Assert.Equal((_cenario.Corrente.Id, "Resgate (de Poupança)"), (entrada.ContaId, entrada.Descricao));
    }

    [Fact]
    public void ObterTransferencia_ContaRenomeada_DevolveSoADescricaoDigitada()
    {
        var id = Transferir(DateTime.Today);
        _cenario.Poupanca.Descricao = "Reserva nova";

        var dto = _service.ObterTransferencia(id, MockHelper.Auth());

        Assert.Equal(("Reserva", _cenario.Corrente.Id, _cenario.Poupanca.Id, 30m), (dto.Descricao, dto.ContaOrigemId, dto.ContaDestinoId, dto.Valor));
    }

    [Fact]
    public void AlterarTransferencia_Importada_MantemADescricaoDoBanco()
    {
        var id = Guid.NewGuid();
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Transferencia, TipoTransacao.Despesa, 30m, DateTime.Today, "PAGTO FATURA", id);
        _cenario.Lancar(2, _cenario.Poupanca, _cenario.Transferencia, TipoTransacao.Receita, 30m, DateTime.Today, "PAGTO FATURA", id);
        var atual = _service.ObterTransferencia(id, MockHelper.Auth());

        _service.AlterarTransferencia(id, new TransferenciaRequestDTO
        {
            ContaOrigemId = atual.ContaOrigemId,
            ContaDestinoId = atual.ContaDestinoId,
            Valor = 31m,
            Descricao = atual.Descricao
        }, MockHelper.Auth(), null);

        Assert.All(_cenario.Transacoes.Dados, x => Assert.Equal(("PAGTO FATURA", 31m), (x.Descricao, x.Valor)));
    }

    [Fact]
    public void AlterarTransferencia_DeOutroUsuario_LancaNaoEncontrada()
    {
        var id = Transferir(DateTime.Today);
        var outro = MockHelper.Auth(Cenario.OutroUsuario);

        Assert.Throws<RegraNegocioException>(() => _service.ObterTransferencia(id, outro));
        Assert.Throws<RegraNegocioException>(() => _service.AlterarTransferencia(id, new TransferenciaRequestDTO
        {
            ContaOrigemId = _cenario.Corrente.Id,
            ContaDestinoId = _cenario.Poupanca.Id,
            Valor = 1m
        }, outro, null));
        Assert.All(_cenario.Transacoes.Dados, x => Assert.Equal(30m, x.Valor));
    }

    [Fact]
    public void AlterarTransferencia_ComUmaPontaSo_LancaRegraNegocio()
    {
        var id = Guid.NewGuid();
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Transferencia, TipoTransacao.Despesa, 30m, DateTime.Today, transferenciaId: id);

        var ex = Assert.Throws<RegraNegocioException>(() => _service.ObterTransferencia(id, MockHelper.Auth()));
        Assert.Contains("incompleta", ex.Message);
    }

    [Fact]
    public void Transferir_MesmaConta_LancaRegraNegocio()
    {
        var request = new TransferenciaRequestDTO { ContaOrigemId = _cenario.Corrente.Id, ContaDestinoId = _cenario.Corrente.Id, Valor = 10m };

        var ex = Assert.Throws<RegraNegocioException>(() => _service.Transferir(request, MockHelper.Auth(), null));
        Assert.Contains("diferentes", ex.Message);
    }

    [Fact]
    public void Transferir_ParaContaDeOutroUsuario_LancaENaoGrava()
    {
        var request = new TransferenciaRequestDTO { ContaOrigemId = _cenario.Corrente.Id, ContaDestinoId = _cenario.ContaDoOutro.Id, Valor = 10m };

        Assert.Throws<RegraNegocioException>(() => _service.Transferir(request, MockHelper.Auth(), null));
        Assert.Empty(_cenario.Transacoes.Dados);
    }

    [Fact]
    public void Transferir_GravaSaidaEEntradaJuntasComOMesmoId()
    {
        var request = new TransferenciaRequestDTO
        {
            ContaOrigemId = _cenario.Corrente.Id,
            ContaDestinoId = _cenario.Poupanca.Id,
            Valor = 40m,
            Descricao = "Reserva"
        };

        var transferenciaId = _service.Transferir(request, MockHelper.Auth(), null);

        Assert.Equal(1, _cenario.Transacoes.QuantidadeSaves);
        var saida = _cenario.Transacoes.Dados.Single(x => x.Tipo == TipoTransacao.Despesa);
        var entrada = _cenario.Transacoes.Dados.Single(x => x.Tipo == TipoTransacao.Receita);
        Assert.Equal(_cenario.Corrente.Id, saida.ContaId);
        Assert.Equal(_cenario.Poupanca.Id, entrada.ContaId);
        Assert.All(_cenario.Transacoes.Dados, x => Assert.Equal(transferenciaId, x.TransferenciaId));
        Assert.All(_cenario.Transacoes.Dados, x => Assert.Equal(_cenario.Transferencia.Id, x.CategoriaId));
        Assert.Equal("Reserva (para Poupança)", saida.Descricao);
        Assert.Equal("Reserva (de Conta Corrente)", entrada.Descricao);
    }

    [Fact]
    public void Transferir_SemCategoriaDeTransferencia_CriaAAutomatica()
    {
        _cenario.Categorias.Dados.Remove(_cenario.Transferencia);
        var request = new TransferenciaRequestDTO { ContaOrigemId = _cenario.Corrente.Id, ContaDestinoId = _cenario.Poupanca.Id, Valor = 1m };

        _service.Transferir(request, MockHelper.Auth(), null);

        var criada = _cenario.Categorias.Dados.Single(x => x.UsuarioId == Cenario.Usuario && x.Tipo == TipoCategoria.Ambos);
        Assert.Equal(CategoriaService.DescricaoTransferencia, criada.Descricao);
        Assert.All(_cenario.Transacoes.Dados, x => Assert.Equal(criada.Id, x.CategoriaId));
    }

    [Fact]
    public void Listar_SoTrazLancamentosDoUsuarioDoMaisRecenteParaOMaisAntigo()
    {
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 1m, new DateTime(2026, 1, 1));
        _cenario.Lancar(2, _cenario.Corrente, _cenario.Salario, TipoTransacao.Receita, 2m, new DateTime(2026, 3, 1));
        _cenario.Lancar(3, _cenario.ContaDoOutro, _cenario.CategoriaDoOutro, TipoTransacao.Despesa, 3m, new DateTime(2026, 2, 1));

        var lista = _service.Listar(new TransacaoFiltroDTO(), MockHelper.Auth());

        Assert.Equal([2, 1], lista.Select(x => x.Id));
        Assert.Equal("R", lista[0].Tipo);
        Assert.Equal("Salário", lista[0].CategoriaDescricao);
    }

    [Fact]
    public void Listar_PeriodoIncluiODiaFinalInteiroEBuscaIgnoraCaixa()
    {
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 1m, new DateTime(2026, 3, 31, 23, 59, 0), "Feira do mês");
        _cenario.Lancar(2, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 1m, new DateTime(2026, 4, 1, 0, 0, 0), "Feira");
        _cenario.Lancar(3, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 1m, new DateTime(2026, 3, 10), "Padaria");

        var filtro = new TransacaoFiltroDTO { DataInicio = new DateOnly(2026, 3, 1), DataFim = new DateOnly(2026, 3, 31), Busca = "FEIRA" };

        var lista = _service.Listar(filtro, MockHelper.Auth());

        Assert.Equal(1, Assert.Single(lista).Id);
    }

    [Fact]
    public void Listar_DataInicialDepoisDaFinal_LancaRegraNegocio()
    {
        var filtro = new TransacaoFiltroDTO { DataInicio = new DateOnly(2026, 5, 1), DataFim = new DateOnly(2026, 4, 1) };

        Assert.Throws<RegraNegocioException>(() => _service.Listar(filtro, MockHelper.Auth()));
    }

    [Fact]
    public void AgregarSaldos_SeparaTransferencias()
    {
        var id = Guid.NewGuid();
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Salario, TipoTransacao.Receita, 100m, DateTime.Today);
        _cenario.Lancar(2, _cenario.Corrente, _cenario.Salario, TipoTransacao.Receita, 50m, DateTime.Today);
        _cenario.Lancar(3, _cenario.Corrente, _cenario.Transferencia, TipoTransacao.Despesa, 30m, DateTime.Today, transferenciaId: id);

        var agregados = _service.AgregarSaldos(Cenario.Usuario);

        Assert.Contains(new SaldoAgregadoDTO(_cenario.Corrente.Id, TipoTransacao.Receita, false, 150m), agregados);
        Assert.Contains(new SaldoAgregadoDTO(_cenario.Corrente.Id, TipoTransacao.Despesa, true, 30m), agregados);
    }
}
