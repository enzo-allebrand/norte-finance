namespace App.Domain.DTO;

// Agenda de gastos: todos os dias do mês, inclusive os vazios. Transferências ficam de fora.
public class AgendaMesDTO
{
    public int Ano { get; set; }
    public int Mes { get; set; }
    public DateOnly Hoje { get; set; }
    public decimal TotalGastos { get; set; }
    public decimal TotalReceitas { get; set; }

    // Despesas fixas e contas a pagar do mês que ainda não foram lançadas (não entram em TotalGastos).
    public decimal TotalPrevisto { get; set; }
    public int DiasSemGastos { get; set; }
    public List<AgendaDiaDTO> Dias { get; set; } = [];
}

public class AgendaDiaDTO
{
    public DateOnly Data { get; set; }
    public decimal TotalGastos { get; set; }
    public decimal TotalReceitas { get; set; }

    // Marcado como "Não tive gastos" e sem despesa digitada.
    public bool SemGastos { get; set; }

    // Até hoje, ainda não marcado e sem despesa digitada (a de lançamento fixo não impede).
    public bool PodeMarcarSemGastos { get; set; }
    public List<TransacaoDTO> Lancamentos { get; set; } = [];
    public List<AgendaPrevistoDTO> Previstos { get; set; } = [];
}

// Ocorrência de lançamento fixo ou conta a pagar que ainda não virou lançamento.
public class AgendaPrevistoDTO
{
    // Um dos dois: de onde vem a previsão.
    public int? LancamentoFixoId { get; set; }
    public int? ContaPagarId { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }

    // "R" ou "D".
    public string Tipo { get; set; } = string.Empty;
    public string ContaDescricao { get; set; } = string.Empty;
    public string CategoriaDescricao { get; set; } = string.Empty;
}

public class DiaSemGastoRequestDTO
{
    public DateOnly? Data { get; set; }
}
