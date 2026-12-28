using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IPainelService
{
    // meses: o atual e os anteriores (1 = só o atual).
    PainelDTO Obter(int meses, AuthData auth);
}
