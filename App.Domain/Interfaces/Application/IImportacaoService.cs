using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IImportacaoService
{
    // O genérico (OFX ou CSV comum), que é o padrão, e os bancos com leitor próprio.
    List<BancoExtratoDTO> ListarBancos();

    // Lê o arquivo, sugere categorias e aponta prováveis duplicados. Não grava nada.
    ImportacaoAnaliseDTO Analisar(AnalisarImportacaoRequestDTO request, AuthData auth);

    // Grava o que foi revisado; o que já tinha sido importado (mesmo identificador do banco) é ignorado.
    (int Incluidos, int Ignorados) Confirmar(ConfirmarImportacaoRequestDTO request, AuthData auth, string? ip);
}
