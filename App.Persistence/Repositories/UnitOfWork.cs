using App.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace App.Persistence.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;

    public UnitOfWork(AppDbContext context)
    {
        _context = context;
    }

    public void ExecuteInTransaction(Action action)
    {
        ExecuteInTransaction(() =>
        {
            action();
            return true;
        });
    }

    public T ExecuteInTransaction<T>(Func<T> action)
    {
        if (_context.Database.CurrentTransaction is not null || !_context.Database.IsRelational())
        {
            return action();
        }

        using var transaction = _context.Database.BeginTransaction();
        try
        {
            var result = action();
            transaction.Commit();
            return result;
        }
        catch
        {
            transaction.Rollback();
            // O que falhou continua no ChangeTracker (Added/Modified) e o próximo SaveChanges do mesmo
            // contexto tentaria gravar de novo. Ex.: na rotina de lançamentos fixos (um contexto para todos),
            // a falha de um fixo derrubaria os seguintes.
            _context.ChangeTracker.Clear();
            throw;
        }
    }
}
