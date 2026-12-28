using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Relatório do extrato: mesmos filtros e regras do Transacao/Listar (ITransacaoService), mais os totais
// agrupados por categoria, por mês e por dia. A tela imprime/salva em PDF pelo navegador e exporta CSV.
public class RelatorioService : IRelatorioService
{
    private readonly ITransacaoService _transacaoService;
    private readonly IAgendaService _agendaService;
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly ILogService _logService;

    public RelatorioService(
        ITransacaoService transacaoService,
        IAgendaService agendaService,
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        ILogService logService)
    {
        _transacaoService = transacaoService;
        _agendaService = agendaService;
        _contaRepository = contaRepository;
        _categoriaRepository = categoriaRepository;
        _logService = logService;
    }

    public RelatorioExtratoDTO Extrato(TransacaoFiltroDTO filtro, AuthData auth, string? ip)
    {
        var lancamentos = _transacaoService.Listar(filtro, auth);

        var receitas = lancamentos.Where(x => x.Tipo == "R").Sum(x => x.Valor);
        var despesas = lancamentos.Where(x => x.Tipo == "D").Sum(x => x.Valor);

        // "Sem gastos" vale para o dia inteiro: num recorte por conta ou categoria a informação enganaria.
        var diaInteiro = filtro.ContaId is null && filtro.CategoriaId is null
                         && string.IsNullOrWhiteSpace(filtro.Tipo) && string.IsNullOrWhiteSpace(filtro.Busca);
        var semGastos = diaInteiro ? _agendaService.DiasSemGastos(filtro.DataInicio, filtro.DataFim, auth) : [];

        var relatorio = new RelatorioExtratoDTO
        {
            GeradoEm = DateTime.Now,
            Conta = filtro.ContaId.HasValue
                ? _contaRepository.Query(x => x.Id == filtro.ContaId.Value && x.UsuarioId == auth.IdUsuario).Select(x => x.Descricao).FirstOrDefault()
                : null,
            Categoria = filtro.CategoriaId.HasValue
                ? _categoriaRepository.Query(x => x.Id == filtro.CategoriaId.Value && x.UsuarioId == auth.IdUsuario).Select(x => x.Descricao).FirstOrDefault()
                : null,
            Tipo = filtro.Tipo?.Trim().ToUpperInvariant() switch
            {
                "R" => "Entradas",
                "D" => "Saídas",
                _ => null
            },
            DataInicio = filtro.DataInicio,
            DataFim = filtro.DataFim,
            Busca = string.IsNullOrWhiteSpace(filtro.Busca) ? null : filtro.Busca.Trim(),
            SemTransferencias = filtro.SemTransferencias,
            Quantidade = lancamentos.Count,
            TotalReceitas = receitas,
            TotalDespesas = despesas,
            Saldo = receitas - despesas,
            PorCategoria = lancamentos
                .GroupBy(x => new { x.CategoriaDescricao, x.Tipo })
                .Select(g => new RelatorioCategoriaDTO
                {
                    Categoria = g.Key.CategoriaDescricao,
                    Tipo = g.Key.Tipo,
                    Total = g.Sum(x => x.Valor),
                    Quantidade = g.Count(),
                    Percentual = Percentual(g.Sum(x => x.Valor), g.Key.Tipo == "R" ? receitas : despesas)
                })
                .OrderBy(x => x.Tipo == "D" ? 0 : 1)
                .ThenByDescending(x => x.Total)
                .ToList(),
            PorMes = lancamentos
                .GroupBy(x => x.DataTransacao.ToString("yyyy-MM"))
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    var r = g.Where(x => x.Tipo == "R").Sum(x => x.Valor);
                    var d = g.Where(x => x.Tipo == "D").Sum(x => x.Valor);
                    return new RelatorioMesDTO { Mes = g.Key, Receitas = r, Despesas = d, Saldo = r - d };
                })
                .ToList(),
            PorDia = PorDia(lancamentos, semGastos),
            DiasSemGastos = semGastos.Count,
            Lancamentos = lancamentos
        };

        _logService.InsereLog(auth, $"Gerou o relatório do extrato ({DescreverFiltro(relatorio)}; {relatorio.Quantidade} lançamento(s)).", ip);
        return relatorio;
    }

    private static List<RelatorioDiaDTO> PorDia(List<TransacaoDTO> lancamentos, List<DateOnly> semGastos)
    {
        var porData = lancamentos.ToLookup(x => DateOnly.FromDateTime(x.DataTransacao));
        var marcados = semGastos.ToHashSet();

        return porData.Select(x => x.Key).Union(marcados).Order()
            .Select(data =>
            {
                var receitas = porData[data].Where(x => x.Tipo == "R").Sum(x => x.Valor);
                var despesas = porData[data].Where(x => x.Tipo == "D").Sum(x => x.Valor);
                return new RelatorioDiaDTO
                {
                    Data = data,
                    Receitas = receitas,
                    Despesas = despesas,
                    Saldo = receitas - despesas,
                    SemGastos = marcados.Contains(data)
                };
            })
            .ToList();
    }

    private static decimal Percentual(decimal parte, decimal total)
        => total == 0 ? 0 : decimal.Round(parte / total * 100, 1);

    private static string DescreverFiltro(RelatorioExtratoDTO r)
    {
        var partes = new List<string>
        {
            r.DataInicio.HasValue || r.DataFim.HasValue
                ? $"período {r.DataInicio?.ToString("dd/MM/yyyy") ?? "início"} a {r.DataFim?.ToString("dd/MM/yyyy") ?? "hoje"}"
                : "todo o período"
        };
        if (r.Conta is not null) partes.Add($"conta {r.Conta}");
        if (r.Categoria is not null) partes.Add($"categoria {r.Categoria}");
        if (r.Tipo is not null) partes.Add(r.Tipo.ToLowerInvariant());
        if (r.Busca is not null) partes.Add($"busca \"{r.Busca}\"");
        if (r.SemTransferencias) partes.Add("sem transferências");
        return string.Join(", ", partes);
    }
}
