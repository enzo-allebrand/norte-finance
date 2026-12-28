namespace App.Domain.DTO;

public class ContaRequestDTO
{
    public string? Descricao { get; set; }

    // Vazio no cadastro = 0; vazio na alteração = mantém o atual.
    public decimal? SaldoInicial { get; set; }

    // Cartão de crédito. Só vale no cadastro: o tipo não muda depois.
    public bool Cartao { get; set; }
    public decimal? Limite { get; set; }
    public int? DiaFechamento { get; set; }
    public int? DiaVencimento { get; set; }
}
