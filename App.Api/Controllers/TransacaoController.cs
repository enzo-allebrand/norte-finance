using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Lançamentos (extrato) e transferências entre contas.
[Route("[controller]")]
[Authorize(Policy = nameof(TipoUsuario.Usuario))]
public class TransacaoController : NorteFinanceControllerBase
{
    private readonly ITransacaoService _service;

    public TransacaoController(ITransacaoService service)
    {
        _service = service;
    }

    [HttpGet("Listar")]
    public ActionResult<RetornoApi> Listar([FromQuery] TransacaoFiltroDTO filtro, [FromQuery] int pagina = 1, [FromQuery] int tamanho = 50)
        => Ok(RetornoApi.Sucesso(_service.ListarPagina(filtro, pagina, tamanho, ObterAuth())));

    // Preenchimento automático do formulário.
    [HttpGet("Sugestoes")]
    public ActionResult<RetornoApi> Sugestoes()
        => Ok(RetornoApi.Sucesso(_service.Sugestoes(ObterAuth())));

    [HttpPost("Incluir")]
    public ActionResult<RetornoApi> Incluir([FromBody] TransacaoRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.Incluir(request, ObterAuth(), ObterIp()), "Lançamento registrado com sucesso."));

    [HttpPut("Alterar/{id:int}")]
    public ActionResult<RetornoApi> Alterar(int id, [FromBody] TransacaoRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.Alterar(id, request, ObterAuth(), ObterIp()), "Lançamento atualizado com sucesso."));

    // excluirPar (padrão): numa transferência remove também o lançamento da outra conta.
    [HttpDelete("Excluir/{id:int}")]
    public ActionResult<RetornoApi> Excluir(int id, [FromQuery] bool excluirPar = true)
    {
        _service.Excluir(id, excluirPar, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Lançamento excluído com sucesso."));
    }

    [HttpPost("Transferir")]
    public ActionResult<RetornoApi> Transferir([FromBody] TransferenciaRequestDTO request)
    {
        var transferenciaId = _service.Transferir(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(new { transferenciaId }, "Transferência registrada com sucesso."));
    }
}
