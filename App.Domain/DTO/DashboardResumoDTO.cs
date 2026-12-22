namespace App.Domain.DTO;

// Tela inicial. SaldoGeral soma o saldo atual das contas; TotalReceitas/TotalDespesas
// desconsideram transferências entre contas (não são entrada nem saída de dinheiro).
public class DashboardResumoDTO
{
    public decimal SaldoGeral { get; set; }
    public decimal TotalReceitas { get; set; }
    public decimal TotalDespesas { get; set; }
    public List<ContaSaldoDTO> Contas { get; set; } = [];
    public List<TransacaoDTO> UltimasTransacoes { get; set; } = [];
}
