using App.Common;

namespace App.Domain.DTO;

public class LembreteDTO
{
    // false = servidor sem chaves VAPID: a tela avisa que as notificações estão indisponíveis.
    public bool Disponivel { get; set; }
    public string? ChavePublica { get; set; }
    public bool Ativo { get; set; }

    // "HH:mm", horário de Brasília.
    public string Horario { get; set; } = string.Empty;

    // Lembra mesmo no dia com lançamentos registrados.
    public bool LembrarSempre { get; set; }

    // Aparelhos do próprio usuário: a tela compara com a inscrição do navegador atual.
    public List<string> Endpoints { get; set; } = [];
}

public class LembreteRequestDTO
{
    public bool Ativo { get; set; }
    public string? Horario { get; set; }
    public bool LembrarSempre { get; set; } = true;
}

// Inscrição devolvida pelo navegador (PushSubscription).
public class InscricaoPushRequestDTO
{
    [NaoLogar]
    public string? Endpoint { get; set; }

    [NaoLogar]
    public string? P256dh { get; set; }

    [NaoLogar]
    public string? Auth { get; set; }
}

// Conteúdo da notificação, lido pelo wwwroot/sw.js. Não leva valores: aparece na tela bloqueada.
// UrlSemGastos: quando informada, a notificação ganha os botões "Registrar gasto" (Url) e "Não tive gastos".
public record NotificacaoPush(string Titulo, string Corpo, string Url, string? UrlSemGastos = null);

public enum ResultadoPush
{
    Enviado,

    // O navegador cancelou a inscrição (404/410): deve ser apagada.
    InscricaoExpirada,
    Falha
}
