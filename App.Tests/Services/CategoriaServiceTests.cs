using App.Application.Services;
using App.Domain.Entities;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class CategoriaServiceTests
{
    private readonly Cenario _cenario = new();
    private readonly RepositorioFake<Orcamento> _orcamentos = new();
    private readonly CategoriaService _service;

    public CategoriaServiceTests()
    {
        _service = new CategoriaService(_cenario.Categorias, _cenario.Transacoes, _cenario.Fixos, _cenario.ContasPagar, _orcamentos, Substitute.For<ILogService>());
    }

    [Fact]
    public void Listar_SoTrazAsCategoriasDoUsuario()
    {
        var lista = _service.Listar(MockHelper.Auth());

        Assert.Equal(3, lista.Count);
        Assert.DoesNotContain(lista, x => x.Id == _cenario.CategoriaDoOutro.Id);
        Assert.Equal("R", lista.Single(x => x.Id == _cenario.Salario.Id).Tipo);
    }

    [Fact]
    public void Incluir_SemTipo_UsaAmbos()
    {
        var categoria = _service.Incluir(new CategoriaRequestDTO { Descricao = "Presentes" }, MockHelper.Auth(), null);

        Assert.Equal("A", categoria.Tipo);
    }

    [Theory]
    [InlineData("r", TipoCategoria.Receita)]
    [InlineData(" D ", TipoCategoria.Despesa)]
    public void Incluir_TipoEmQualquerCaixa_Aceita(string tipo, TipoCategoria esperado)
    {
        var categoria = _service.Incluir(new CategoriaRequestDTO { Descricao = "Nova", Tipo = tipo }, MockHelper.Auth(), null);

        Assert.Equal(esperado, _cenario.Categorias.FindById(categoria.Id)!.Tipo);
    }

    [Fact]
    public void Incluir_TipoInvalido_LancaRegraNegocio()
    {
        Assert.Throws<RegraNegocioException>(() =>
            _service.Incluir(new CategoriaRequestDTO { Descricao = "Nova", Tipo = "X" }, MockHelper.Auth(), null));
    }

    [Fact]
    public void Alterar_SemTipo_MantemOTipo()
    {
        _service.Alterar(_cenario.Salario.Id, new CategoriaRequestDTO { Descricao = "Salário CLT" }, MockHelper.Auth(), null);

        Assert.Equal(TipoCategoria.Receita, _cenario.Categorias.FindById(_cenario.Salario.Id)!.Tipo);
    }

    [Fact]
    public void Alterar_CategoriaDeOutroUsuario_LancaNaoEncontrada()
    {
        Assert.Throws<RegraNegocioException>(() =>
            _service.Alterar(_cenario.CategoriaDoOutro.Id, new CategoriaRequestDTO { Descricao = "x" }, MockHelper.Auth(), null));
    }

    [Fact]
    public void Excluir_ComLancamentos_LancaRegraNegocio()
    {
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 1m, DateTime.Today);

        Assert.Throws<RegraNegocioException>(() => _service.Excluir(_cenario.Mercado.Id, MockHelper.Auth(), null));
        Assert.NotNull(_cenario.Categorias.FindById(_cenario.Mercado.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Alterar_ParaReceitaComLimiteOuContaAPagar_Avisa(bool limite)
    {
        if (limite)
        {
            _orcamentos.Dados.Add(new Orcamento { Id = 1, CategoriaId = 31, UsuarioId = Cenario.Usuario, Valor = 10m });
        }
        else
        {
            _cenario.ContasPagar.Dados.Add(new ContaPagar { Id = 1, CategoriaId = 31, UsuarioId = Cenario.Usuario, Valor = 10m });
        }

        Assert.Throws<RegraNegocioException>(() => _service.Alterar(31, new CategoriaRequestDTO { Descricao = "Mercado", Tipo = "R" }, MockHelper.Auth(), null));
        Assert.Equal("A", _service.Alterar(31, new CategoriaRequestDTO { Descricao = "Mercado", Tipo = "A" }, MockHelper.Auth(), null).Tipo);
    }
}
