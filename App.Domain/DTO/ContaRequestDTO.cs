namespace App.Domain.DTO;

public class ContaRequestDTO
{
    public string? Descricao { get; set; }

    // Vazio no cadastro = 0; vazio na alteração = mantém o atual.
    public decimal? SaldoInicial { get; set; }

    // Lançamentos antes deste dia não mudam o saldo; vazio = todos contam. Gravado junto com o SaldoInicial.
    public DateOnly? SaldoDesde { get; set; }

    // Cartão de crédito ou cofrinho. Só vale no cadastro: o tipo não muda depois.
    public bool Cartao { get; set; }
    public decimal? Limite { get; set; }
    public int? DiaFechamento { get; set; }
    public int? DiaVencimento { get; set; }

    // Cofrinho: percentual do CDI (vazio = não rende) e a conta cujas despesas geram troco (vazio = sem troco).
    public bool Cofrinho { get; set; }
    public decimal? PercentualCdi { get; set; }
    public int? TrocoContaId { get; set; }
    public int? TrocoMultiplicador { get; set; }
}
