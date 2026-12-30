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

public class RegraCategoriaServiceTests
{
    private readonly Cenario _cenario = new();
    private readonly RegraCategoriaService _service;
    private readonly Categoria _transporte = new() { Id = 33, Descricao = "Transporte", Tipo = TipoCategoria.Despesa, UsuarioId = Cenario.Usuario };

    public RegraCategoriaServiceTests()
    {
        _cenario.Categorias.Dados.Add(_transporte);
        var log = Substitute.For<ILogService>();
        var transacoes = new TransacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, MockHelper.CriarUnitOfWork(), log);
        _service = new RegraCategoriaService(_cenario.Regras, _cenario.Categorias, transacoes, MockHelper.CriarUnitOfWork(), log);
    }

    private RegraCategoriaDTO Regra(string texto, int categoria = 33)
        => _service.Incluir(new RegraCategoriaRequestDTO { Texto = texto, CategoriaId = categoria }, MockHelper.Auth(), null);

    private ImportacaoItemDTO Categorizar(string descricao, string tipo = "D")
    {
        var item = new ImportacaoItemDTO { Descricao = descricao, Tipo = tipo };
        _service.Categorizar([item], MockHelper.Auth());
        return item;
    }

    [Fact]
    public void Categorizar_RegraIgnoraAcentoEMaiuscula_EAMaisEspecificaGanha()
    {
        Regra("uber");
        Regra("Uber Refeição", 31);

        Assert.Equal(33, Categorizar("UBER *TRIP SP").CategoriaId);
        Assert.Equal(31, Categorizar("UBER REFEICAO 123").CategoriaId);
        Assert.Null(Categorizar("Padaria").CategoriaId);
    }

    [Fact]
    public void Categorizar_OrdemRegraHistoricoPadrao()
    {
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 5m, DateTime.Today, "Posto Central");
        _service.SalvarPadrao(new CategoriasPadraoRequestDTO { PadraoDespesaId = 32 }, MockHelper.Auth(), null);

        var historico = Categorizar("posto central");
        Assert.Equal((31, false), (historico.CategoriaId, historico.CategoriaPadrao));
        var padrao = Categorizar("Desconhecido");
        Assert.Equal((32, true), (padrao.CategoriaId, padrao.CategoriaPadrao));
        Assert.Null(Categorizar("Desconhecido", "R").CategoriaId);

        Regra("posto");
        Assert.Equal(33, Categorizar("posto central").CategoriaId);
    }

    [Fact]
    public void Categorizar_RegraDeDespesa_NaoValeParaReceita()
    {
        Regra("uber");
        Assert.Null(Categorizar("Estorno Uber", "R").CategoriaId);
    }

    [Fact]
    public void Salvar_Invalidos_Recusa()
    {
        Regra("Uber");
        Assert.Throws<RegraNegocioException>(() => Regra("ÚBER"));
        Assert.Throws<RegraNegocioException>(() => Regra(" a "));
        Assert.Throws<RegraNegocioException>(() => Regra("99", 40));
        Assert.Throws<RegraNegocioException>(() => _service.SalvarPadrao(new CategoriasPadraoRequestDTO { PadraoReceitaId = 31 }, MockHelper.Auth(), null));
    }

    [Fact]
    public void Padrao_TrocaETira_SemDuplicar()
    {
        void Salvar(int? id) => _service.SalvarPadrao(new CategoriasPadraoRequestDTO { PadraoDespesaId = id }, MockHelper.Auth(), null);

        Salvar(31);
        Salvar(33);
        Assert.Equal(33, Assert.Single(_cenario.Regras.Dados).CategoriaId);
        Assert.Empty(_service.Listar(MockHelper.Auth()).Regras);
        Salvar(null);
        Assert.Empty(_cenario.Regras.Dados);
    }

    [Fact]
    public void RegraDeOutroUsuario_NaoAparece_NemMuda()
    {
        var id = Regra("uber").Id;
        var outro = MockHelper.Auth(Cenario.OutroUsuario);

        Assert.Empty(_service.Listar(outro).Regras);
        Assert.Throws<RegraNegocioException>(() => _service.Excluir(id, outro, null));
        Assert.Throws<RegraNegocioException>(() => _service.Alterar(id, new RegraCategoriaRequestDTO { Texto = "taxi", CategoriaId = 40 }, outro, null));
        Assert.Single(_cenario.Regras.Dados);
    }
}
