namespace App.Domain.Entities;

// Conta com vencimento (boleto, luz...). Fica pendente até o usuário pagar, quando vira um lançamento.
// Paga = tem TransacaoId: excluir o lançamento no extrato devolve a conta para pendente.
public class ContaPagar
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public DateOnly Vencimento { get; set; }

    // Mensal: ao pagar, a do mês seguinte é criada (uma vez só: ProximaGerada). DiaVencimento guarda o dia
    // original (31 vira 28 em fevereiro e volta a 31 em março).
    public bool Mensal { get; set; }
    public int DiaVencimento { get; set; }
    public bool ProximaGerada { get; set; }

    public int CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public int? TransacaoId { get; set; }
    public Transacao? Transacao { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public DateTime DataCriacao { get; set; }

    // xmin: dois cliques em Pagar não geram dois lançamentos.
    public uint Versao { get; set; }
}
