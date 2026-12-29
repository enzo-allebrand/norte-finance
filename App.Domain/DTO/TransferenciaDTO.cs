namespace App.Domain.DTO;

// Transferência já registrada, como a tela de edição precisa: as duas pontas juntas.
public class TransferenciaDTO
{
    public Guid TransferenciaId { get; set; }
    public int ContaOrigemId { get; set; }
    public int ContaDestinoId { get; set; }
    public int CategoriaId { get; set; }
    public decimal Valor { get; set; }

    // Sem o complemento "(para ...)" / "(de ...)" que cada ponta recebe.
    public string Descricao { get; set; } = string.Empty;
    public DateTime DataTransacao { get; set; }
}
