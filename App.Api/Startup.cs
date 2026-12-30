using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using App.Api.Auth;
using App.Api.Erros;
using App.Api.Workers;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Interfaces.Repositories;
using App.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace App.Api;

public class Startup
{
    // Nomes das políticas de rate limit usadas em [EnableRateLimiting(...)].
    public const string PoliticaLogin = "login";
    public const string PoliticaCadastro = "cadastro";

    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _env;

    public Startup(IConfiguration configuration, IWebHostEnvironment env)
    {
        _configuration = configuration;
        _env = env;
    }

    public void ConfigureServices(IServiceCollection services)
    {
        var connectionString = _configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'DefaultConnection' não configurada (ConnectionStrings__DefaultConnection).");
        }

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        // Atrás do Caddy, o IP real vem em X-Forwarded-For (rate limit e logs por cliente, não pelo proxy).
        services.Configure<ForwardedHeadersOptions>(options => Configuracao.ProxiesConfiaveis.Configurar(options, _configuration));

        // LogErroActionFilter: parâmetros da action para o log de erros + tratamento da exceção (ErroApi).
        // RenovarTokenFilter: sessão deslizante (token renovado em toda resposta autenticada).
        services.AddControllers(options =>
            {
                options.Filters.Add<LogErroActionFilter>();
                options.Filters.Add<RenovarTokenFilter>();
            })
            .AddJsonOptions(x => x.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase)
            // Corpo/query que nem chega a ser lido (JSON malformado, número ou data inválidos): aviso genérico.
            // As regras com mensagem para o usuário ficam nos services (RegraNegocioException).
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = _ =>
                    new BadRequestObjectResult(RetornoApi.Aviso("Dados inválidos. Verifique os campos preenchidos."));
            });
        services.AddTransient<ErroApi>();

        ConfigureAuthorization(services);
        ConfigureRateLimiting(services);
        ConfigureCors(services);

        services.AddEndpointsApiExplorer();
        services.AddOpenApi();
        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");
        services.AddHostedService<LancamentoFixoWorker>();
        services.AddHostedService<LembreteWorker>();
        services.AddHostedService<CofrinhoWorker>();
        services.AddHostedService<RecuperacaoSenhaWorker>();

        Persistence.DependencyInjectionConfig.Inject(services);
        Application.DependencyInjectionConfig.Inject(services);
        Infrastructure.DependencyInjectionConfig.Inject(services, _configuration);
    }

    public void Configure(IApplicationBuilder app)
    {
        app.UseForwardedHeaders();

        // Exceção fora das actions (middleware, eventos do JwtBearer) cai no ErrorController.
        app.UseExceptionHandler("/error");

        if (!_env.IsDevelopment())
        {
            app.UseHsts();
        }

        // Cabeçalhos de segurança em todas as respostas.
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers["Content-Security-Policy"] = "frame-ancestors 'none'";
            headers["Cache-Control"] = "no-store";
            await next();
        });

        app.UseRouting();
        // CORS antes do rate limiter: garante os cabeçalhos Access-Control-* também nas respostas 429.
        app.UseCors("WebClient");
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
            endpoints.MapHealthChecks("/health").AllowAnonymous().DisableRateLimiting();

            if (_env.IsDevelopment())
            {
                endpoints.MapOpenApi();
            }
        });
    }

    private void ConfigureAuthorization(IServiceCollection services)
    {
        var secao = _configuration.GetSection(JwtIssuerOptions.SecaoConfiguracao);
        var secret = secao["Secret"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            throw new InvalidOperationException("Configuração 'Jwt:Secret' não definida (variável de ambiente Jwt__Secret).");
        }

        if (Encoding.UTF8.GetByteCount(secret) < 32)
        {
            throw new InvalidOperationException("A chave 'Jwt:Secret' deve possuir pelo menos 32 bytes.");
        }

        // Repositório público: valores de exemplo (SUBSTITUA_..., troque...) são conhecidos e permitiriam forjar tokens.
        if (!_env.IsDevelopment() && (secret.Contains("SUBSTITUA", StringComparison.OrdinalIgnoreCase)
                                      || secret.Contains("troque", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Configure uma chave real em 'Jwt:Secret' (variável de ambiente Jwt__Secret) antes de executar em produção.");
        }

        var jwtOptions = new JwtIssuerOptions
        {
            Issuer = secao["Issuer"] ?? "NorteFinance.Api",
            Audience = secao["Audience"] ?? "NorteFinance.Web",
            ValidFor = TimeSpan.FromMinutes(int.TryParse(secao["ExpirationMinutes"], out var minutos) && minutos > 0 ? minutos : 300),
            ValidForManterConectado = TimeSpan.FromHours(int.TryParse(secao["ManterConectadoHoras"], out var horas) && horas > 0 ? horas : 168),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256)
        };

        services.Configure<JwtIssuerOptions>(options =>
        {
            options.Issuer = jwtOptions.Issuer;
            options.Audience = jwtOptions.Audience;
            options.ValidFor = jwtOptions.ValidFor;
            options.ValidForManterConectado = jwtOptions.ValidForManterConectado;
            options.SigningCredentials = jwtOptions.SigningCredentials;
        });

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Mantém "sub", "Permissao" e "sessao_expira" com os nomes originais (lidos por AuthData/policies).
                options.MapInboundClaims = false;
                options.TokenValidationParameters = jwtOptions.ParametrosValidacao();
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = ValidarUsuarioDoToken,
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        await EscreverRetorno(context.Response, StatusCodes.Status401Unauthorized,
                            RetornoApi.Erro("Sessão expirada ou inválida. Faça login para continuar."));
                    },
                    OnForbidden = context => EscreverRetorno(context.Response, StatusCodes.Status403Forbidden,
                        RetornoApi.AcessoNegado("Você não tem permissão para realizar esta operação."))
                };
            });

        // Uma policy por perfil (claim "Permissao" = nome do enum): [Authorize(Policy = nameof(TipoUsuario.Usuario))].
        services.AddAuthorization(options =>
        {
            foreach (var permissao in Enum.GetValues<TipoUsuario>())
            {
                options.AddPolicy(permissao.ToString(), policy => policy.RequireClaim(JwtIssuerOptions.ClaimPermissao, permissao.ToString()));
            }
        });
    }

    // O token vale até expirar, mas o usuário pode ter sido removido ou ter trocado a senha depois do login: confere
    // no banco a cada requisição autenticada.
    private static async Task ValidarUsuarioDoToken(TokenValidatedContext context)
    {
        AuthData auth;
        try
        {
            auth = JwtIssuerOptions.GetAuthData(context.Principal!);
        }
        catch (Exception)
        {
            context.Fail("Token inválido.");
            return;
        }

        var permissaoClaim = context.Principal!.FindFirst(JwtIssuerOptions.ClaimPermissao)?.Value;
        if (permissaoClaim != auth.Permissao.ToString())
        {
            context.Fail("Token inválido.");
            return;
        }

        var usuarios = context.HttpContext.RequestServices.GetRequiredService<IRepositoryBase<Usuario>>();
        var valido = await usuarios.Query(u => u.Id == auth.IdUsuario && u.VersaoSessao == auth.VersaoSessao)
            .AnyAsync(context.HttpContext.RequestAborted);
        if (!valido)
        {
            context.Fail("Usuário removido ou sessão encerrada.");
        }
    }

    // Rate limiting: limite global por IP (fallback) + políticas estritas para login e cadastro (anti força-bruta e spam).
    private static void ConfigureRateLimiting(IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, cancellationToken) => new ValueTask(EscreverRetorno(
                context.HttpContext.Response,
                StatusCodes.Status429TooManyRequests,
                RetornoApi.Aviso("Muitas tentativas em sequência. Aguarde um instante e tente novamente."),
                cancellationToken));

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(Ip(httpContext), _ => JanelaPorMinuto(300)));

            options.AddPolicy(PoliticaLogin, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter($"{PoliticaLogin}:{Ip(httpContext)}", _ => JanelaPorMinuto(15)));

            options.AddPolicy(PoliticaCadastro, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter($"{PoliticaCadastro}:{Ip(httpContext)}", _ => JanelaPorMinuto(5)));
        });
    }

    // Origens permitidas (App.Web). Em produção o Web e a API ficam no mesmo domínio (Caddy: /api/* -> API),
    // então CORS só importa em dev ou se a API for publicada em outro host.
    private void ConfigureCors(IServiceCollection services)
    {
        var allowedOrigins = _configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (allowedOrigins.Length == 0 && _env.IsDevelopment())
        {
            allowedOrigins = ["http://localhost:5280", "https://localhost:7280"];
        }

        services.AddCors(options =>
        {
            options.AddPolicy("WebClient", policy =>
            {
                if (allowedOrigins.Length > 0)
                {
                    policy
                        .WithOrigins(allowedOrigins)
                        .WithHeaders("Authorization", "Content-Type", "Accept", "X-Requested-With")
                        .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS");
                }
            });
        });
    }

    private static string Ip(HttpContext httpContext)
        => httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";

    private static FixedWindowRateLimiterOptions JanelaPorMinuto(int limite)
        => new() { PermitLimit = limite, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 };

    private static Task EscreverRetorno(HttpResponse response, int statusCode, RetornoApi retorno, CancellationToken cancellationToken = default)
    {
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        return response.WriteAsync(JsonSerializer.Serialize(retorno), cancellationToken);
    }
}
