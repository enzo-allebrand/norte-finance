namespace App.Domain.DTO;

public class TransferenciaRequestDTO
{
    public int? ContaOrigemId { get; set; }
    public int? ContaDestinoId { get; set; }

    // Vazio = categoria "Transferência" do usuário (criada na primeira vez, se não existir).
    public int? CategoriaId { get; set; }
    public decimal? Valor { get; set; }
    public string? Descricao { get; set; }

    // Vazio = agora.
    public DateTime? DataTransacao { get; set; }
}
