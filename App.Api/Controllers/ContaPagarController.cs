using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Contas a pagar (boletos e contas com vencimento).
[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class ContaPagarController : NorteFinanceControllerBase
{
    private readonly IContaPagarService _service;

    public ContaPagarController(IContaPagarService service)
    {
        _service = service;
    }

    [HttpGet("Listar")]
    public ActionResult<RetornoApi> Listar()
        => Ok(RetornoApi.Sucesso(_service.Listar(ObterAuth())));

    [HttpPost("Incluir")]
    public ActionResult<RetornoApi> Incluir([FromBody] ContaPagarRequestDTO request)
    {
        _service.Incluir(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Conta a pagar cadastrada."));
    }

    [HttpPut("Alterar/{id:int}")]
    public ActionResult<RetornoApi> Alterar(int id, [FromBody] ContaPagarRequestDTO request)
    {
        _service.Alterar(id, request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Conta a pagar atualizada."));
    }

    [HttpDelete("Excluir/{id:int}")]
    public ActionResult<RetornoApi> Excluir(int id)
    {
        _service.Excluir(id, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Conta a pagar excluída."));
    }

    [HttpPost("Pagar/{id:int}")]
    public ActionResult<RetornoApi> Pagar(int id, [FromBody] PagarContaRequestDTO request)
    {
        _service.Pagar(id, request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Pagamento registrado no extrato."));
    }
}
