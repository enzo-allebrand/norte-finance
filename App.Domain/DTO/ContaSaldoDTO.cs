namespace App.Domain.DTO;

// Conta com o saldo apurado: SaldoAtual = SaldoInicial + TotalReceitas - TotalDespesas
// (transferências entram nos totais da conta).
public class ContaSaldoDTO
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal SaldoInicial { get; set; }
    public decimal TotalReceitas { get; set; }
    public decimal TotalDespesas { get; set; }
    public decimal SaldoAtual { get; set; }
}
