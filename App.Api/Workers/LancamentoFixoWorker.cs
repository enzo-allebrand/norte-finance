using App.Application.Services;
using App.Domain.Interfaces.Application;

namespace App.Api.Workers;

// Gera os lançamentos fixos vencidos: ao subir a API e depois a cada hora (o fuso do container é
// America/Sao_Paulo, então "hoje" é a data de Brasília). A regra fica no LancamentoFixoService.GerarPendentes;
// aqui só o agendamento e o scope. Gerar de novo no mesmo dia não duplica (UltimaOcorrencia + índice único).
public class LancamentoFixoWorker : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LancamentoFixoWorker> _logger;

    public LancamentoFixoWorker(IServiceScopeFactory scopeFactory, ILogger<LancamentoFixoWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Deixa a API terminar de subir (migrations já rodaram no Program.Main).
        await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var criados = scope.ServiceProvider.GetRequiredService<ILancamentoFixoService>()
                    .GerarPendentes(LancamentoFixoService.Hoje());

                if (criados > 0)
                {
                    _logger.LogInformation("Lançamentos fixos: {Criados} lançamento(s) gerado(s).", criados);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Erro na rotina de lançamentos fixos. Nova tentativa na próxima hora.");
                RegistrarErro(ex);
            }

            try
            {
                await Task.Delay(Intervalo, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private void RegistrarErro(Exception ex)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            scope.ServiceProvider.GetRequiredService<ILogErroService>().RegistrarInterno(ex);
        }
        catch (Exception)
        {
            // O registro do erro nunca pode derrubar o worker.
        }
    }
}
