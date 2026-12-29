using System.Collections.Concurrent;
using App.Domain.Entities;

namespace App.Application.Services;

// A última exclusão de cada usuário, guardada em memória para o "Desfazer". Singleton: some ao reiniciar a API,
// e aí o usuário só perde a opção de desfazer.
public class LancamentosExcluidos
{
    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<int, Exclusao> _porUsuario = new();

    // ContasPagas: contas a pagar que tinham algum destes lançamentos como pagamento (id da conta -> id do lançamento).
    public record Exclusao(Guid Codigo, List<Transacao> Lancamentos, Dictionary<int, int> ContasPagas, DateTime Expira);

    public Guid Guardar(int usuarioId, List<Transacao> lancamentos, Dictionary<int, int> contasPagas)
    {
        var agora = DateTime.UtcNow;
        foreach (var vencida in _porUsuario.Where(x => x.Value.Expira < agora))
        {
            _porUsuario.TryRemove(vencida);
        }

        var exclusao = new Exclusao(Guid.NewGuid(), lancamentos, contasPagas, agora + Validade);
        _porUsuario[usuarioId] = exclusao;
        return exclusao.Codigo;
    }

    public Exclusao? Buscar(int usuarioId, Guid codigo)
        => _porUsuario.TryGetValue(usuarioId, out var exclusao) && exclusao.Codigo == codigo && exclusao.Expira >= DateTime.UtcNow
            ? exclusao
            : null;

    // Só remove se ainda for a mesma: uma exclusão mais nova continua podendo ser desfeita.
    public void Descartar(int usuarioId, Exclusao exclusao)
        => _porUsuario.TryRemove(KeyValuePair.Create(usuarioId, exclusao));
}
