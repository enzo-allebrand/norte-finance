using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Exceptions;

namespace App.Application.Extratos;

// Banco sem layout próprio: OFX (SGML ou XML) ou CSV com cabeçalho de nomes conhecidos.
public partial class LeitorExtratoPadrao : ILeitorExtrato
{
    // O CSV de cartão costuma vir com o sinal trocado; o ImportacaoService usa o formato para corrigir.
    public const string FormatoCsv = "CSV";

    private static readonly string[] NomesData = ["data", "date", "data lancamento", "data do lancamento", "data da compra", "data movimento", "data mov."];
    private static readonly string[] NomesDescricao = ["descricao", "title", "historico", "lancamento", "estabelecimento", "description", "detalhes", "memo"];
    private static readonly string[] NomesValor = ["valor", "amount", "value", "valor (r$)", "valor r$", "valor em r$", "valor (em r$)"];
    private static readonly string[] NomesCredito = ["credito", "entrada", "entradas", "credito (r$)", "entradas (r$)"];
    private static readonly string[] NomesDebito = ["debito", "saida", "saidas", "debito (r$)", "saidas (r$)"];

    public BancoExtrato Banco => BancoExtrato.Outro;
    public string Nome => "Outro banco (OFX ou CSV)";
    public string Instrucao => "No aplicativo ou site do banco, exporte o extrato em OFX (preferível) ou em CSV com colunas de data, descrição e valor.";

    public ImportacaoAnaliseDTO Ler(string conteudo)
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
            LeituraExtrato.Adicionar(analise,
                DateOnly.TryParseExact(data.Length >= 8 ? data[..8] : data, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia) ? dia : null,
                descricao, LeituraExtrato.LerValor(Campo("TRNAMT")), identificador.Length is > 0 and <= 100 ? identificador : null);
        }
        return analise;
    }

    private static ImportacaoAnaliseDTO LerCsv(string conteudo)
    {
        var tabela = LeituraExtrato.LocalizarTabela(conteudo, x => x.Any(NomesData.Contains) && x.Any(NomesDescricao.Contains)
                && x.Any(c => NomesValor.Contains(c) || NomesCredito.Contains(c) || NomesDebito.Contains(c)))
            ?? throw new RegraNegocioException("Não reconheci as colunas do arquivo. Confira o banco escolhido. O CSV precisa ter cabeçalho com data, descrição e valor; se o banco oferecer OFX, prefira esse formato.");

        var data = tabela.Indice(NomesData.Contains);
        var valor = tabela.Indice(NomesValor.Contains);
        var credito = tabela.Indice(NomesCredito.Contains);
        var debito = tabela.Indice(NomesDebito.Contains);
        var descricoes = NomesDescricao.Select(x => tabela.Colunas.IndexOf(x)).Where(x => x >= 0).ToList();

        var analise = new ImportacaoAnaliseDTO { Formato = FormatoCsv };
        foreach (var linha in tabela.Linhas)
        {
            var quantia = LeituraExtrato.LerValor(TabelaCsv.Valor(linha, valor));
            if (valor < 0)
            {
                // Colunas separadas: o débito pode vir com ou sem sinal.
                quantia = Math.Abs(LeituraExtrato.LerValor(TabelaCsv.Valor(linha, credito)) ?? 0m)
                          - Math.Abs(LeituraExtrato.LerValor(TabelaCsv.Valor(linha, debito)) ?? 0m);
            }

            var descricao = descricoes.Select(x => TabelaCsv.Valor(linha, x)).FirstOrDefault(x => x.Length > 0) ?? string.Empty;
            LeituraExtrato.Adicionar(analise, LeituraExtrato.LerData(TabelaCsv.Valor(linha, data)), descricao, quantia, null);
        }
        return analise;
    }

    [GeneratedRegex("</STMTTRN>|</BANKTRANLIST>", RegexOptions.IgnoreCase)]
    private static partial Regex FimBlocoOfx();
}
