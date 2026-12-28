using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Dados dos gráficos.
[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class PainelController : NorteFinanceControllerBase
{
    private readonly IPainelService _service;
    private readonly IEstimativaService _estimativaService;

    public PainelController(IPainelService service, IEstimativaService estimativaService)
    {
        _service = service;
        _estimativaService = estimativaService;
    }

    [HttpGet("Obter")]
    public ActionResult<RetornoApi> Obter([FromQuery] int meses = 6)
        => Ok(RetornoApi.Sucesso(_service.Obter(meses, ObterAuth())));

    // Gasto estimado do mês (aaaa-mm; vazio = atual).
    [HttpGet("Estimativa")]
    public ActionResult<RetornoApi> Estimativa([FromQuery] string? mes)
        => Ok(RetornoApi.Sucesso(_estimativaService.Obter(mes, ObterAuth())));
}
