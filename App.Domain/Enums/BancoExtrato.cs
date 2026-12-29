namespace App.Domain.Enums;

// Layout do extrato importado. Banco novo: um valor aqui e uma classe ILeitorExtrato em App.Application/Extratos.
public enum BancoExtrato
{
    // OFX ou CSV comum, reconhecido pelos nomes das colunas.
    Outro = 1,
    PicPay = 2
}
