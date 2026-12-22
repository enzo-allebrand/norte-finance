namespace App.Domain.Enums;

// Conversão entre os enums de tipo e o código de uma letra usado no banco e na API.
public static class CodigoTipo
{
    public static string ParaCodigo(this TipoTransacao tipo)
        => ((char)tipo).ToString();

    public static string ParaCodigo(this TipoCategoria tipo)
        => ((char)tipo).ToString();

    // Código inválido ou vazio: null (o service decide a mensagem).
    public static TipoTransacao? ParaTipoTransacao(string? codigo)
        => Normalizar(codigo) switch
        {
            'R' => TipoTransacao.Receita,
            'D' => TipoTransacao.Despesa,
            _ => null
        };

    public static TipoCategoria? ParaTipoCategoria(string? codigo)
        => Normalizar(codigo) switch
        {
            'R' => TipoCategoria.Receita,
            'D' => TipoCategoria.Despesa,
            'A' => TipoCategoria.Ambos,
            _ => null
        };

    // Categoria "Ambos" aceita qualquer lançamento; as demais, só o da mesma natureza.
    public static bool Aceita(this TipoCategoria categoria, TipoTransacao transacao)
        => categoria == TipoCategoria.Ambos || (char)categoria == (char)transacao;

    private static char? Normalizar(string? codigo)
    {
        var texto = codigo?.Trim();
        return texto is { Length: 1 } ? char.ToUpperInvariant(texto[0]) : null;
    }
}
