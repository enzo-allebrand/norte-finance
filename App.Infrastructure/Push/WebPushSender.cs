using System.Net;
using System.Text.Json;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Interfaces.Infrastructure;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace App.Infrastructure.Push;

// Singleton: valida as chaves uma vez (ao subir a API) e guarda o cache dos tokens assinados.
public sealed class WebPushSender : IPushSender
{
    public const string NomeHttpClient = "web-push";

    // Celular desligado recebe se voltar em até 4 h; depois disso o lembrete do dia perdeu o sentido.
    private const int ValidadeSegundos = 4 * 60 * 60;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebPushSender> _logger;
    private readonly WebPushOptions _options;
    private readonly VapidTokenCache _cache = new();

    public WebPushSender(IHttpClientFactory httpClientFactory, IOptions<WebPushOptions> options, ILogger<WebPushSender> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;

        _options = options.Value;

        if (_options.Vazia)
        {
            return;
        }

        const string mensagemInvalida =
            "Configuração 'WebPush' inválida: confira PublicKey, PrivateKey (base64url) e Subject (https:// ou mailto:).";
        if (string.IsNullOrWhiteSpace(_options.Subject))
        {
            throw new InvalidOperationException(mensagemInvalida);
        }

        try
        {
            using var _ = CriarVapid();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(mensagemInvalida, ex);
        }
        Configurado = true;
    }

    public bool Configurado { get; }
    public string? ChavePublica => Configurado ? _options.PublicKey : null;

    public async Task<ResultadoPush> Enviar(InscricaoPush inscricao, NotificacaoPush notificacao, CancellationToken cancellationToken)
    {
        if (!Configurado)
        {
            return ResultadoPush.Falha;
        }

        var destino = new PushSubscription { Endpoint = inscricao.Endpoint };
        destino.SetKey(PushEncryptionKeyName.P256DH, inscricao.P256dh);
        destino.SetKey(PushEncryptionKeyName.Auth, inscricao.Auth);

        var mensagem = new PushMessage(JsonSerializer.Serialize(notificacao, Json))
        {
            Topic = "lembrete",
            TimeToLive = ValidadeSegundos,
            Urgency = PushMessageUrgency.High
        };

        try
        {
            using var vapid = CriarVapid();
            var cliente = new PushServiceClient(_httpClientFactory.CreateClient(NomeHttpClient))
            {
                DefaultAuthentication = vapid,
                AutoRetryAfter = false
            };
            await cliente.RequestPushMessageDeliveryAsync(destino, mensagem, cancellationToken);
            return ResultadoPush.Enviado;
        }
        catch (PushServiceClientException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return ResultadoPush.InscricaoExpirada;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Só o host: o endpoint completo permite enviar para o aparelho.
            _logger.LogWarning(ex, "Falha ao enviar notificação para {Host} (inscrição {Id}).",
                new Uri(inscricao.Endpoint).Host, inscricao.Id);
            return ResultadoPush.Falha;
        }
    }

    // Uma instância por envio: a assinatura (ECDsa) não é garantida em uso simultâneo por várias threads.
    private VapidAuthentication CriarVapid()
        => new(_options.PublicKey, _options.PrivateKey) { Subject = _options.Subject, TokenCache = _cache };
}
