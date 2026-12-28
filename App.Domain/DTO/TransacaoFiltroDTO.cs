namespace App.Domain.DTO;

// Filtros do extrato (query string de Transacao/Listar). Todos opcionais.
public class TransacaoFiltroDTO
{
    public int? ContaId { get; set; }
    public int? CategoriaId { get; set; }

    // "R", "D" ou vazio (todos).
    public string? Tipo { get; set; }
    public DateOnly? DataInicio { get; set; }
    public DateOnly? DataFim { get; set; }
    public string? Busca { get; set; }

    // true = deixa de fora as transferências entre contas (usado no relatório).
    public bool SemTransferencias { get; set; }

    // true = só até hoje: esconde as próximas parcelas do cartão. Ignorado quando há DataFim.
    public bool SemFuturos { get; set; }
}
