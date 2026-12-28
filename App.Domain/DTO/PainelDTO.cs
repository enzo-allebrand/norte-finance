namespace App.Domain.DTO;

// Dados dos gráficos. Tudo sem transferências e só até hoje, salvo indicação.
public class PainelDTO
{
    public DateOnly Inicio { get; set; }
    public DateOnly Fim { get; set; }
    public decimal TotalReceitas { get; set; }
    public decimal TotalDespesas { get; set; }

    // Parte das receitas que sobrou, em %. Null sem receitas.
    public decimal? PercentualPoupado { get; set; }
    public decimal MediaDiaria { get; set; }
    public List<PainelMesDTO> Meses { get; set; } = [];
    public List<PainelCategoriaDTO> Categorias { get; set; } = [];
    public List<TransacaoDTO> MaioresGastos { get; set; } = [];

    // Gasto acumulado por dia (índice 0 = dia 1): mês atual até hoje e mês anterior inteiro.
    public List<decimal> AcumuladoMesAtual { get; set; } = [];
    public List<decimal> AcumuladoMesAnterior { get; set; } = [];
}

public class PainelMesDTO
{
    // "aaaa-mm".
    public string Mes { get; set; } = string.Empty;
    public decimal Receitas { get; set; }
    public decimal Despesas { get; set; }

    // Contas menos cartões no fim do mês (ou hoje, no mês atual).
    public decimal Saldo { get; set; }
}

public class PainelCategoriaDTO
{
    public int CategoriaId { get; set; }
    public string Categoria { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public decimal Percentual { get; set; }
}
