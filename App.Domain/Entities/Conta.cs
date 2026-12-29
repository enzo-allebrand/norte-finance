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
}
