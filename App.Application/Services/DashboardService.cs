using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;

namespace App.Application.Services;

// Resumo da tela inicial: saldo geral, entradas/saídas, saldo por conta e últimas movimentações.
public class DashboardService : IDashboardService
{
    public const int QuantidadeUltimas = 8;
    private const int DiasContasPagar = 7;

    private readonly IContaService _contaService;
    private readonly ITransacaoService _transacaoService;
    private readonly IContaPagarService _contaPagarService;
    private readonly IOrcamentoService _orcamentoService;

    public DashboardService(IContaService contaService, ITransacaoService transacaoService,
        IContaPagarService contaPagarService, IOrcamentoService orcamentoService)
    {
        _contaService = contaService;
        _transacaoService = transacaoService;
        _contaPagarService = contaPagarService;
        _orcamentoService = orcamentoService;
    }

    public DashboardResumoDTO Resumo(AuthData auth)
    {
        // Uma consulta de agregados para os saldos das contas e para os totais.
        var agregados = _transacaoService.AgregarSaldos(auth.IdUsuario);
        var contas = _contaService.Listar(auth, agregados);

        // Transferência não é entrada nem saída de dinheiro, e parcela futura ainda não aconteceu: fora dos totais.
        var realizados = agregados.Where(x => x is { Transferencia: false, Futuro: false }).ToList();

        return new DashboardResumoDTO
        {
            SaldoGeral = contas.Where(x => !x.Cartao).Sum(x => x.SaldoAtual),
            TotalCartoes = contas.Where(x => x.Cartao).Sum(x => -x.SaldoAtual),
            TotalReceitas = realizados.Where(x => x.Tipo == TipoTransacao.Receita).Sum(x => x.Total),
            TotalDespesas = realizados.Where(x => x.Tipo == TipoTransacao.Despesa).Sum(x => x.Total),
            ContasPagar = _contaPagarService.ListarProximas(DiasContasPagar, auth),
            OrcamentosEmAlerta = _orcamentoService.Listar(auth).Where(x => x.Percentual >= OrcamentoService.PercentualAlerta).ToList(),
            Contas = contas,
            UltimasTransacoes = _transacaoService.ListarUltimas(auth, QuantidadeUltimas)
        };
    }
}
