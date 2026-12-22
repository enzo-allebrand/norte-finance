using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IContaService
{
    // Contas do usuário com o saldo apurado (também usado pelo DashboardService).
    List<ContaSaldoDTO> Listar(AuthData auth);
    ContaSaldoDTO Incluir(ContaRequestDTO request, AuthData auth, string? ip);
    ContaSaldoDTO Alterar(int id, ContaRequestDTO request, AuthData auth, string? ip);

    // Conta com lançamentos não pode ser excluída (RegraNegocioException).
    void Excluir(int id, AuthData auth, string? ip);
}
