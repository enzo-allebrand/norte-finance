using App.Domain.Interfaces.Application;

namespace App.Api.Workers;

// Envia os códigos de "Esqueci minha senha" pedidos em Usuario/SolicitarRecuperacao.
public class RecuperacaoSenhaWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IFilaRecuperacaoSenha _fila;
    private readonly ILogger<RecuperacaoSenhaWorker> _logger;

    public RecuperacaoSenhaWorker(IServiceScopeFactory scopeFactory, IFilaRecuperacaoSenha fila, ILogger<RecuperacaoSenhaWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _fila = fila;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var pedido in _fila.Ler(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IUsuarioService>().EnviarRecuperacao(pedido, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Erro ao enviar um código de recuperação de senha.");
                _scopeFactory.RegistrarErro(ex);
            }
        }
    }
}
