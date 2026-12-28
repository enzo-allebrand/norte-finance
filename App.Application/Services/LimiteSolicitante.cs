using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace App.Application.Services;

// Contagem por rede de origem + e-mail em 24 horas (singleton, em memória). Os limites do CodigoVerificacaoService
// são por conta; sem este, quem só conhece o e-mail gastaria sozinho os envios e as tentativas do dono.
public class LimiteSolicitante
{
    private const int MaximoChaves = 10_000;
    private static readonly TimeSpan Janela = TimeSpan.FromHours(24);
    private readonly ConcurrentDictionary<string, (DateTime Inicio, int Usos)> _usos = new();

    public bool Permitir(string acao, string email, string? ip, int maximo)
    {
        var agora = DateTime.UtcNow;
        if (_usos.Count > MaximoChaves)
        {
            foreach (var vencido in _usos.Where(x => agora - x.Value.Inicio >= Janela))
            {
                _usos.TryRemove(vencido.Key, out _);
            }
        }

        var atual = _usos.AddOrUpdate($"{acao}|{Rede(ip)}|{email}", _ => (agora, 1),
            (_, x) => agora - x.Inicio >= Janela ? (agora, 1) : (x.Inicio, x.Usos + 1));
        return atual.Usos <= maximo;
    }

    // Uma casa recebe um /64 inteiro de IPv6: trocar o final do endereço não conta como outra origem.
    public static string Rede(string? ip)
    {
        if (!IPAddress.TryParse(ip, out var endereco))
        {
            return "?";
        }

        if (endereco.IsIPv4MappedToIPv6)
        {
            endereco = endereco.MapToIPv4();
        }

        return endereco.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(endereco.GetAddressBytes(), 0, 8)
            : endereco.ToString();
    }
}
