using System.Globalization;
using System.Net;
using System.Text.Json;
using App.Domain.Interfaces.Infrastructure;

namespace App.Infrastructure.BancoCentral;

// Série 12 do SGS (CDI, % ao dia), pública e sem chave. A consulta leva só o período: nenhum dado de usuário.
public class TaxaCdiClient : ITaxaCdiClient
{
    public const string UrlBase = "https://api.bcb.gov.br/dados/serie/bcdata.sgs.12/";

    private readonly HttpClient _http;

    public TaxaCdiClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<(DateOnly Data, decimal Valor)>> Buscar(DateOnly de, DateOnly ate, CancellationToken cancellationToken)
    {
        var url = string.Create(CultureInfo.InvariantCulture, $"dados?formato=json&dataInicial={de:dd/MM/yyyy}&dataFinal={ate:dd/MM/yyyy}");
        using var resposta = await _http.GetAsync(url, cancellationToken);

        // Período sem nenhuma taxa publicada.
        if (resposta.StatusCode == HttpStatusCode.NotFound)
        {
            return [];
        }

        resposta.EnsureSuccessStatusCode();
        await using var conteudo = await resposta.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(conteudo, cancellationToken: cancellationToken);
        return json.RootElement.EnumerateArray()
            .Select(x => (
                Data: DateOnly.ParseExact(x.GetProperty("data").GetString()!, "dd/MM/yyyy", CultureInfo.InvariantCulture),
                Valor: decimal.Parse(x.GetProperty("valor").GetString()!, CultureInfo.InvariantCulture)))
            // O serviço pode devolver a última taxa conhecida para um período ainda sem publicação.
            .Where(x => x.Data >= de && x.Data <= ate)
            .ToList();
    }
}
