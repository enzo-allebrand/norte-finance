namespace App.Domain.Interfaces.Infrastructure;

public interface ITaxaCdiClient
{
    // Taxas publicadas no período (% ao dia). Dia sem publicação não vem na lista.
    Task<List<(DateOnly Data, decimal Valor)>> Buscar(DateOnly de, DateOnly ate, CancellationToken cancellationToken);
}
