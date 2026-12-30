namespace App.Domain.DTO;

public class TransacaoDTO
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }

    // "R" ou "D".
    public string Tipo { get; set; } = string.Empty;
    public DateTime DataTransacao { get; set; }
    public Guid? TransferenciaId { get; set; }
    public int ContaId { get; set; }
    public string ContaDescricao { get; set; } = string.Empty;
    public int CategoriaId { get; set; }
    public string CategoriaDescricao { get; set; } = string.Empty;

    // Gerado por um lançamento fixo (o extrato mostra a etiqueta "Fixo").
    public int? LancamentoFixoId { get; set; }

    // Compra parcelada: número desta parcela e total.
    public int? Parcela { get; set; }
    public int? TotalParcelas { get; set; }

    // Despesa que guardou troco no cofrinho (sai junto na exclusão).
    public bool TemTroco { get; set; }

    // Só ao registrar ou alterar: o troco guardado no cofrinho.
    public decimal? Troco { get; set; }
}
