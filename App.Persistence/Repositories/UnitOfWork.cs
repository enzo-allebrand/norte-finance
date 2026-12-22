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
            throw;
        }
    }
}
