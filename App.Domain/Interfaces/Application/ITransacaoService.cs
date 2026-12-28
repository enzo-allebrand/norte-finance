using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;

namespace App.Domain.Interfaces.Application;

public interface ITransacaoService
{
    // Extrato filtrado, do mais recente para o mais antigo.
    List<TransacaoDTO> Listar(TransacaoFiltroDTO filtro, AuthData auth);

    // Uma página do extrato (a partir de 1), com os totais do filtro inteiro.
    ExtratoPaginaDTO ListarPagina(TransacaoFiltroDTO filtro, int pagina, int tamanho, AuthData auth);

    // Descrições já usadas, da mais recente para a mais antiga, com a última categoria e conta.
    List<SugestaoLancamentoDTO> Sugestoes(AuthData auth);

    // Últimos lançamentos do usuário (tela inicial).
    List<TransacaoDTO> ListarUltimas(AuthData auth, int quantidade);

    // Com Parcelas (só cartão), grava uma por mês e devolve a primeira.
    TransacaoDTO Incluir(TransacaoRequestDTO request, AuthData auth, string? ip);

    // Transferência não pode ser editada: exclua e registre de novo.
    TransacaoDTO Alterar(int id, TransacaoRequestDTO request, AuthData auth, string? ip);

    // Em transferência, excluirPar remove também o lançamento da outra conta. Parcela: sai a compra inteira.
    void Excluir(int id, bool excluirPar, AuthData auth, string? ip);

    // Grava a saída na origem e a entrada no destino com o mesmo TransferenciaId. Devolve o id.
    Guid Transferir(TransferenciaRequestDTO request, AuthData auth, string? ip);

    // A categoria "Transferência" (Ambos) do usuário, criada se não existir. Chamar dentro de ExecuteExclusivo.
    Categoria CategoriaTransferencia(AuthData auth);

    // Somas por conta/tipo/transferência/futuro, calculadas no banco.
    List<SaldoAgregadoDTO> AgregarSaldos(int usuarioId);
}
