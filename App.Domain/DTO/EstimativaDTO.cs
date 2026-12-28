namespace App.Domain.DTO;

// Gasto estimado de um mês: lançamentos fixos, faturas que vencem no mês e contas a pagar.
// Gasto avulso fora do cartão não entra.
public class EstimativaDTO
{
    // "aaaa-mm".
    public string Mes { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public decimal TotalFixos { get; set; }
    public decimal TotalFaturas { get; set; }
    public decimal TotalContasPagar { get; set; }
    public List<EstimativaItemDTO> Itens { get; set; } = [];
}

public class EstimativaItemDTO
{
    // "fixo", "fatura" ou "conta".
    public string Origem { get; set; } = string.Empty;
    public string Descricao { get; set; } = string.Empty;
    public DateOnly Data { get; set; }
    public decimal Valor { get; set; }
}
