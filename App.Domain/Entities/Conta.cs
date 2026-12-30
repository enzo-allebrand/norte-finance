using App.Domain.Enums;

namespace App.Domain.Entities;

// Conta do usuário (corrente, poupança, carteira...). O saldo atual não é gravado: é o saldo inicial
// mais as receitas menos as despesas lançadas nela a partir de SaldoDesde (ContaService).
public class Conta
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal SaldoInicial { get; set; }

    // Dia em que o saldo inicial valia: o que é anterior já está nele e fica só no histórico. null = todo lançamento conta.
    public DateOnly? SaldoDesde { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public DateTime DataCriacao { get; set; }
    public TipoConta Tipo { get; set; } = TipoConta.Conta;

    // Só cartão: limite e dias de fechamento e vencimento da fatura.
    public decimal? Limite { get; set; }
    public int? DiaFechamento { get; set; }
    public int? DiaVencimento { get; set; }

    // Só cofrinho: percentual do CDI (null = não rende), último dia já rendido e a fração de centavo que sobrou.
    public decimal? PercentualCdi { get; set; }
    public DateOnly? RendimentoAte { get; set; }
    public decimal RendimentoPendente { get; set; }

    // Só cofrinho: conta cujas despesas geram troco para ele, e quantas vezes o troco (1 a 10).
    public int? TrocoContaId { get; set; }
    public Conta? TrocoConta { get; set; }
    public int? TrocoMultiplicador { get; set; }
}
