namespace App.Domain.DTO;

// Tela inicial. SaldoGeral soma o saldo atual das contas (sem os cartões, que são dívida);
// TotalReceitas/TotalDespesas vão até hoje (parcela futura fica de fora) e desconsideram transferências.
public class DashboardResumoDTO
{
    public decimal SaldoGeral { get; set; }
    public decimal TotalReceitas { get; set; }
    public decimal TotalDespesas { get; set; }

    // Tudo que falta pagar nos cartões, com as parcelas futuras.
    public decimal TotalCartoes { get; set; }

    // Contas a pagar vencidas ou que vencem nos próximos dias.
    public List<ContaPagarDTO> ContasPagar { get; set; } = [];

    // Categorias perto do limite do mês ou acima dele.
    public List<OrcamentoDTO> OrcamentosEmAlerta { get; set; } = [];
    public List<ContaSaldoDTO> Contas { get; set; } = [];
    public List<TransacaoDTO> UltimasTransacoes { get; set; } = [];
}
