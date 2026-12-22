using App.Api.Auth;
using App.Api.Erros;
using App.Domain.DTO.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace App.Api.Controllers;

// Base das controllers (PortalControllerBase do Portal do Servidor). A action só lê o auth/IP, chama o
// service e monta a resposta (RetornoApi); regra de negócio fica no service. Exceção que sai da action é
// tratada pelo LogErroActionFilter (mesmo formato do TratarErro). Use TratarErro(e) só em catch que
// precisa seguir outro caminho.
[ApiController]
public abstract class NorteFinanceControllerBase : ControllerBase
{
    // Usuário do token validado. Sem token válido: NaoAutenticadoException (401).
    protected AuthData ObterAuth()
        => JwtOptions.GetAuthData(Request.Headers.Authorization.ToString());

    protected string? ObterIp()
        => HttpContext.Connection.RemoteIpAddress?.ToString();

    protected ObjectResult TratarErro(Exception e, string? mensagemConflito = null)
        => HttpContext.RequestServices.GetRequiredService<ErroApi>().Tratar(e, HttpContext, mensagemConflito);

    protected JwtIssuerOptions JwtOptions
        => HttpContext.RequestServices.GetRequiredService<IOptions<JwtIssuerOptions>>().Value;
}
