using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Infrastructure.Push;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace App.Tests.Infrastructure;

public class WebPushSenderTests
{
    private readonly Servidor _servidor = new();

    private WebPushSender Criar(WebPushOptions options)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_servidor, disposeHandler: false));
        return new WebPushSender(factory, Options.Create(options), NullLogger<WebPushSender>.Instance);
    }

    private static (string Publica, string Privada) GerarChaves()
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = ec.ExportParameters(true);
        return (Base64Url.EncodeToString([0x04, .. p.Q.X!, .. p.Q.Y!]), Base64Url.EncodeToString(p.D!));
    }

    private static WebPushOptions Validas()
    {
        var (publica, privada) = GerarChaves();
        return new WebPushOptions { PublicKey = publica, PrivateKey = privada, Subject = "https://exemplo.com" };
    }

    private static InscricaoPush Aparelho()
        => new()
        {
            Id = 1,
            Endpoint = "https://fcm.googleapis.com/fcm/send/abc",
            P256dh = GerarChaves().Publica,
            Auth = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16))
        };

    [Theory]
    [InlineData(HttpStatusCode.Created, ResultadoPush.Enviado)]
    [InlineData(HttpStatusCode.Gone, ResultadoPush.InscricaoExpirada)]
    [InlineData(HttpStatusCode.NotFound, ResultadoPush.InscricaoExpirada)]
    [InlineData(HttpStatusCode.InternalServerError, ResultadoPush.Falha)]
    public async Task Enviar_TraduzARespostaDoServico(HttpStatusCode status, ResultadoPush esperado)
    {
        _servidor.Status = status;

        var resultado = await Criar(Validas()).Enviar(Aparelho(), new NotificacaoPush("Título", "Corpo", "/agenda"), TestContext.Current.CancellationToken);

        Assert.Equal(esperado, resultado);
        Assert.Equal("vapid", _servidor.Autorizacao, ignoreCase: true);
        Assert.Equal("aes128gcm", _servidor.Codificacao);
    }

    [Fact]
    public void SemChaves_FicaDesativado()
        => Assert.False(Criar(new WebPushOptions()).Configurado);

    [Fact]
    public void ChaveInvalidaOuSemContato_NaoSobe()
    {
        Assert.Throws<InvalidOperationException>(() => Criar(new WebPushOptions { PublicKey = "abc", PrivateKey = "def", Subject = "https://exemplo.com" }));
        var semContato = Validas();
        semContato.Subject = null;
        Assert.Throws<InvalidOperationException>(() => Criar(semContato));
    }

    private sealed class Servidor : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; }
        public string? Autorizacao { get; private set; }
        public string? Codificacao { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Autorizacao = request.Headers.Authorization?.Scheme;
            Codificacao = request.Content?.Headers.ContentEncoding.SingleOrDefault();
            return Task.FromResult(new HttpResponseMessage(Status));
        }
    }
}
