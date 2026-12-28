using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using App.Domain.DTO;
using App.Domain.Exceptions;

namespace App.Application.Services;

// Lê o extrato exportado pelo banco: OFX (SGML ou XML) ou CSV com cabeçalho.
public static partial class LeitorExtrato
{
    private const int LinhasAteCabecalho = 30;

    private static readonly string[] NomesData = ["data", "date", "data lancamento", "data do lancamento", "data da compra", "data movimento", "data mov."];
    private static readonly string[] NomesDescricao = ["descricao", "title", "historico", "lancamento", "estabelecimento", "description", "detalhes", "memo"];
    private static readonly string[] NomesValor = ["valor", "amount", "value", "valor (r$)", "valor r$", "valor em r$", "valor (em r$)"];
    private static readonly string[] NomesCredito = ["credito", "entrada", "entradas", "credito (r$)", "entradas (r$)"];
    private static readonly string[] NomesDebito = ["debito", "saida", "saidas", "debito (r$)", "saidas (r$)"];
    private static readonly string[] FormatosData =
    [
        "dd/MM/yyyy", "yyyy-MM-dd", "dd/MM/yy", "dd-MM-yyyy", "dd.MM.yyyy", "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss",
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss"
    ];

    public static ImportacaoAnaliseDTO Ler(string conteudo)
        => conteudo.Contains("<OFX>", StringComparison.OrdinalIgnoreCase) || conteudo.Contains("<STMTTRN>", StringComparison.OrdinalIgnoreCase)
            ? LerOfx(conteudo)
            : LerCsv(conteudo);

    private static ImportacaoAnaliseDTO LerOfx(string conteudo)
    {
        var analise = new ImportacaoAnaliseDTO { Formato = "OFX" };
        foreach (var bloco in conteudo.Split("<STMTTRN>", StringSplitOptions.None).Skip(1))
        {
            var fim = FimBlocoOfx().Match(bloco);
            var texto = fim.Success ? bloco[..fim.Index] : bloco;
            string Campo(string nome) => WebUtility.HtmlDecode(
                Regex.Match(texto, $@"<{nome}>([^<\r\n]*)", RegexOptions.IgnoreCase).Groups[1].Value).Trim();

            var data = Campo("DTPOSTED");
            var descricao = Campo("MEMO") is { Length: > 0 } memo ? memo : Campo("NAME");
            var identificador = Campo("FITID");
            Adicionar(analise,
                DateOnly.TryParseExact(data.Length >= 8 ? data[..8] : data, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia) ? dia : null,
                descricao, LerValor(Campo("TRNAMT")), identificador.Length is > 0 and <= 100 ? identificador : null);
        }
        return analise;
    }

    private static ImportacaoAnaliseDTO LerCsv(string conteudo)
    {
        // Há bancos que põem agência, conta e período antes do cabeçalho: procura a linha que tem as colunas.
        foreach (var separador in (char[])[';', ',', '\t'])
        {
            var linhas = SepararCsv(conteudo, separador);
            for (var i = 0; i < Math.Min(linhas.Count, LinhasAteCabecalho); i++)
            {
                var nomes = linhas[i].Select(Normalizar).ToList();
                var data = nomes.FindIndex(NomesData.Contains);
                var valor = nomes.FindIndex(NomesValor.Contains);
                var credito = nomes.FindIndex(NomesCredito.Contains);
                var debito = nomes.FindIndex(NomesDebito.Contains);
                var descricoes = NomesDescricao.Select(x => nomes.IndexOf(x)).Where(x => x >= 0 && x != data).ToList();
                if (data < 0 || descricoes.Count == 0 || (valor < 0 && credito < 0 && debito < 0))
                {
                    continue;
                }

                var analise = new ImportacaoAnaliseDTO { Formato = "CSV" };
                foreach (var linha in linhas.Skip(i + 1).Where(x => x.Any(c => c.Trim().Length > 0)))
                {
                    string Coluna(int indice) => indice >= 0 && indice < linha.Count ? linha[indice].Trim() : string.Empty;

                    var quantia = LerValor(Coluna(valor));
                    if (valor < 0)
                    {
                        // Colunas separadas: o débito pode vir com ou sem sinal.
                        quantia = Math.Abs(LerValor(Coluna(credito)) ?? 0m) - Math.Abs(LerValor(Coluna(debito)) ?? 0m);
                    }

                    var descricao = descricoes.Select(Coluna).FirstOrDefault(x => x.Length > 0) ?? string.Empty;
                    Adicionar(analise,
                        DateOnly.TryParseExact(Coluna(data), FormatosData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia) ? dia : null,
                        descricao, quantia, null);
                }
                return analise;
            }
        }

        throw new RegraNegocioException("Não reconheci as colunas do arquivo. O CSV precisa ter cabeçalho com data, descrição e valor. Se o banco oferecer OFX, prefira esse formato.");
    }

    private static void Adicionar(ImportacaoAnaliseDTO analise, DateOnly? data, string descricao, decimal? valor, string? identificador)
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
            Descricao = limpa.Length == 0 ? "Sem descrição" : limpa.Length > 500 ? limpa[..500] : limpa,
            Valor = decimal.Round(Math.Abs(valor.Value), 2),
            Tipo = valor > 0 ? "R" : "D",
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

    [GeneratedRegex("</STMTTRN>|</BANKTRANLIST>", RegexOptions.IgnoreCase)]
    private static partial Regex FimBlocoOfx();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();
}
