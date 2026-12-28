using System.Globalization;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Quanto o usuário deve gastar em um mês, calculado na consulta (nada é gravado). O que é pago com cartão, inclusive
// fixo e conta a pagar, conta só pela fatura, no mês do vencimento dela: assim nada é somado duas vezes.
public class EstimativaService : IEstimativaService
{
    private const int MaximoMesesAFrente = 24;

    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<ContaPagar> _contaPagarRepository;
    private readonly ILancamentoFixoService _lancamentoFixoService;

    public EstimativaService(
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<ContaPagar> contaPagarRepository,
        ILancamentoFixoService lancamentoFixoService)
    {
        _transacaoRepository = transacaoRepository;
        _contaRepository = contaRepository;
        _contaPagarRepository = contaPagarRepository;
        _lancamentoFixoService = lancamentoFixoService;
    }

    public EstimativaDTO Obter(string? mes, AuthData auth)
        => Obter(mes, auth, LancamentoFixoService.Hoje());

    public EstimativaDTO Obter(string? mes, AuthData auth, DateOnly hoje)
    {
        var mesAtual = new DateOnly(hoje.Year, hoje.Month, 1);
        var inicio = mesAtual;
        if (!string.IsNullOrWhiteSpace(mes)
            && (!DateOnly.TryParseExact(mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out inicio)
                || inicio.Year < 1901))
        {
            throw new RegraNegocioException("Informe um mês válido.");
        }

        if (inicio > mesAtual.AddMonths(MaximoMesesAFrente))
        {
            throw new RegraNegocioException($"A estimativa vai até {MaximoMesesAFrente} meses à frente.");
        }

        var cartoes = _contaRepository.Query(x => x.UsuarioId == auth.IdUsuario && x.Tipo == TipoConta.Cartao).ToList();
        var idsCartoes = cartoes.Select(x => x.Id).ToList();
        var fixos = _lancamentoFixoService.Listar(auth)
            .Where(x => x.Tipo == TipoTransacao.Despesa.ParaCodigo())
            .ToList();

        var itensFixos = Fixos(inicio, fixos, idsCartoes, auth);
        var itensFaturas = cartoes.Select(x => Fatura(x, inicio, fixos, auth)).OfType<EstimativaItemDTO>().ToList();
        var itensContas = ContasPagar(inicio, inicio == mesAtual, idsCartoes, auth);

        return new EstimativaDTO
        {
            Mes = inicio.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            TotalFixos = itensFixos.Sum(x => x.Valor),
            TotalFaturas = itensFaturas.Sum(x => x.Valor),
            TotalContasPagar = itensContas.Sum(x => x.Valor),
            Total = itensFixos.Concat(itensFaturas).Concat(itensContas).Sum(x => x.Valor),
            Itens = itensFixos.Concat(itensFaturas).Concat(itensContas).OrderBy(x => x.Data).ThenBy(x => x.Descricao).ToList()
        };
    }

    // Os já lançados no mês e os que ainda vão cair.
    private List<EstimativaItemDTO> Fixos(DateOnly inicio, List<LancamentoFixoDTO> fixos, List<int> idsCartoes, AuthData auth)
    {
        var de = inicio.ToDateTime(TimeOnly.MinValue);
        var ate = inicio.AddMonths(1).ToDateTime(TimeOnly.MinValue);
        var lancados = _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && x.LancamentoFixoId != null && x.Tipo == TipoTransacao.Despesa
                        && !idsCartoes.Contains(x.ContaId) && x.DataTransacao >= de && x.DataTransacao < ate)
            .Select(x => new { x.Descricao, x.DataTransacao, x.Valor })
            .AsEnumerable()
            .Select(x => Item("fixo", x.Descricao, DateOnly.FromDateTime(x.DataTransacao), x.Valor));
        var previstos = fixos
            .Where(x => !idsCartoes.Contains(x.ContaId))
            .SelectMany(x => LancamentoFixoService.OcorrenciasPrevistas(x, inicio, inicio.AddMonths(1).AddDays(-1))
                .Select(data => Item("fixo", x.Descricao, data, x.Valor)));

