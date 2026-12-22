namespace App.Domain.Enums;

// Natureza do lançamento. O valor é o código gravado no banco e trafegado na API ("R"/"D").
public enum TipoTransacao
{
    Receita = 'R',
    Despesa = 'D'
}
