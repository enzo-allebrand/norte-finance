using System.Net;
using App.Infrastructure.BancoCentral;
using Xunit;

namespace App.Tests.Infrastructure;

public class TaxaCdiClientTests
{
    private readonly Servidor _servidor = new();

    private Task<List<(DateOnly Data, decimal Valor)>> Buscar()
        => new TaxaCdiClient(new HttpClient(_servidor) { BaseAddress = new Uri(TaxaCdiClient.UrlBase) })
            .Buscar(new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 15), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Buscar_LeTaxas_EIgnoraForaDoPeriodo()
    {
        _servidor.Corpo = """[{"data":"11/12/2026","valor":"0.050788"},{"data":"14/12/2026","valor":"0.050788"}]""";

        Assert.Equal([(new DateOnly(2026, 12, 14), 0.050788m)], await Buscar());
        Assert.EndsWith("dataInicial=14/12/2026&dataFinal=15/12/2026", _servidor.Url);
    }

    [Fact]
    public async Task Buscar_SemPublicacao_DevolveVazio_EFalhaDoServicoVaza()
    {
        _servidor.Status = HttpStatusCode.NotFound;
        Assert.Empty(await Buscar());

        _servidor.Status = HttpStatusCode.InternalServerError;
        await Assert.ThrowsAsync<HttpRequestException>(Buscar);
    }

    private sealed class Servidor : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string Corpo { get; set; } = "[]";
        public string? Url { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri!.ToString();
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Corpo) });
        }
    }
}
