namespace App.Domain.DTO;

// Fatura de um cartão. Mes ("aaaa-mm") é o do fechamento.
public class FaturaDTO
{
    public int ContaId { get; set; }
    public string ContaDescricao { get; set; } = string.Empty;
    public string Mes { get; set; } = string.Empty;
    public DateOnly Fechamento { get; set; }
    public DateOnly Vencimento { get; set; }
    public decimal Total { get; set; }
    public decimal Pago { get; set; }
    public decimal Restante { get; set; }

    // "aberta" (ainda recebe compras), "fechada", "paga" ou "futura".
    public string Situacao { get; set; } = string.Empty;
    public decimal? Limite { get; set; }
    public decimal? LimiteDisponivel { get; set; }
    public List<TransacaoDTO> Lancamentos { get; set; } = [];
}

public class PagarFaturaRequestDTO
{
    public int? ContaId { get; set; }
    public int? ContaOrigemId { get; set; }
    public decimal? Valor { get; set; }
    public DateOnly? Data { get; set; }
}
