using System.Globalization;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Exceptions;

namespace App.Application.Extratos;

// PicPay, conta pessoal (só exporta CSV): data, hora, tipo, origem / destino, valor (negativo = saída) e forma de pagamento.
public class LeitorExtratoPicPay : ILeitorExtrato
{
    public BancoExtrato Banco => BancoExtrato.PicPay;
    public string Nome => "PicPay";
    public string Instrucao => "No aplicativo do PicPay, exporte o extrato da conta em CSV.";

    public ImportacaoAnaliseDTO Ler(string conteudo)
    {
        var tabela = LeituraExtrato.LocalizarTabela(conteudo, x => x.Any(EhData) && x.Contains("tipo") && x.Any(EhPessoa) && x.Any(EhValor))
            ?? throw new RegraNegocioException("O arquivo não parece ser um extrato do PicPay: faltam as colunas data, tipo, origem / destino e valor.");

        var data = tabela.Indice(EhData);
        var hora = tabela.Indice(x => x.StartsWith("hora", StringComparison.Ordinal));
        var tipo = tabela.Indice(x => x == "tipo");
        var pessoa = tabela.Indice(EhPessoa);
        var valor = tabela.Indice(EhValor);
        var forma = tabela.Indice(x => x.StartsWith("forma", StringComparison.Ordinal));

        // Formato próprio: o sinal do PicPay já é o certo.
        var analise = new ImportacaoAnaliseDTO { Formato = "PicPay" };
        foreach (var linha in tabela.Linhas)
        {
            var dia = LeituraExtrato.LerData(TabelaCsv.Valor(linha, data));
            var horario = LeituraExtrato.LerHora(TabelaCsv.Valor(linha, hora));
            var quantia = LeituraExtrato.LerValor(TabelaCsv.Valor(linha, valor));
            var movimento = TabelaCsv.Valor(linha, tipo);

            LeituraExtrato.Adicionar(analise, dia, Descrever(movimento, TabelaCsv.Valor(linha, pessoa)), quantia,
                Identificar(dia, horario, quantia), horario,
                string.Join(" · ", new[] { movimento, TabelaCsv.Valor(linha, forma) }.Where(x => x.Length > 0)));
        }
        return analise;
    }

    private static bool EhData(string coluna) => coluna == "data";
    private static bool EhPessoa(string coluna) => coluna.Contains("origem") || coluna.Contains("destino");
    private static bool EhValor(string coluna) => coluna.StartsWith("valor", StringComparison.Ordinal);

    // Compra: só o estabelecimento, que é o que se repete e serve para sugerir a categoria.
    private static string Descrever(string tipo, string pessoa)
        => pessoa.Length == 0 ? tipo
            : tipo.Length == 0 || LeituraExtrato.Normalizar(tipo).StartsWith("compra", StringComparison.Ordinal) ? pessoa
            : $"{tipo} - {pessoa}";

    // O arquivo não traz identificador: data, hora e valor bastam para reconhecer o mesmo movimento em outro extrato.
    private static string? Identificar(DateOnly? dia, TimeOnly? hora, decimal? valor)
        => dia is null || hora is null || valor is null
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"picpay {dia:yyyy-MM-dd} {hora:HH:mm:ss} {valor:0.00}");
}
