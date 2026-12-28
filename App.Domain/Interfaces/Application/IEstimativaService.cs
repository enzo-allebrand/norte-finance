using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IEstimativaService
{
    // mes: "aaaa-mm"; vazio = mês atual.
    EstimativaDTO Obter(string? mes, AuthData auth);
}
