using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IFaturaService
{
    // mes "aaaa-mm" (do fechamento). Vazio = a mais antiga por pagar ou, sem nenhuma, a aberta.
    FaturaDTO Obter(int contaId, string? mes, AuthData auth);
    void Pagar(PagarFaturaRequestDTO request, AuthData auth, string? ip);
}
