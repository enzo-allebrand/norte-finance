using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Categoria automática da importação: regras por texto e categorias padrão.
[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class RegraCategoriaController : NorteFinanceControllerBase
{
    private readonly IRegraCategoriaService _service;

    public RegraCategoriaController(IRegraCategoriaService service)
    {
        _service = service;
    }

    [HttpGet("Listar")]
    public ActionResult<RetornoApi> Listar()
        => Ok(RetornoApi.Sucesso(_service.Listar(ObterAuth())));

    [HttpPost("Incluir")]
    public ActionResult<RetornoApi> Incluir([FromBody] RegraCategoriaRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.Incluir(request, ObterAuth(), ObterIp()), "Regra cadastrada com sucesso."));

    [HttpPut("Alterar/{id:int}")]
    public ActionResult<RetornoApi> Alterar(int id, [FromBody] RegraCategoriaRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.Alterar(id, request, ObterAuth(), ObterIp()), "Regra atualizada com sucesso."));

    [HttpDelete("Excluir/{id:int}")]
    public ActionResult<RetornoApi> Excluir(int id)
    {
        _service.Excluir(id, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Regra excluída com sucesso."));
    }

    [HttpPut("SalvarPadrao")]
    public ActionResult<RetornoApi> SalvarPadrao([FromBody] CategoriasPadraoRequestDTO request)
    {
        _service.SalvarPadrao(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Categorias padrão salvas."));
    }
}
