using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class ContaController : NorteFinanceControllerBase
{
    private readonly IContaService _service;

    public ContaController(IContaService service)
    {
        _service = service;
    }

    [HttpGet("Listar")]
    public ActionResult<RetornoApi> Listar()
        => Ok(RetornoApi.Sucesso(_service.Listar(ObterAuth())));

    [HttpPost("Incluir")]
    public ActionResult<RetornoApi> Incluir([FromBody] ContaRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.Incluir(request, ObterAuth(), ObterIp()), "Conta cadastrada com sucesso."));

    [HttpPut("Alterar/{id:int}")]
    public ActionResult<RetornoApi> Alterar(int id, [FromBody] ContaRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.Alterar(id, request, ObterAuth(), ObterIp()), "Conta atualizada com sucesso."));

    [HttpDelete("Excluir/{id:int}")]
    public ActionResult<RetornoApi> Excluir(int id)
    {
        _service.Excluir(id, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Conta excluída com sucesso."));
    }
}
