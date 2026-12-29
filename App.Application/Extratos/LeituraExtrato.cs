using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using App.Domain.DTO;

namespace App.Application.Extratos;

// Linhas de um CSV depois do cabeçalho, com acesso às colunas pelo índice.
public record TabelaCsv(List<string> Colunas, List<List<string>> Linhas)
{
    public int Indice(Predicate<string> nome) => Colunas.FindIndex(nome);

    // Coluna ausente (índice negativo) ou linha curta = vazio.
    public static string Valor(List<string> linha, int indice)
        => indice >= 0 && indice < linha.Count ? linha[indice].Trim() : string.Empty;
}

// O que os leitores de extrato têm em comum: CSV, data, valor e montagem do item.
public static partial class LeituraExtrato
{
    private const int LinhasAteCabecalho = 30;

    private static readonly string[] FormatosData =
    [
        "dd/MM/yyyy", "yyyy-MM-dd", "dd/MM/yy", "dd-MM-yyyy", "dd.MM.yyyy", "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss",
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss"
    ];

    // Procura a primeira linha cujas colunas (normalizadas) servem: há bancos que põem agência, conta e período antes do
    // cabeçalho. null = não encontrou com nenhum separador.
    public static TabelaCsv? LocalizarTabela(string conteudo, Predicate<List<string>> cabecalhoServe)
    {
        foreach (var separador in (char[])[';', ',', '\t'])
        {
            var linhas = SepararCsv(conteudo, separador);
            for (var i = 0; i < Math.Min(linhas.Count, LinhasAteCabecalho); i++)
            {
                var colunas = linhas[i].Select(Normalizar).ToList();
                if (cabecalhoServe(colunas))
                {
                    return new TabelaCsv(colunas, linhas.Skip(i + 1).Where(x => x.Any(c => c.Trim().Length > 0)).ToList());
                }
            }
        }

        return null;
    }

    public static DateOnly? LerData(string texto)
        => DateOnly.TryParseExact(texto, FormatosData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia) ? dia : null;

    public static TimeOnly? LerHora(string texto)
        => TimeOnly.TryParseExact(texto, ["HH:mm", "HH:mm:ss", "H:mm", "H:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var hora)
            ? hora : null;

    // Linha sem data ou valor (e linha de saldo) conta como ignorada.
    public static void Adicionar(ImportacaoAnaliseDTO analise, DateOnly? data, string descricao, decimal? valor, string? identificador,
        TimeOnly? hora = null, string? detalhe = null)
    {
        // Linhas de saldo não são movimentação.
        if (data is not { Year: >= 1900 and <= 2100 } dia || valor is null or 0m
            || Normalizar(descricao).StartsWith("saldo", StringComparison.Ordinal))
        {
            analise.Ignoradas++;
            return;
        }

        var limpa = Espacos().Replace(descricao, " ").Trim();
        analise.Itens.Add(new ImportacaoItemDTO
        {
            Data = dia,
            Hora = hora,
            Descricao = limpa.Length == 0 ? "Sem descrição" : limpa.Length > 500 ? limpa[..500] : limpa,
            Valor = decimal.Round(Math.Abs(valor.Value), 2),
            Tipo = valor > 0 ? "R" : "D",
            Detalhe = string.IsNullOrWhiteSpace(detalhe) ? null : detalhe,
            Identificador = identificador
        });
    }

    // "1.234,56", "1234.56", "-R$ 10,00", "10,00-", "10,00 D". O último separador é o decimal.
    public static decimal? LerValor(string texto)
    {
        var limpo = texto.Replace("R$", "", StringComparison.OrdinalIgnoreCase).Replace("\u2212", "-").Trim().ToUpperInvariant();
        var negativo = limpo.Contains('-') || limpo.StartsWith('(') || limpo.EndsWith('D');
        var numero = new string(limpo.Where(c => char.IsAsciiDigit(c) || c is '.' or ',').ToArray());
        if (!numero.Any(char.IsAsciiDigit))
        {
            return null;
        }

        var posicao = numero.LastIndexOfAny(['.', ',']);
        // Três dígitos depois de um separador que só aparece uma vez ("1.234") é milhar, não centavos.
        var decimais = posicao < 0 ? 0 : numero.Length - posicao - 1;
        var temDecimal = posicao >= 0 && decimais != 3;
        var inteiro = new string((temDecimal ? numero[..posicao] : numero).Where(char.IsAsciiDigit).ToArray());
        var fracao = temDecimal ? numero[(posicao + 1)..] : "0";

        return decimal.TryParse($"{(inteiro.Length == 0 ? "0" : inteiro)}.{(fracao.Length == 0 ? "0" : fracao)}",
            NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor)
            ? negativo ? -valor : valor
            : null;
    }

    // Minúsculas, sem acento e sem BOM.
    public static string Normalizar(string texto)
        => new string(texto.Trim('\uFEFF', ' ', '"').Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();

    // Aspas protegem separador e quebra de linha; "" dentro de aspas é uma aspa.
    private static List<List<string>> SepararCsv(string conteudo, char separador)
    {
        var linhas = new List<List<string>>();
        var linha = new List<string>();
        var campo = new StringBuilder();
        var entreAspas = false;

        for (var i = 0; i < conteudo.Length; i++)
        {
            var c = conteudo[i];
            if (c == '"')
            {
                if (entreAspas && i + 1 < conteudo.Length && conteudo[i + 1] == '"')
                {
                    campo.Append('"');
                    i++;
                }
                else
                {
                    entreAspas = !entreAspas;
                }
            }
            else if (!entreAspas && (c == separador || c is '\n' or '\r'))
            {
                linha.Add(campo.ToString());
                campo.Clear();
                if (c != separador)
                {
                    linhas.Add(linha);
                    linha = [];
                }
            }
            else
            {
                campo.Append(c);
            }
        }

        linha.Add(campo.ToString());
        linhas.Add(linha);
        return linhas;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();
}
