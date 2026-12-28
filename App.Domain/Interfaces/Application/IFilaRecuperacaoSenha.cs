namespace App.Domain.Interfaces.Application;

public record PedidoRecuperacao(string Email, string? Ip);

// Pedidos de "Esqueci minha senha", atendidos fora da requisição: a resposta não muda nem demora mais quando o
// e-mail tem cadastro.
public interface IFilaRecuperacaoSenha
{
    // false = fila cheia.
    bool Enfileirar(PedidoRecuperacao pedido);
    IAsyncEnumerable<PedidoRecuperacao> Ler(CancellationToken cancellationToken);
}
