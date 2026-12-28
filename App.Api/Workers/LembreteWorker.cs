using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Infrastructure;

namespace App.Api.Workers;

// Envia o lembrete diário no horário de cada usuário. A regra fica no LembreteService.EnviarPendentes; aqui só o
// agendamento e o scope. Intervalo menor que 1 minuto para não pular um lembrete marcado para 23:59.
public class LembreteWorker : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(30);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IPushSender _pushSender;
    private readonly ILogger<LembreteWorker> _logger;

    public LembreteWorker(IServiceScopeFactory scopeFactory, IPushSender pushSender, ILogger<LembreteWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _pushSender = pushSender;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_pushSender.Configurado)
        {
            _logger.LogWarning("Lembretes desativados: configure WebPush:PublicKey, WebPush:PrivateKey e WebPush:Subject.");
            return;
        }

        using var timer = new PeriodicTimer(Intervalo);
        var falhando = false;
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var avisados = await scope.ServiceProvider.GetRequiredService<ILembreteService>()
                    .EnviarPendentes(DateTime.Now, stoppingToken);
                falhando = false;

                if (avisados > 0)
                {
                    _logger.LogInformation("Lembretes: {Avisados} usuário(s) avisado(s).", avisados);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Erro na rotina de lembretes. Nova tentativa em instantes.");

                // Só a primeira falha seguida vai para o LogErro: com o banco fora seriam 2 registros por minuto.
                if (!falhando)
                {
                    _scopeFactory.RegistrarErro(ex);
                }
                falhando = true;
            }
        }
    }
}
