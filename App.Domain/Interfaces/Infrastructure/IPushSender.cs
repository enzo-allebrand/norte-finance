using App.Domain.DTO;
using App.Domain.Entities;

namespace App.Domain.Interfaces.Infrastructure;

// Envio de Web Push (App.Infrastructure). Sem chaves VAPID configuradas, Configurado = false.
public interface IPushSender
{
    bool Configurado { get; }
    string? ChavePublica { get; }

    // Não lança exceção por falha de envio: devolve o resultado.
    Task<ResultadoPush> Enviar(InscricaoPush inscricao, NotificacaoPush notificacao, CancellationToken cancellationToken);
}
