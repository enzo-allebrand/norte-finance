namespace App.Domain.DTO;

// Relatório do extrato conforme os filtros (tela /relatorio: imprimir/PDF e CSV).
public class RelatorioExtratoDTO
{
    public DateTime GeradoEm { get; set; }

    // Filtros aplicados, já com os nomes (o relatório impresso não depende da tela).
    public string? Conta { get; set; }
    public string? Categoria { get; set; }
    public string? Tipo { get; set; }
    public DateOnly? DataInicio { get; set; }
    public DateOnly? DataFim { get; set; }
    public string? Busca { get; set; }
    public bool SemTransferencias { get; set; }

    public int Quantidade { get; set; }
    public decimal TotalReceitas { get; set; }
    public decimal TotalDespesas { get; set; }
    public decimal Saldo { get; set; }

    // Despesas e receitas por categoria, do maior total para o menor.
    public List<RelatorioCategoriaDTO> PorCategoria { get; set; } = [];

    // Entradas e saídas por mês (aaaa-mm), do mais antigo para o mais recente.
    public List<RelatorioMesDTO> PorMes { get; set; } = [];

    // Entradas e saídas por dia, mais os dias marcados como "Não tive gastos", do mais antigo para o mais recente.
    public List<RelatorioDiaDTO> PorDia { get; set; } = [];

    // Só em relatório do dia inteiro: com filtro de conta, categoria, tipo ou busca fica zero.
    public int DiasSemGastos { get; set; }

    public List<TransacaoDTO> Lancamentos { get; set; } = [];
}

public class RelatorioCategoriaDTO
{
    public string Categoria { get; set; } = string.Empty;

    // "R" ou "D".
    public string Tipo { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public int Quantidade { get; set; }

    // Participação no total do mesmo tipo (0–100).
    public decimal Percentual { get; set; }
}

public class RelatorioMesDTO
{
    public string Mes { get; set; } = string.Empty;
    public decimal Receitas { get; set; }
    public decimal Despesas { get; set; }
    public decimal Saldo { get; set; }
}

public class RelatorioDiaDTO
{
    public DateOnly Data { get; set; }
    public decimal Receitas { get; set; }
    public decimal Despesas { get; set; }
    public decimal Saldo { get; set; }
    public bool SemGastos { get; set; }
}
