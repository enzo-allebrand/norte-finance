using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IContaService
{
    // Contas do usuário com o saldo apurado.
    List<ContaSaldoDTO> Listar(AuthData auth);

    // Mesmo resultado a partir dos agregados já consultados (ITransacaoService.AgregarSaldos): o DashboardService
    // usa os agregados também nos totais e não refaz a soma de todos os lançamentos.
    List<ContaSaldoDTO> Listar(AuthData auth, IReadOnlyCollection<SaldoAgregadoDTO> agregados);
    ContaSaldoDTO Incluir(ContaRequestDTO request, AuthData auth, string? ip);
    ContaSaldoDTO Alterar(int id, ContaRequestDTO request, AuthData auth, string? ip);

    // Conta com lançamentos não pode ser excluída (RegraNegocioException).
    void Excluir(int id, AuthData auth, string? ip);
}
