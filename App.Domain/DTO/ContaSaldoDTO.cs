namespace App.Domain.DTO;

// Conta com o saldo apurado: SaldoAtual = SaldoInicial + TotalReceitas - TotalDespesas
// (transferências entram nos totais da conta; o que é anterior a SaldoDesde, não).
public class ContaSaldoDTO
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal SaldoInicial { get; set; }
    public DateOnly? SaldoDesde { get; set; }
    public decimal TotalReceitas { get; set; }
    public decimal TotalDespesas { get; set; }
    public decimal SaldoAtual { get; set; }

    // Cartão: SaldoAtual negativo = devido, somando as parcelas futuras (elas também ocupam o limite).
    public bool Cartao { get; set; }
    public decimal? Limite { get; set; }
    public decimal? LimiteDisponivel { get; set; }
    public int? DiaFechamento { get; set; }
    public int? DiaVencimento { get; set; }

    public bool Cofrinho { get; set; }
    public decimal? PercentualCdi { get; set; }
    public int? TrocoContaId { get; set; }
    public int? TrocoMultiplicador { get; set; }

    // Só em Listar.
    public decimal RendimentoMes { get; set; }
}
