using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Faturas dos cartões de crédito.
[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class FaturaController : NorteFinanceControllerBase
{
    private readonly IFaturaService _service;

    public FaturaController(IFaturaService service)
    {
        _service = service;
    }

    [HttpGet("Obter/{contaId:int}")]
    public ActionResult<RetornoApi> Obter(int contaId, [FromQuery] string? mes)
        => Ok(RetornoApi.Sucesso(_service.Obter(contaId, mes, ObterAuth())));

    [HttpPost("Pagar")]
    public ActionResult<RetornoApi> Pagar([FromBody] PagarFaturaRequestDTO request)
    {
        _service.Pagar(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Pagamento da fatura registrado."));
    }
}