        return lancados.Concat(previstos).ToList();
    }

    // Fatura que vence no mês, com as parcelas já lançadas e os fixos do cartão que ainda vão cair nela.
    private EstimativaItemDTO? Fatura(Conta cartao, DateOnly mes, List<LancamentoFixoDTO> fixos, AuthData auth)
    {
        var diaFechamento = cartao.DiaFechamento!.Value;
        var diaVencimento = cartao.DiaVencimento!.Value;
        var mesFatura = diaVencimento > diaFechamento ? mes : mes.AddMonths(-1);
        var inicio = FaturaService.NoDia(mesFatura.AddMonths(-1), diaFechamento);
        var fechamento = FaturaService.NoDia(mesFatura, diaFechamento);

        var de = inicio.ToDateTime(TimeOnly.MinValue);
        var ate = fechamento.ToDateTime(TimeOnly.MinValue);
        var compras = _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && x.ContaId == cartao.Id && x.TransferenciaId == null
                        && x.DataTransacao >= de && x.DataTransacao < ate)
            .Sum(x => x.Tipo == TipoTransacao.Despesa ? x.Valor : -x.Valor);
        var previstos = fixos
            .Where(x => x.ContaId == cartao.Id)
            .Sum(x => x.Valor * LancamentoFixoService.OcorrenciasPrevistas(x, inicio, fechamento.AddDays(-1)).Count());

        var total = compras + previstos;
        return total > 0
            ? Item("fatura", $"Fatura {cartao.Descricao}", FaturaService.Vencimento(mesFatura, diaFechamento, diaVencimento), total)
            : null;
    }

    // As cadastradas (paga entra pelo valor pago) e, nas mensais, a repetição dos próximos meses ainda não criada. No mês
    // atual entram também as vencidas em meses anteriores que ainda não foram pagas.
    private List<EstimativaItemDTO> ContasPagar(DateOnly inicio, bool incluirVencidas, List<int> idsCartoes, AuthData auth)
    {
        var fim = inicio.AddMonths(1).AddDays(-1);
        var contas = _contaPagarRepository
            .Query(x => x.UsuarioId == auth.IdUsuario
                        && ((x.Vencimento >= inicio && x.Vencimento <= fim) || (x.Mensal && !x.ProximaGerada && x.Vencimento < inicio)
                            || (incluirVencidas && x.TransacaoId == null && x.Vencimento < inicio)))
            .ToList();
        var idsPagamentos = contas.Where(x => x.TransacaoId != null).Select(x => x.TransacaoId!.Value).ToList();
        var pagamentos = _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && idsPagamentos.Contains(x.Id))
            .ToDictionary(x => x.Id);

        var itens = new List<EstimativaItemDTO>();
        foreach (var conta in contas)
        {
            var pagamento = conta.TransacaoId is { } id ? pagamentos.GetValueOrDefault(id) : null;
            if (conta.Vencimento < inicio)
            {
                if (incluirVencidas)
                {
                    itens.Add(Item("conta", conta.Descricao, conta.Vencimento, conta.Valor));
                }

                // Mensal atrasada: os meses entre o vencimento e o atual também estão em aberto.
                if (conta is { Mensal: true, ProximaGerada: false })
                {
                    var primeiro = incluirVencidas ? new DateOnly(conta.Vencimento.Year, conta.Vencimento.Month, 1).AddMonths(1) : inicio;
                    for (var mes = primeiro; mes <= inicio; mes = mes.AddMonths(1))
                    {
                        itens.Add(Item("conta", conta.Descricao, FaturaService.NoDia(mes, conta.DiaVencimento), conta.Valor));
                    }
                }
            }
            else if (pagamento is null || !idsCartoes.Contains(pagamento.ContaId))
            {
                itens.Add(Item("conta", conta.Descricao, conta.Vencimento, pagamento?.Valor ?? conta.Valor));
            }
        }
        return itens;
    }

    private static EstimativaItemDTO Item(string origem, string descricao, DateOnly data, decimal valor)
        => new() { Origem = origem, Descricao = descricao, Data = data, Valor = valor };
}
