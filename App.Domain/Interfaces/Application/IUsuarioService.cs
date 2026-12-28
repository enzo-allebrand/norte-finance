using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IUsuarioService
{
    // Cria o usuário e envia o código de confirmação. Só entra depois de ConfirmarEmail.
    Task Cadastrar(CadastrarUsuarioRequestDTO request, string? ip, CancellationToken cancellationToken);
    LoginResultadoDTO ConfirmarEmail(ConfirmarEmailRequestDTO request, string? ip);

    // Só enfileira (a resposta é a mesma com ou sem cadastro); o RecuperacaoSenhaWorker chama EnviarRecuperacao.
    void SolicitarRecuperacao(string? email, string? ip);
    Task EnviarRecuperacao(PedidoRecuperacao pedido, CancellationToken cancellationToken);
    void RedefinirSenha(RedefinirSenhaRequestDTO request, string? ip);

    // Encerra as outras sessões e notificações; devolve o AuthData para o token novo desta.
    AuthData AlterarSenha(AlterarSenhaRequestDTO request, AuthData auth, string? ip);

    // Dados do usuário do token. Usuário removido: NaoAutenticadoException.
    UsuarioAutenticadoDTO ObterAutenticado(AuthData auth);
    void ConcluirPrimeiroAcesso(PrimeiroAcessoRequestDTO request, AuthData auth, string? ip);
}
