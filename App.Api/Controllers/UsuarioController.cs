using App.Api.Erros;
using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace App.Api.Controllers;

[Route("[controller]")]
public class UsuarioController : NorteFinanceControllerBase
{
    private readonly IUsuarioService _service;

    public UsuarioController(IUsuarioService service)
    {
        _service = service;
    }

    // Cadastro já entra logado (devolve o token, como o sistema anterior).
    [HttpPost("Cadastrar")]
    [AllowAnonymous]
    [EnableRateLimiting(Startup.PoliticaCadastro)]
    [MensagemConflito(UsuarioService.MensagemEmailEmUso)]
    public ActionResult<RetornoApi> Cadastrar([FromBody] CadastrarUsuarioRequestDTO request)
    {
        var cadastro = _service.Cadastrar(request, ObterIp());
        return Ok(RetornoApi.Sucesso(cadastro.Usuario, "Conta criada com sucesso.", JwtOptions.Token(cadastro.Auth)));
    }

    // Usuário da sessão (topo das telas). Também serve para o front confirmar que o token vale.
    [HttpGet("Autenticado")]
    [Authorize(Policy = nameof(TipoUsuario.Usuario))]
    public ActionResult<RetornoApi> Autenticado()
        => Ok(RetornoApi.Sucesso(_service.ObterAutenticado(ObterAuth())));
}
