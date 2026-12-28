namespace App.Domain.DTO;

public class TransacaoRequestDTO
{
    public string? Descricao { get; set; }
    public decimal? Valor { get; set; }

    // "R" (receita) ou "D" (despesa).
    public string? Tipo { get; set; }

    // Vazio = agora.
    public DateTime? DataTransacao { get; set; }
    public int? ContaId { get; set; }
    public int? CategoriaId { get; set; }

    // Só no cadastro de despesa em cartão: Valor é o total da compra, dividido em parcelas mensais.
    public int? Parcelas { get; set; }
}
