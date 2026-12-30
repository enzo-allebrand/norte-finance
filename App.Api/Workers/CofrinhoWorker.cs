using App.Application.Services;
using App.Domain.Interfaces.Application;

namespace App.Api.Workers;

// Rende os cofrinhos: ao subir a API e depois a cada hora (a taxa do CDI de um dia sai no começo do dia útil
// seguinte). A regra fica no CofrinhoService.Render; rodar de novo não rende duas vezes (Conta.RendimentoAte).
public class CofrinhoWorker : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CofrinhoWorker> _logger;

    public CofrinhoWorker(IServiceScopeFactory scopeFactory, ILogger<CofrinhoWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

        using var timer = new PeriodicTimer(Intervalo);
        var falhando = false;
        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var renderam = await scope.ServiceProvider.GetRequiredService<ICofrinhoService>()
                    .Render(LancamentoFixoService.Hoje(), stoppingToken);
                falhando = false;
                if (renderam > 0)
                {
                    _logger.LogInformation("Cofrinhos: {Renderam} com rendimento lançado.", renderam);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Erro na rotina dos cofrinhos. Nova tentativa na próxima hora.");

                // Só a primeira falha seguida vai para o LogErro: o Banco Central pode ficar fora por horas.
                if (!falhando)
                {
                    _scopeFactory.RegistrarErro(ex);
                }
                falhando = true;
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
