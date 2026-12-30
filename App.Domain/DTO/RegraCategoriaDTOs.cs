namespace App.Domain.DTO;

public class RegrasCategoriaDTO
{
    public List<RegraCategoriaDTO> Regras { get; set; } = [];

    // Usadas quando nem as regras nem o histórico reconhecem o lançamento. null = fica sem categoria.
    public int? PadraoDespesaId { get; set; }
    public int? PadraoReceitaId { get; set; }
}

public class RegraCategoriaDTO
{
    public int Id { get; set; }
    public string Texto { get; set; } = string.Empty;
    public int CategoriaId { get; set; }
    public string CategoriaDescricao { get; set; } = string.Empty;
}

public class RegraCategoriaRequestDTO
{
    public string? Texto { get; set; }
    public int? CategoriaId { get; set; }
}

public class CategoriasPadraoRequestDTO
{
    public int? PadraoDespesaId { get; set; }
    public int? PadraoReceitaId { get; set; }
}
