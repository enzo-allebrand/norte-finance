using App.Api.Erros;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Agenda de gastos. Os lançamentos do dia são incluídos/alterados/excluídos pelo TransacaoController.
[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class AgendaController : NorteFinanceControllerBase
{
    private readonly IAgendaService _service;

    public AgendaController(IAgendaService service)
    {
        _service = service;
    }

    [HttpGet("Mes")]
    public ActionResult<RetornoApi> Mes([FromQuery] int ano, [FromQuery] int mes)
        => Ok(RetornoApi.Sucesso(_service.Mes(ano, mes, ObterAuth())));

    [HttpPost("MarcarSemGastos")]
    [MensagemConflito("Este dia já foi marcado. Atualize a página.")]
    public ActionResult<RetornoApi> MarcarSemGastos([FromBody] DiaSemGastoRequestDTO request)
    {
        _service.MarcarSemGastos(request.Data, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Dia marcado como sem gastos."));
    }

    [HttpDelete("DesmarcarSemGastos/{data}")]
    public ActionResult<RetornoApi> DesmarcarSemGastos(DateOnly data)
    {
        _service.DesmarcarSemGastos(data, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Marcação removida."));
    }
}
