using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Lançamentos fixos (recorrentes): salário no último dia útil, aluguel todo dia 10...
[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class LancamentoFixoController : NorteFinanceControllerBase
{
    private readonly ILancamentoFixoService _service;

    public LancamentoFixoController(ILancamentoFixoService service)
    {
        _service = service;
    }

    [HttpGet("Listar")]
    public ActionResult<RetornoApi> Listar()
        => Ok(RetornoApi.Sucesso(_service.Listar(ObterAuth())));

    [HttpPost("Incluir")]
    public ActionResult<RetornoApi> Incluir([FromBody] LancamentoFixoRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.Incluir(request, ObterAuth(), ObterIp()), "Lançamento fixo cadastrado com sucesso."));

    [HttpPut("Alterar/{id:int}")]
    public ActionResult<RetornoApi> Alterar(int id, [FromBody] LancamentoFixoRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.Alterar(id, request, ObterAuth(), ObterIp()), "Lançamento fixo atualizado com sucesso."));

    [HttpPost("AlterarStatus/{id:int}")]
    public ActionResult<RetornoApi> AlterarStatus(int id, [FromQuery] bool ativo)
        => Ok(RetornoApi.Sucesso(_service.AlterarStatus(id, ativo, ObterAuth(), ObterIp()),
            ativo ? "Lançamento fixo reativado." : "Lançamento fixo pausado."));

    [HttpDelete("Excluir/{id:int}")]
    public ActionResult<RetornoApi> Excluir(int id)
    {
        _service.Excluir(id, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Lançamento fixo excluído. Os lançamentos já gerados continuam no extrato."));
    }

    // Prévia das próximas datas no formulário (não grava nada).
    [HttpGet("Simular")]
    public ActionResult<RetornoApi> Simular([FromQuery] int regra, [FromQuery] int dia, [FromQuery] DateOnly? dataInicio)
        => Ok(RetornoApi.Sucesso(_service.Simular(regra, dia, dataInicio, 3)));
}
