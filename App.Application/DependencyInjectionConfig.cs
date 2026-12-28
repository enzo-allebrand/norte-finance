using App.Application.Services;
using App.Domain.Interfaces.Application;
using Microsoft.Extensions.DependencyInjection;

namespace App.Application;

// Todo service novo é registrado aqui.
public static class DependencyInjectionConfig
{
    public static void Inject(IServiceCollection services)
    {
        services.AddTransient<ILoginService, LoginService>();
        services.AddTransient<IUsuarioService, UsuarioService>();
        services.AddTransient<IContaService, ContaService>();
        services.AddTransient<ICategoriaService, CategoriaService>();
        services.AddTransient<ITransacaoService, TransacaoService>();
        services.AddTransient<IDashboardService, DashboardService>();
        services.AddTransient<ILancamentoFixoService, LancamentoFixoService>();
        services.AddTransient<IRelatorioService, RelatorioService>();
        services.AddTransient<IAgendaService, AgendaService>();
        services.AddTransient<ILembreteService, LembreteService>();

        // Logs
        services.AddTransient<ILogService, LogService>();
        services.AddTransient<ILogErroService, LogErroService>();
    }
}
