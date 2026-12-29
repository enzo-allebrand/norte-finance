using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface ILancamentoExclusaoService
{
    // Em transferência, excluirPar remove também o lançamento da outra conta. Parcela: sai a compra inteira.
    // Devolve o código para Desfazer.
    Guid Excluir(int id, bool excluirPar, AuthData auth, string? ip);

    // Grava de novo o que a última exclusão do usuário removeu, por alguns minutos.
    void Desfazer(Guid codigo, AuthData auth, string? ip);
}
