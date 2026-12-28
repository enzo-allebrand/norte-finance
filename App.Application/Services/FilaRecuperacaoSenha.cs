using System.Threading.Channels;
using App.Domain.Interfaces.Application;

namespace App.Application.Services;

// Singleton em memória: pedido perdido num reinício da API é refeito pelo usuário em "Reenviar código".
public class FilaRecuperacaoSenha : IFilaRecuperacaoSenha
{
    private readonly Channel<PedidoRecuperacao> _canal = Channel.CreateBounded<PedidoRecuperacao>(100);

    public bool Enfileirar(PedidoRecuperacao pedido)
        => _canal.Writer.TryWrite(pedido);

    public IAsyncEnumerable<PedidoRecuperacao> Ler(CancellationToken cancellationToken)
        => _canal.Reader.ReadAllAsync(cancellationToken);
}
