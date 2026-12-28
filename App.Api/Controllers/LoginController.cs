using App.Domain.DTO;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace App.Api.Controllers;

// Entrada no sistema: o LoginService valida as credenciais e a controller emite o JWT.
// Sair = o front apaga o cookie NF-Token (o token não fica guardado no servidor).
[Route("[controller]")]
[AllowAnonymous]
public class LoginController : NorteFinanceControllerBase
{
    private readonly ILoginService _service;

    public LoginController(ILoginService service)
    {
        _service = service;
    }

    [HttpPost("Logar")]
    [EnableRateLimiting(Startup.PoliticaLogin)]
    public async Task<ActionResult<RetornoApi>> Logar([FromBody] LoginRequestDTO request, CancellationToken cancellationToken)
    {
        var login = await _service.Logar(request, ObterIp(), cancellationToken);
        if (login.Auth is null)
        {
            return Ok(RetornoApi.Sucesso(new { confirmacaoPendente = true }, "Confirme seu e-mail com o código que enviamos."));
        }

        if (request.ManterConectado)
        {
            login.Auth.SessaoExpiraEm = JwtOptions.NovoTetoSessao();
        }

        return Ok(RetornoApi.Sucesso(login.Usuario, "Login realizado com sucesso.", JwtOptions.Token(login.Auth)));
    }
}
