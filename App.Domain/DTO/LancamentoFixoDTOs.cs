namespace App.Domain.DTO;

public class LancamentoFixoRequestDTO
{
    public string? Descricao { get; set; }
    public decimal? Valor { get; set; }

    // "R" ou "D".
    public string? Tipo { get; set; }
    public int? ContaId { get; set; }
    public int? CategoriaId { get; set; }

    // RegraRecorrencia (1 dia do mês, 2 n-ésimo dia útil, 3 último dia útil, 4 semanal).
    public int? Regra { get; set; }
    public int? Dia { get; set; }

    // Vazio = hoje. Até 12 meses no passado: as ocorrências desde então são lançadas na hora.
    public DateOnly? DataInicio { get; set; }
    public DateOnly? DataFim { get; set; }
}

public class LancamentoFixoDTO
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public int ContaId { get; set; }
    public string ContaDescricao { get; set; } = string.Empty;
    public int CategoriaId { get; set; }
    public string CategoriaDescricao { get; set; } = string.Empty;
    public int Regra { get; set; }
    public int Dia { get; set; }

    // Texto pronto para a tela: "Todo último dia útil do mês", "Toda sexta-feira"...
    public string RegraDescricao { get; set; } = string.Empty;
    public DateOnly DataInicio { get; set; }
    public DateOnly? DataFim { get; set; }
    public DateOnly? UltimaOcorrencia { get; set; }

    // Próxima data que ainda vai ser lançada (null = inativo ou encerrado).
    public DateOnly? ProximaOcorrencia { get; set; }
    public bool Ativo { get; set; }
}

// Prévia das próximas datas de uma regra (formulário de lançamento fixo).
public class SimulacaoRecorrenciaDTO
{
    public string RegraDescricao { get; set; } = string.Empty;
    public List<DateOnly> ProximasDatas { get; set; } = [];
}
