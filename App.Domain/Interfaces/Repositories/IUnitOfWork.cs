namespace App.Domain.Interfaces.Repositories;

// Transação de banco para operações que gravam mais de uma vez (ex.: cadastro do usuário com as
// categorias padrão). Dentro de uma transação já aberta, só executa a ação.
public interface IUnitOfWork
{
    void ExecuteInTransaction(Action action);
    T ExecuteInTransaction<T>(Func<T> action);
}
