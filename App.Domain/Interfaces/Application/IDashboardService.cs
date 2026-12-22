using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IDashboardService
{
    DashboardResumoDTO Resumo(AuthData auth);
}
