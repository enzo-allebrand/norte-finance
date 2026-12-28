using System.Collections.Concurrent;
using Lib.Net.Http.WebPush.Authentication;

namespace App.Infrastructure.Push;

// Token VAPID por serviço de push. São poucos destinos (lista fixa em InscricaoPushValidador).
public class VapidTokenCache : IVapidTokenCache
{
    private readonly ConcurrentDictionary<string, (string Token, DateTimeOffset Expira)> _tokens = new();

    public void Put(string audience, DateTimeOffset expiration, string token)
        => _tokens[audience] = (token, expiration);

    public string? Get(string audience)
        => _tokens.TryGetValue(audience, out var item) && item.Expira > DateTimeOffset.UtcNow.AddMinutes(1) ? item.Token : null;
}
