using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class RelatorioController : NorteFinanceControllerBase
{
    private readonly IRelatorioService _service;

    public RelatorioController(IRelatorioService service)
    {
        _service = service;
    }

    // Mesmos filtros do extrato (Transacao/Listar) + semTransferencias.
    [HttpGet("Extrato")]
    public ActionResult<RetornoApi> Extrato([FromQuery] TransacaoFiltroDTO filtro)
        => Ok(RetornoApi.Sucesso(_service.Extrato(filtro, ObterAuth(), ObterIp())));
}
