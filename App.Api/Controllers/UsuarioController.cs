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

    // Só cria o cadastro e envia o código: a sessão vem em ConfirmarEmail.
    [HttpPost("Cadastrar")]
    [AllowAnonymous]
    [EnableRateLimiting(Startup.PoliticaCadastro)]
    [MensagemConflito(UsuarioService.MensagemEmailEmUso)]
    public async Task<ActionResult<RetornoApi>> Cadastrar([FromBody] CadastrarUsuarioRequestDTO request, CancellationToken cancellationToken)
    {
        await _service.Cadastrar(request, ObterIp(), cancellationToken);
        return Ok(RetornoApi.Sucesso(message: "Enviamos um código de confirmação para o seu e-mail."));
    }

    [HttpPost("ConfirmarEmail")]
    [AllowAnonymous]
    [EnableRateLimiting(Startup.PoliticaLogin)]
    public ActionResult<RetornoApi> ConfirmarEmail([FromBody] ConfirmarEmailRequestDTO request)
    {
        var login = _service.ConfirmarEmail(request, ObterIp());
        if (request.ManterConectado)
        {
            login.Auth!.SessaoExpiraEm = JwtOptions.NovoTetoSessao();
        }

        return Ok(RetornoApi.Sucesso(login.Usuario, "E-mail confirmado com sucesso.", JwtOptions.Token(login.Auth!)));
    }

    // Mesma resposta com ou sem cadastro para o e-mail.
    [HttpPost("SolicitarRecuperacao")]
    [AllowAnonymous]
    [EnableRateLimiting(Startup.PoliticaCadastro)]
    public async Task<ActionResult<RetornoApi>> SolicitarRecuperacao([FromBody] SolicitarRecuperacaoRequestDTO request, CancellationToken cancellationToken)
    {
        await _service.SolicitarRecuperacao(request.Email, ObterIp(), cancellationToken);
        return Ok(RetornoApi.Sucesso(message: "Se houver um cadastro com este e-mail, o código chega em instantes."));
    }

    [HttpPost("RedefinirSenha")]
    [AllowAnonymous]
    [EnableRateLimiting(Startup.PoliticaLogin)]
    public ActionResult<RetornoApi> RedefinirSenha([FromBody] RedefinirSenhaRequestDTO request)
    {
        _service.RedefinirSenha(request, ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Senha alterada. Entre com a nova senha."));
    }

    // Token novo para esta sessão; as outras são encerradas.
    [HttpPost("AlterarSenha")]
    [Authorize(Policy = nameof(TipoUsuario.Usuario))]
    [EnableRateLimiting(Startup.PoliticaLogin)]
    public ActionResult<RetornoApi> AlterarSenha([FromBody] AlterarSenhaRequestDTO request)
    {
        var auth = _service.AlterarSenha(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Senha alterada com sucesso. Os outros aparelhos foram desconectados.", token: JwtOptions.Token(auth)));
    }

    [HttpPost("ConcluirPrimeiroAcesso")]
    [Authorize(Policy = nameof(TipoUsuario.Usuario))]
    public ActionResult<RetornoApi> ConcluirPrimeiroAcesso([FromBody] PrimeiroAcessoRequestDTO request)
    {
        _service.ConcluirPrimeiroAcesso(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Tudo pronto! Você já pode registrar seus lançamentos."));
    }

    // Usuário da sessão (topo das telas). Também serve para o front confirmar que o token vale.
    [HttpGet("Autenticado")]
    [Authorize(Policy = nameof(TipoUsuario.Usuario))]
    public ActionResult<RetornoApi> Autenticado()
        => Ok(RetornoApi.Sucesso(_service.ObterAutenticado(ObterAuth())));
}
