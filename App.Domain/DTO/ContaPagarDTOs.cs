namespace App.Domain.DTO;

public class ContaPagarRequestDTO
{
    public string? Descricao { get; set; }
    public decimal? Valor { get; set; }
    public DateOnly? Vencimento { get; set; }
    public int? CategoriaId { get; set; }
    public bool Mensal { get; set; }
}

public class PagarContaRequestDTO
{
    public int? ContaId { get; set; }

    // Vazio = valor da conta (pode mudar por juros ou desconto).
    public decimal? Valor { get; set; }

    // Vazio = hoje.
    public DateOnly? Data { get; set; }
}

public class ContaPagarDTO
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public DateOnly Vencimento { get; set; }
    public bool Mensal { get; set; }
    public int CategoriaId { get; set; }
    public string CategoriaDescricao { get; set; } = string.Empty;
    public bool Paga { get; set; }

    // Negativo = vencida.
    public int DiasParaVencer { get; set; }
}
