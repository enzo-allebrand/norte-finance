using System.Globalization;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Números dos gráficos do painel. As somas são feitas no banco: a tela não recebe o extrato inteiro.
public class PainelService : IPainelService
{
    private const int QuantidadeMaioresGastos = 5;

    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;

    public PainelService(
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Categoria> categoriaRepository)
    {
        _transacaoRepository = transacaoRepository;
        _contaRepository = contaRepository;
        _categoriaRepository = categoriaRepository;
    }

    public PainelDTO Obter(int meses, AuthData auth)
        => Obter(meses, auth, LancamentoFixoService.Hoje());

    public PainelDTO Obter(int meses, AuthData auth, DateOnly hoje)
    {
        if (meses is < 1 or > 24)
        {
            throw new RegraNegocioException("Escolha um período de 1 a 24 meses.");
        }

        var mesAtual = new DateOnly(hoje.Year, hoje.Month, 1);
        var inicio = mesAtual.AddMonths(1 - meses);
        var de = inicio.ToDateTime(TimeOnly.MinValue);
        var ate = hoje.AddDays(1).ToDateTime(TimeOnly.MinValue);

        // Histórico inteiro por mês: o saldo do início do período depende de tudo que veio antes.
        var porMes = _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && x.DataTransacao < ate)
            .GroupBy(x => new { x.DataTransacao.Year, x.DataTransacao.Month, x.Tipo, Transferencia = x.TransferenciaId != null })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Tipo, g.Key.Transferencia, Total = g.Sum(x => x.Valor) })
            .AsEnumerable()
            .Select(x => new { Mes = new DateOnly(x.Year, x.Month, 1), x.Tipo, x.Transferencia, x.Total })
            .ToList();
        // O que é anterior a SaldoDesde já está no saldo inicial: descontado aqui, o saldo de hoje bate com o das contas e o
        // dos meses antigos é reconstruído de trás para frente.
        var saldoInicial = _contaRepository.Query(x => x.UsuarioId == auth.IdUsuario).Sum(x => x.SaldoInicial)
                           - _transacaoRepository
                               .Query(x => x.UsuarioId == auth.IdUsuario && x.DataTransacao < ate)
                               .Join(_contaRepository.Query(x => x.UsuarioId == auth.IdUsuario && x.SaldoDesde != null), x => x.ContaId, x => x.Id,
                                   (x, conta) => new { x.Tipo, x.Valor, x.DataTransacao, conta.SaldoDesde })
                               .Where(x => DateOnly.FromDateTime(x.DataTransacao) < x.SaldoDesde)
                               .Sum(x => x.Tipo == TipoTransacao.Receita ? x.Valor : -x.Valor);

        var linhas = Enumerable.Range(0, meses).Select(inicio.AddMonths).Select(mes =>
        {
            var doMes = porMes.Where(x => x.Mes == mes && !x.Transferencia).ToList();
            return new PainelMesDTO
            {
                Mes = mes.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                Receitas = doMes.Where(x => x.Tipo == TipoTransacao.Receita).Sum(x => x.Total),
                Despesas = doMes.Where(x => x.Tipo == TipoTransacao.Despesa).Sum(x => x.Total),
                Saldo = saldoInicial + porMes.Where(x => x.Mes <= mes)
                    .Sum(x => x.Tipo == TipoTransacao.Receita ? x.Total : -x.Total)
            };
        }).ToList();

        var receitas = linhas.Sum(x => x.Receitas);
        var despesas = linhas.Sum(x => x.Despesas);

        var despesasDoPeriodo = _transacaoRepository.Query(x => x.UsuarioId == auth.IdUsuario && x.Tipo == TipoTransacao.Despesa
            && x.TransferenciaId == null && x.DataTransacao >= de && x.DataTransacao < ate);
        var nomes = _categoriaRepository.Query(x => x.UsuarioId == auth.IdUsuario).ToDictionary(x => x.Id, x => x.Descricao);

        var diaAtual = GastoPorDia(mesAtual, hoje, auth);
        var mesAnterior = mesAtual.AddMonths(-1);
        var diaAnterior = GastoPorDia(mesAnterior, mesAtual.AddDays(-1), auth);

        return new PainelDTO
        {
            Inicio = inicio,
            Fim = hoje,
            TotalReceitas = receitas,
            TotalDespesas = despesas,
            PercentualPoupado = receitas > 0 ? decimal.Round((receitas - despesas) / receitas * 100, 1) : null,
            MediaDiaria = decimal.Round(despesas / (hoje.DayNumber - inicio.DayNumber + 1), 2),
            Meses = linhas,
            Categorias = despesasDoPeriodo
                .GroupBy(x => x.CategoriaId)
                .Select(g => new { g.Key, Total = g.Sum(x => x.Valor) })
                .AsEnumerable()
                .OrderByDescending(x => x.Total)
                .Select(x => new PainelCategoriaDTO
                {
                    CategoriaId = x.Key,
                    Categoria = nomes.GetValueOrDefault(x.Key, ""),
                    Total = x.Total,
                    Percentual = decimal.Round(x.Total / despesas * 100, 1)
                })
                .ToList(),
            MaioresGastos = TransacaoService.Projetar(despesasDoPeriodo
                .OrderByDescending(x => x.Valor).ThenByDescending(x => x.Id)
                .Take(QuantidadeMaioresGastos)),
            AcumuladoMesAtual = diaAtual,
            AcumuladoMesAnterior = diaAnterior
        };
    }

    private List<decimal> GastoPorDia(DateOnly inicio, DateOnly fim, AuthData auth)
    {
        var de = inicio.ToDateTime(TimeOnly.MinValue);
        var ate = fim.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var porDia = _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && x.Tipo == TipoTransacao.Despesa && x.TransferenciaId == null
                        && x.DataTransacao >= de && x.DataTransacao < ate)
            .GroupBy(x => x.DataTransacao.Day)
            .Select(g => new { g.Key, Total = g.Sum(x => x.Valor) })
            .ToDictionary(x => x.Key, x => x.Total);

        var acumulado = 0m;
        return Enumerable.Range(1, fim.Day).Select(dia => acumulado += porDia.GetValueOrDefault(dia)).ToList();
    }
}
