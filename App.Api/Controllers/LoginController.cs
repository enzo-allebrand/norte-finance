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
    public ActionResult<RetornoApi> Logar([FromBody] LoginRequestDTO request)
    {
        var login = _service.Logar(request, ObterIp());

        if (request.ManterConectado)
        {
            login.Auth.SessaoExpiraEm = JwtOptions.NovoTetoSessao();
        }

        return Ok(RetornoApi.Sucesso(login.Usuario, "Login realizado com sucesso.", JwtOptions.Token(login.Auth)));
    }
}
