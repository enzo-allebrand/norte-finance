using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Application.Services;

// Troco do cofrinho: o que falta para o próximo real, vezes o multiplicador (29,90 com 5x = 0,50).
public static class Troco
{
    public const int MaximoMultiplicador = 10;

    public static decimal Calcular(decimal valor, int multiplicador)
        => (Math.Ceiling(valor) - valor) * multiplicador;

    // Só despesa que muda o saldo da conta e do cofrinho hoje: a futura e a anterior à data do saldo ficam de fora.
    public static bool SeAplica(Transacao despesa, Conta conta, Conta cofrinho)
    {
        var data = DateOnly.FromDateTime(despesa.DataTransacao);
        return despesa.Tipo == TipoTransacao.Despesa
               && conta.Tipo == TipoConta.Conta
               && data <= DateOnly.FromDateTime(DateTime.Today)
               && (conta.SaldoDesde is null || data >= conta.SaldoDesde)
               && (cofrinho.SaldoDesde is null || data >= cofrinho.SaldoDesde);
    }
}
