using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IRegraCategoriaService
{
    RegrasCategoriaDTO Listar(AuthData auth);
    RegraCategoriaDTO Incluir(RegraCategoriaRequestDTO request, AuthData auth, string? ip);
    RegraCategoriaDTO Alterar(int id, RegraCategoriaRequestDTO request, AuthData auth, string? ip);
    void Excluir(int id, AuthData auth, string? ip);

    // null tira a categoria padrão.
    void SalvarPadrao(CategoriasPadraoRequestDTO request, AuthData auth, string? ip);

    // Preenche a categoria de cada item, nesta ordem: regra, histórico (mesma descrição) e categoria padrão.
    void Categorizar(List<ImportacaoItemDTO> itens, AuthData auth);
}
