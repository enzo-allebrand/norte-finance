using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface ICofrinhoService
{
    // Lança a diferença entre o saldo do banco e o do app. Devolve a diferença (0 = já estava igual).
    decimal Ajustar(int id, AjustarCofrinhoRequestDTO request, AuthData auth, string? ip);

    // Rende os dias já fechados (até ontem) de todos os cofrinhos. Devolve quantos renderam.
    Task<int> Render(DateOnly hoje, CancellationToken cancellationToken);
}
