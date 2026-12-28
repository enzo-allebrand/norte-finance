using App.Domain.Interfaces.Application;

namespace App.Api.Workers;

public static class WorkerErros
{
    // Registra no LogErro a falha de uma rotina, em scope próprio. Nunca derruba o worker.
    public static void RegistrarErro(this IServiceScopeFactory scopeFactory, Exception ex)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            scope.ServiceProvider.GetRequiredService<ILogErroService>().RegistrarInterno(ex);
        }
        catch (Exception)
        {
            // Ex.: banco fora do ar. O erro original já foi para o log do container.
        }
    }
}
