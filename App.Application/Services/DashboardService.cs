using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;

namespace App.Application.Services;

// Resumo da tela inicial: saldo geral, entradas/saídas, saldo por conta e últimas movimentações.
public class DashboardService : IDashboardService
{
    public const int QuantidadeUltimas = 8;

    private readonly IContaService _contaService;
    private readonly ITransacaoService _transacaoService;

    public DashboardService(IContaService contaService, ITransacaoService transacaoService)
    {
        _contaService = contaService;
        _transacaoService = transacaoService;
    }

    public DashboardResumoDTO Resumo(AuthData auth)
    {
        // Uma consulta de agregados para os saldos das contas e para os totais.
        var agregados = _transacaoService.AgregarSaldos(auth.IdUsuario);
        var contas = _contaService.Listar(auth, agregados);

        // Transferência entre contas não é entrada nem saída de dinheiro: fica fora dos totais.
        var semTransferencias = agregados.Where(x => !x.Transferencia).ToList();

        return new DashboardResumoDTO
        {
            SaldoGeral = contas.Sum(x => x.SaldoAtual),
            TotalReceitas = semTransferencias.Where(x => x.Tipo == TipoTransacao.Receita).Sum(x => x.Total),
            TotalDespesas = semTransferencias.Where(x => x.Tipo == TipoTransacao.Despesa).Sum(x => x.Total),
            Contas = contas,
            UltimasTransacoes = _transacaoService.ListarUltimas(auth, QuantidadeUltimas)
        };
    }
}
