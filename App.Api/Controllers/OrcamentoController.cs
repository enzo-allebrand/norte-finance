using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Limite mensal de gastos por categoria.
[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class OrcamentoController : NorteFinanceControllerBase
{
    private readonly IOrcamentoService _service;

    public OrcamentoController(IOrcamentoService service)
    {
        _service = service;
    }

    [HttpGet("Listar")]
    public ActionResult<RetornoApi> Listar()
        => Ok(RetornoApi.Sucesso(_service.Listar(ObterAuth())));

    [HttpPost("Salvar")]
    public ActionResult<RetornoApi> Salvar([FromBody] OrcamentoRequestDTO request)
    {
        _service.Salvar(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Limite salvo com sucesso."));
    }

    [HttpDelete("Excluir/{id:int}")]
    public ActionResult<RetornoApi> Excluir(int id)
    {
        _service.Excluir(id, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Limite removido."));
    }
}
