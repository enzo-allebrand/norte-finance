using System.Linq.Expressions;
using App.Domain.Interfaces.Repositories;

namespace App.Tests.Helpers;

// IRepositoryBase em memória para testar os services sem banco. Insert numera o Id como o Postgres faria.
// Diferença do real: Query devolve as próprias instâncias (o real é AsNoTracking) e não preenche navegações;
// testes que projetam Conta/Categoria do lançamento precisam montar as navegações nos dados.
public class RepositorioFake<T> : IRepositoryBase<T> where T : class
{
    private int _proximoId = 1000;

    public List<T> Dados { get; } = [];
    public int QuantidadeSaves { get; private set; }

    public RepositorioFake(params T[] dados)
    {
        Dados.AddRange(dados);
    }

    public void Insert(T entity)
    {
        AtribuirId(entity);
        Dados.Add(entity);
        QuantidadeSaves++;
    }

    public void InsertRange(IEnumerable<T> entities)
    {
        foreach (var entity in entities)
        {
            AtribuirId(entity);
            Dados.Add(entity);
        }
        QuantidadeSaves++;
    }

    public void Update(T entity)
    {
        var indice = Dados.FindIndex(x => Id(x) == Id(entity));
        if (indice >= 0)
        {
            Dados[indice] = entity;
        }
        QuantidadeSaves++;
    }

    public void Remove(T entity)
    {
        Dados.RemoveAll(x => Id(x) == Id(entity));
        QuantidadeSaves++;
    }

    public void RemoveRange(IEnumerable<T> entities)
    {
        var ids = entities.Select(Id).ToHashSet();
        Dados.RemoveAll(x => ids.Contains(Id(x)));
        QuantidadeSaves++;
    }

    public T? FindById(int id)
        => Dados.FirstOrDefault(x => Id(x) == id);

    public IQueryable<T> Query(Expression<Func<T, bool>> where)
        => Dados.AsQueryable().Where(where);

    private void AtribuirId(T entity)
    {
        if (Id(entity) == 0)
        {
            typeof(T).GetProperty("Id")!.SetValue(entity, ++_proximoId);
        }
    }

    private static int Id(T entity)
        => (int)typeof(T).GetProperty("Id")!.GetValue(entity)!;
}
