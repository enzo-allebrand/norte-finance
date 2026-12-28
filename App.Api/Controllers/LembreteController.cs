using App.Api.Erros;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Lembrete diário e aparelhos que recebem notificações (Web Push).
[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class LembreteController : NorteFinanceControllerBase
{
    private readonly ILembreteService _service;

    public LembreteController(ILembreteService service)
    {
        _service = service;
    }

    [HttpGet("Obter")]
    public ActionResult<RetornoApi> Obter()
        => Ok(RetornoApi.Sucesso(_service.Obter(ObterAuth())));

    [HttpPut("Salvar")]
    [MensagemConflito("A configuração foi alterada agora há pouco. Atualize a página.")]
    public ActionResult<RetornoApi> Salvar([FromBody] LembreteRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.Salvar(request, ObterAuth(), ObterIp()), "Lembrete salvo com sucesso."));

    [HttpPost("InscreverAparelho")]
    [MensagemConflito("As notificações deste aparelho já estão sendo ativadas. Atualize a página.")]
    public ActionResult<RetornoApi> InscreverAparelho([FromBody] InscricaoPushRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.InscreverAparelho(request, ObterAuth(), ObterIp()), "Notificações ativadas neste aparelho."));

    // POST (e não DELETE) para o endpoint ir no corpo: na URL ele ficaria nos logs de acesso.
    [HttpPost("RemoverAparelho")]
    public ActionResult<RetornoApi> RemoverAparelho([FromBody] InscricaoPushRequestDTO request)
    {
        _service.RemoverAparelho(request.Endpoint, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Notificações desativadas neste aparelho."));
    }

    [HttpPost("EnviarTeste")]
    public async Task<ActionResult<RetornoApi>> EnviarTeste(CancellationToken cancellationToken)
    {
        await _service.EnviarTeste(ObterAuth(), cancellationToken);
        return Ok(RetornoApi.Sucesso(message: "Notificação de teste enviada."));
    }
}
