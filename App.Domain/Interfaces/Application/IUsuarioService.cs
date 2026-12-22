using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IUsuarioService
{
    // Cria o usuário com as categorias padrão e já devolve a sessão (entra logado após o cadastro).
    LoginResultadoDTO Cadastrar(CadastrarUsuarioRequestDTO request, string? ip);

    // Dados do usuário do token. Usuário removido: NaoAutenticadoException.
    UsuarioAutenticadoDTO ObterAutenticado(AuthData auth);
}
