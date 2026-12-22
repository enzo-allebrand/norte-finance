namespace App.Domain.Enums;

// Natureza aceita pela categoria. "Ambos" serve para receita e despesa (ex.: Transferência).
// O valor é o código gravado no banco e trafegado na API ("R"/"D"/"A").
public enum TipoCategoria
{
    Receita = 'R',
    Despesa = 'D',
    Ambos = 'A'
}
