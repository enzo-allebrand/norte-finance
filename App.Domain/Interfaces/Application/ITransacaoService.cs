using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface ITransacaoService
{
    // Extrato filtrado, do mais recente para o mais antigo.
    List<TransacaoDTO> Listar(TransacaoFiltroDTO filtro, AuthData auth);

    // Últimos lançamentos do usuário (tela inicial).
    List<TransacaoDTO> ListarUltimas(AuthData auth, int quantidade);

    TransacaoDTO Incluir(TransacaoRequestDTO request, AuthData auth, string? ip);

    // Transferência não pode ser editada: exclua e registre de novo.
    TransacaoDTO Alterar(int id, TransacaoRequestDTO request, AuthData auth, string? ip);

    // Em transferência, excluirPar remove também o lançamento da outra conta.
    void Excluir(int id, bool excluirPar, AuthData auth, string? ip);

    // Grava a saída na origem e a entrada no destino com o mesmo TransferenciaId. Devolve o id.
    Guid Transferir(TransferenciaRequestDTO request, AuthData auth, string? ip);

    // Somas por conta/tipo/transferência, calculadas no banco.
    List<SaldoAgregadoDTO> AgregarSaldos(int usuarioId);
}
