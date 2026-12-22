using System.Linq.Expressions;

namespace App.Domain.Interfaces.Repositories;

// Repositório genérico. Cada método de escrita chama SaveChanges; para gravar várias tabelas de forma
// atômica, use IUnitOfWork.ExecuteInTransaction. Query é AsNoTracking (leitura e projeção).
public interface IRepositoryBase<TEntity>
{
    void Insert(TEntity entity);
    void InsertRange(IEnumerable<TEntity> entities);
    void Update(TEntity entity);
    void Remove(TEntity entity);
    void RemoveRange(IEnumerable<TEntity> entities);
    TEntity? FindById(int id);
    IQueryable<TEntity> Query(Expression<Func<TEntity, bool>> where);
}
