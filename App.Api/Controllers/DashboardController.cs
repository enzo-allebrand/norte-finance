using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Tela inicial.
[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class DashboardController : NorteFinanceControllerBase
{
    private readonly IDashboardService _service;

    public DashboardController(IDashboardService service)
    {
        _service = service;
    }

    [HttpGet("Resumo")]
    public ActionResult<RetornoApi> Resumo()
        => Ok(RetornoApi.Sucesso(_service.Resumo(ObterAuth())));
}
