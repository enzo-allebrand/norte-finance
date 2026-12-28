namespace App.Domain.Enums;

// Cartão de crédito é uma conta: a compra é uma despesa nela (no dia da compra) e pagar a fatura é uma
// transferência para ela, que não conta como gasto de novo.
public enum TipoConta
{
    Conta = 1,
    Cartao = 2
}
