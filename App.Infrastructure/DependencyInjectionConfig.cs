using App.Domain.Interfaces.Infrastructure;
using App.Infrastructure.BancoCentral;
using App.Infrastructure.Email;
using App.Infrastructure.Push;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace App.Infrastructure;

// Integrações com serviços externos.
public static class DependencyInjectionConfig
{
    public static void Inject(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<WebPushOptions>(configuration.GetSection(WebPushOptions.SecaoConfiguracao));

        // Sem redirecionamento: o host do endpoint foi validado, o destino de um redirect não.
        services.AddHttpClient(WebPushSender.NomeHttpClient, client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
            // O log padrão do HttpClient grava a URL inteira, e o endpoint identifica o aparelho.
            .RemoveAllLoggers();

        services.AddSingleton<IPushSender, WebPushSender>();

        services.AddHttpClient<ITaxaCdiClient, TaxaCdiClient>(client =>
        {
            client.BaseAddress = new Uri(TaxaCdiClient.UrlBase);
            client.Timeout = TimeSpan.FromSeconds(20);
        });

        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SecaoConfiguracao));
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
    }
}
