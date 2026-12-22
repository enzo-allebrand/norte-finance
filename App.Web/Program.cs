var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddRazorPages().AddRazorRuntimeCompilation();
}
else
{
    builder.Services.AddRazorPages();
}

// Content-Security-Policy: só scripts servidos por este site (nenhum script inline, nenhum eval). Reduz o impacto de um
// XSS: um texto malicioso injetado na página não executa e não consegue enviar o token para outro domínio.
// connect-src: a própria origem (produção: Caddy publica a API em /api no mesmo domínio) + a API quando ApiBaseUrl
// for absoluta (dev: https://localhost:7290).
var origemApi = OrigemDe(builder.Configuration["ApiBaseUrl"]);
var csp = string.Join("; ",
    "default-src 'self'",
    "script-src 'self'",
    "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com",
    "font-src 'self' https://fonts.gstatic.com",
    "img-src 'self' data:",
    $"connect-src 'self'{(origemApi is null ? "" : " " + origemApi)}",
    "object-src 'none'",
    "base-uri 'self'",
    "form-action 'self'",
    "frame-ancestors 'none'");

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    context.Response.Headers["Content-Security-Policy"] = csp;
    await next();
});

app.UseRouting();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapGet("/health", () => Results.Text("Healthy"));

app.Run();

// Origem (esquema://host:porta) de uma URL absoluta; null para URL relativa ou vazia.
static string? OrigemDe(string? url)
    => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
        ? uri.GetLeftPart(UriPartial.Authority)
        : null;
