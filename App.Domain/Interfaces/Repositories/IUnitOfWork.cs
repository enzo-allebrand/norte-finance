namespace App.Domain.Interfaces.Repositories;

// Transação de banco para operações que gravam mais de uma vez (ex.: transferência com a saída e a
// entrada, lançamento fixo com as ocorrências). Dentro de uma transação já aberta, só executa a ação.
public interface IUnitOfWork
{
    void ExecuteInTransaction(Action action);
    T ExecuteInTransaction<T>(Func<T> action);

    // Transação em que as operações do mesmo usuário esperam umas pelas outras. Para "consulta e só grava se não
    // existir" sem índice único: a consulta precisa estar dentro da ação.
    void ExecuteExclusivo(int usuarioId, Action action);
}
