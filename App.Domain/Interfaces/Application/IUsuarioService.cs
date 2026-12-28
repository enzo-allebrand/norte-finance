using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IUsuarioService
{
    // Cria o usuário e envia o código de confirmação. Só entra depois de ConfirmarEmail.
    Task Cadastrar(CadastrarUsuarioRequestDTO request, string? ip, CancellationToken cancellationToken);
    LoginResultadoDTO ConfirmarEmail(ConfirmarEmailRequestDTO request, string? ip);

    // Sem cadastro com o e-mail: não faz nada (a resposta é a mesma).
    Task SolicitarRecuperacao(string? email, string? ip, CancellationToken cancellationToken);
    void RedefinirSenha(RedefinirSenhaRequestDTO request, string? ip);

    // Encerra as outras sessões; devolve o AuthData para o token novo desta.
    AuthData AlterarSenha(AlterarSenhaRequestDTO request, AuthData auth, string? ip);

    // Dados do usuário do token. Usuário removido: NaoAutenticadoException.
    UsuarioAutenticadoDTO ObterAutenticado(AuthData auth);
    void ConcluirPrimeiroAcesso(PrimeiroAcessoRequestDTO request, AuthData auth, string? ip);
}
