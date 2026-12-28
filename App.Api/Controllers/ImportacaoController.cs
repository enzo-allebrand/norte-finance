using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Importação do extrato do banco (OFX ou CSV).
[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class ImportacaoController : NorteFinanceControllerBase
{
    private readonly IImportacaoService _service;

    public ImportacaoController(IImportacaoService service)
    {
        _service = service;
    }

    [HttpPost("Analisar")]
    public ActionResult<RetornoApi> Analisar([FromBody] AnalisarImportacaoRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.Analisar(request, ObterAuth())));

    [HttpPost("Confirmar")]
    public ActionResult<RetornoApi> Confirmar([FromBody] ConfirmarImportacaoRequestDTO request)
    {
        var (incluidos, ignorados) = _service.Confirmar(request, ObterAuth(), ObterIp());
        var sobra = ignorados > 0 ? $" {ignorados} já tinham sido importados." : "";
        return Ok(RetornoApi.Sucesso(new { incluidos, ignorados }, $"{incluidos} lançamento(s) importado(s).{sobra}"));
    }
}
