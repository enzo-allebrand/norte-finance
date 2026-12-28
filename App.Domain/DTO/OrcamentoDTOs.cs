namespace App.Domain.DTO;

public class OrcamentoRequestDTO
{
    public int? CategoriaId { get; set; }
    public decimal? Valor { get; set; }
}

public class OrcamentoDTO
{
    public int Id { get; set; }
    public int CategoriaId { get; set; }
    public string CategoriaDescricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public decimal Gasto { get; set; }
    public decimal Percentual { get; set; }
}
