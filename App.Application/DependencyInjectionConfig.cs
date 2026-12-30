using App.Application.Extratos;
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
        services.AddSingleton<IFilaRecuperacaoSenha, FilaRecuperacaoSenha>();
        services.AddSingleton<LimiteSolicitante>();
        services.AddTransient<ICodigoVerificacaoService, CodigoVerificacaoService>();
        services.AddTransient<IContaService, ContaService>();
        services.AddTransient<ICategoriaService, CategoriaService>();
        services.AddTransient<ITransacaoService, TransacaoService>();
        services.AddTransient<ILancamentoExclusaoService, LancamentoExclusaoService>();
        services.AddSingleton<LancamentosExcluidos>();
        services.AddTransient<IDashboardService, DashboardService>();
        services.AddTransient<ILancamentoFixoService, LancamentoFixoService>();
        services.AddTransient<IRelatorioService, RelatorioService>();
        services.AddTransient<IAgendaService, AgendaService>();
        services.AddTransient<ILembreteService, LembreteService>();
        services.AddTransient<IFaturaService, FaturaService>();
        services.AddTransient<IContaPagarService, ContaPagarService>();
        services.AddTransient<IOrcamentoService, OrcamentoService>();
        services.AddTransient<IPainelService, PainelService>();
        services.AddTransient<IEstimativaService, EstimativaService>();
        services.AddTransient<IImportacaoService, ImportacaoService>();
        services.AddTransient<IRegraCategoriaService, RegraCategoriaService>();
        services.AddTransient<ICofrinhoService, CofrinhoService>();

        // Leitores de extrato: um por banco (a tela de importação lista os registrados).
        services.AddSingleton<ILeitorExtrato, LeitorExtratoPadrao>();
        services.AddSingleton<ILeitorExtrato, LeitorExtratoPicPay>();

        // Logs
        services.AddTransient<ILogService, LogService>();
        services.AddTransient<ILogErroService, LogErroService>();
    }
}
