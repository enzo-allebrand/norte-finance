using App.Common;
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
    private readonly ILancamentoExclusaoService _exclusaoService;

    public TransacaoController(ITransacaoService service, ILancamentoExclusaoService exclusaoService)
    {
        _service = service;
        _exclusaoService = exclusaoService;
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
    {
        var lancamento = _service.Incluir(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(lancamento, "Lançamento registrado com sucesso." + AvisoTroco(lancamento)));
    }

    [HttpPut("Alterar/{id:int}")]
    public ActionResult<RetornoApi> Alterar(int id, [FromBody] TransacaoRequestDTO request)
    {
        var lancamento = _service.Alterar(id, request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(lancamento, "Lançamento atualizado com sucesso." + AvisoTroco(lancamento)));
    }

    private static string AvisoTroco(TransacaoDTO lancamento)
        => lancamento.Troco is { } troco ? $" Troco de {Valores.FormatarReais(troco)} guardado no cofrinho." : "";

    // excluirPar (padrão): numa transferência remove também o lançamento da outra conta.
    [HttpDelete("Excluir/{id:int}")]
    public ActionResult<RetornoApi> Excluir(int id, [FromQuery] bool excluirPar = true)
    {
        var desfazerId = _exclusaoService.Excluir(id, excluirPar, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(new { desfazerId }, "Lançamento excluído com sucesso."));
    }

    // desfazerId: devolvido por Excluir. Vale para a última exclusão, por alguns minutos.
    [HttpPost("DesfazerExclusao/{desfazerId:guid}")]
    public ActionResult<RetornoApi> DesfazerExclusao(Guid desfazerId)
    {
        _exclusaoService.Desfazer(desfazerId, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Exclusão desfeita."));
    }

    [HttpPost("Transferir")]
    public ActionResult<RetornoApi> Transferir([FromBody] TransferenciaRequestDTO request)
    {
        var transferenciaId = _service.Transferir(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(new { transferenciaId }, "Transferência registrada com sucesso."));
    }

    [HttpGet("Transferencia/{transferenciaId:guid}")]
    public ActionResult<RetornoApi> Transferencia(Guid transferenciaId)
        => Ok(RetornoApi.Sucesso(_service.ObterTransferencia(transferenciaId, ObterAuth())));

    [HttpPut("AlterarTransferencia/{transferenciaId:guid}")]
    public ActionResult<RetornoApi> AlterarTransferencia(Guid transferenciaId, [FromBody] TransferenciaRequestDTO request)
    {
        _service.AlterarTransferencia(transferenciaId, request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Transferência atualizada com sucesso."));
    }
}
