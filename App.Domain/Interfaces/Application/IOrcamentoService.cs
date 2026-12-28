using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IOrcamentoService
{
    // Limites com o gasto do mês atual, do mais comprometido para o menos.
    List<OrcamentoDTO> Listar(AuthData auth);

    // Um limite por categoria: salvar de novo substitui.
    void Salvar(OrcamentoRequestDTO request, AuthData auth, string? ip);
    void Excluir(int id, AuthData auth, string? ip);
}
