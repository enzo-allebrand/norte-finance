using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IContaPagarService
{
    List<ContaPagarDTO> Listar(AuthData auth);

    // Pendentes vencidas ou que vencem em até "dias" dias.
    List<ContaPagarDTO> ListarProximas(int dias, AuthData auth);
    void Incluir(ContaPagarRequestDTO request, AuthData auth, string? ip);
    void Alterar(int id, ContaPagarRequestDTO request, AuthData auth, string? ip);
    void Excluir(int id, AuthData auth, string? ip);

    // Registra o lançamento e, se for mensal, cria a do mês seguinte.
    void Pagar(int id, PagarContaRequestDTO request, AuthData auth, string? ip);
}
