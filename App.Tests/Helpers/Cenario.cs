using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Tests.Helpers;

// Dados de teste: usuário 1 (dono) com duas contas e categorias de cada tipo; usuário 2 com uma conta
// e uma categoria (para provar que um usuário não enxerga nem altera o que é do outro).
public class Cenario
{
    public const int Usuario = 1;
    public const int OutroUsuario = 2;

    public Conta Corrente { get; } = new() { Id = 10, Descricao = "Conta Corrente", SaldoInicial = 100m, UsuarioId = Usuario };
    public Conta Poupanca { get; } = new() { Id = 11, Descricao = "Poupança", SaldoInicial = 0m, UsuarioId = Usuario };
    public Conta ContaDoOutro { get; } = new() { Id = 20, Descricao = "Conta do outro", SaldoInicial = 0m, UsuarioId = OutroUsuario };

    public Categoria Salario { get; } = new() { Id = 30, Descricao = "Salário", Tipo = TipoCategoria.Receita, UsuarioId = Usuario };
    public Categoria Mercado { get; } = new() { Id = 31, Descricao = "Mercado", Tipo = TipoCategoria.Despesa, UsuarioId = Usuario };
    public Categoria Transferencia { get; } = new() { Id = 32, Descricao = "Transferência", Tipo = TipoCategoria.Ambos, UsuarioId = Usuario };
    public Categoria CategoriaDoOutro { get; } = new() { Id = 40, Descricao = "Outro", Tipo = TipoCategoria.Ambos, UsuarioId = OutroUsuario };

    public RepositorioFake<Conta> Contas { get; }
    public RepositorioFake<Categoria> Categorias { get; }
    public RepositorioFake<Transacao> Transacoes { get; }
    public RepositorioFake<LancamentoFixo> Fixos { get; } = new();
    public RepositorioFake<ContaPagar> ContasPagar { get; } = new();
    public RepositorioFake<DiaSemGasto> DiasSemGasto { get; } = new();
    public RepositorioFake<RegraCategoria> Regras { get; } = new();

    public Cenario()
    {
        Contas = new RepositorioFake<Conta>(Corrente, Poupanca, ContaDoOutro);
        Categorias = new RepositorioFake<Categoria>(Salario, Mercado, Transferencia, CategoriaDoOutro);
        Transacoes = new RepositorioFake<Transacao>();
    }

    // Lançamento com as navegações preenchidas (como o banco devolveria na projeção).
    public Transacao Lancar(int id, Conta conta, Categoria categoria, TipoTransacao tipo, decimal valor, DateTime data,
        string descricao = "Lançamento", Guid? transferenciaId = null)
    {
        var transacao = new Transacao
        {
            Id = id,
            Descricao = descricao,
            Valor = valor,
            Tipo = tipo,
            DataTransacao = data,
            TransferenciaId = transferenciaId,
            ContaId = conta.Id,
            Conta = conta,
            CategoriaId = categoria.Id,
            Categoria = categoria,
            UsuarioId = conta.UsuarioId
        };
        Transacoes.Dados.Add(transacao);
        return transacao;
    }
}
