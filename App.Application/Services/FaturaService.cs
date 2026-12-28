using System.Globalization;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Faturas dos cartões, calculadas a partir dos lançamentos (nada é gravado). A compra entra na fatura que fecha
// depois dela; a do próprio dia do fechamento já vai para a seguinte. Pagamentos (transferências para o cartão)
// quitam da fatura mais antiga para a mais nova.
public class FaturaService : IFaturaService
{
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly ITransacaoService _transacaoService;

    public FaturaService(
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Transacao> transacaoRepository,
        ITransacaoService transacaoService)
    {
        _contaRepository = contaRepository;
        _transacaoRepository = transacaoRepository;
        _transacaoService = transacaoService;
    }

    public FaturaDTO Obter(int contaId, string? mes, AuthData auth)
        => Obter(contaId, mes, auth, LancamentoFixoService.Hoje());

    public FaturaDTO Obter(int contaId, string? mes, AuthData auth, DateOnly hoje)
    {
        var cartao = BuscarCartao(contaId, auth);
        var diaFechamento = cartao.DiaFechamento!.Value;

        var movimentos = _transacaoRepository
            .Query(x => x.ContaId == contaId && x.UsuarioId == auth.IdUsuario)
            .Select(x => new { x.DataTransacao, x.Tipo, x.Valor, Transferencia = x.TransferenciaId != null })
            .ToList();
        var pagamentos = movimentos.Where(x => x.Transferencia)
            .Sum(x => x.Tipo == TipoTransacao.Receita ? x.Valor : -x.Valor);
        var totais = movimentos.Where(x => !x.Transferencia)
            .GroupBy(x => MesDaFatura(DateOnly.FromDateTime(x.DataTransacao), diaFechamento))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Tipo == TipoTransacao.Despesa ? x.Valor : -x.Valor));

        (decimal Total, decimal Pago) Situar(DateOnly referencia)
        {
            var total = totais.GetValueOrDefault(referencia);
            var anteriores = totais.Where(x => x.Key < referencia).Sum(x => x.Value);
            return (total, Math.Clamp(pagamentos - anteriores, 0m, Math.Max(total, 0m)));
        }

        var atual = MesDaFatura(hoje, diaFechamento);
        DateOnly escolhido;
        if (string.IsNullOrWhiteSpace(mes))
        {
            // A mais antiga fechada e não paga; sem nenhuma, a aberta.
            escolhido = totais.Keys.Where(x => x < atual).Order()
                .Where(x => Situar(x) is var s && s.Total > s.Pago)
                .DefaultIfEmpty(atual)
                .First();
        }
        else if (!DateOnly.TryParseExact(mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out escolhido)
                 || escolhido.Year is < 1901 or > 2099)
        {
            throw new RegraNegocioException("Informe um mês válido.");
        }

        var (totalFatura, pago) = Situar(escolhido);
        var inicio = NoDia(escolhido.AddMonths(-1), diaFechamento);
        var fechamento = NoDia(escolhido, diaFechamento);
        var saldo = movimentos.Sum(x => x.Tipo == TipoTransacao.Receita ? x.Valor : -x.Valor);

        return new FaturaDTO
        {
            ContaId = cartao.Id,
            ContaDescricao = cartao.Descricao,
            Mes = escolhido.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            Fechamento = fechamento,
            Vencimento = Vencimento(escolhido, diaFechamento, cartao.DiaVencimento!.Value),
            Total = totalFatura,
            Pago = pago,
            Restante = totalFatura - pago,
            Situacao = escolhido > atual ? "futura"
                : escolhido == atual ? "aberta"
                : totalFatura > pago ? "fechada"
                : "paga",
            Limite = cartao.Limite,
            LimiteDisponivel = cartao.Limite + saldo,
            Lancamentos = _transacaoService.Listar(new TransacaoFiltroDTO
            {
                ContaId = contaId,
                DataInicio = inicio,
                DataFim = fechamento.AddDays(-1),
                SemTransferencias = true
            }, auth)
        };
    }

    public void Pagar(PagarFaturaRequestDTO request, AuthData auth, string? ip)
    {
        var cartao = BuscarCartao(request.ContaId ?? 0, auth);

        _transacaoService.Transferir(new TransferenciaRequestDTO
        {
            ContaOrigemId = request.ContaOrigemId,
            ContaDestinoId = cartao.Id,
            Valor = request.Valor,
            Descricao = "Pagamento de fatura",
            DataTransacao = request.Data?.ToDateTime(TimeOnly.FromDateTime(DateTime.Now))
        }, auth, ip);
    }

    // Primeiro dia do mês em que fecha a fatura da compra.
    public static DateOnly MesDaFatura(DateOnly compra, int diaFechamento)
    {
        var mes = new DateOnly(compra.Year, compra.Month, 1);
        return compra >= NoDia(mes, diaFechamento) ? mes.AddMonths(1) : mes;
    }

    public static DateOnly Vencimento(DateOnly mes, int diaFechamento, int diaVencimento)
        => NoDia(diaVencimento > diaFechamento ? mes : mes.AddMonths(1), diaVencimento);

    // Dia 31 em mês curto = último dia.
    public static DateOnly NoDia(DateOnly mes, int dia)
        => new(mes.Year, mes.Month, Math.Min(dia, DateTime.DaysInMonth(mes.Year, mes.Month)));

    private Conta BuscarCartao(int id, AuthData auth)
        => _contaRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario && x.Tipo == TipoConta.Cartao).FirstOrDefault()
           ?? throw new RegraNegocioException("Cartão não encontrado.");
}
