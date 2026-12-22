using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface ICategoriaService
{
    List<CategoriaDTO> Listar(AuthData auth);
    CategoriaDTO Incluir(CategoriaRequestDTO request, AuthData auth, string? ip);
    CategoriaDTO Alterar(int id, CategoriaRequestDTO request, AuthData auth, string? ip);

    // Categoria com lançamentos não pode ser excluída (RegraNegocioException).
    void Excluir(int id, AuthData auth, string? ip);
}
