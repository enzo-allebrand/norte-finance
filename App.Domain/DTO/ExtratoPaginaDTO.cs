namespace App.Domain.DTO;

// Uma página do extrato. Os totais são do filtro inteiro, não só da página.
public class ExtratoPaginaDTO
{
    public List<TransacaoDTO> Itens { get; set; } = [];
    public int Quantidade { get; set; }
    public decimal TotalReceitas { get; set; }
    public decimal TotalDespesas { get; set; }
}

// Última categoria e conta usadas com a descrição (preenchimento automático do formulário).
public class SugestaoLancamentoDTO
{
    public string Descricao { get; set; } = string.Empty;

    // "R" ou "D".
    public string Tipo { get; set; } = string.Empty;
    public int CategoriaId { get; set; }
    public int ContaId { get; set; }
}
