using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface ILembreteService
{
    LembreteDTO Obter(AuthData auth);
    LembreteDTO Salvar(LembreteRequestDTO request, AuthData auth, string? ip);

    // Primeiro aparelho sem configuração salva já liga o lembrete no horário padrão.
    LembreteDTO InscreverAparelho(InscricaoPushRequestDTO request, AuthData auth, string? ip);
    void RemoverAparelho(string? endpoint, AuthData auth, string? ip);

    // Devolve em quantos aparelhos a notificação foi entregue ao serviço de push.
    Task<int> EnviarTeste(AuthData auth, CancellationToken cancellationToken);

    // Rotina: lembretes com horário vencido e ainda não enviados hoje. Devolve quantos usuários foram avisados.
    Task<int> EnviarPendentes(DateTime agora, CancellationToken cancellationToken);
}
