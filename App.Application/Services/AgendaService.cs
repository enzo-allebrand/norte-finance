using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Agenda de gastos: o extrato (sem transferências) visto por dia, mais as ocorrências futuras dos lançamentos
// fixos e as contas a pagar (previstas, nada é gravado) e a marca "Não tive gastos".
public class AgendaService : IAgendaService
{
    private readonly IRepositoryBase<DiaSemGasto> _diaSemGastoRepository;
    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<ContaPagar> _contaPagarRepository;
    private readonly ITransacaoService _transacaoService;
    private readonly ILancamentoFixoService _lancamentoFixoService;
    private readonly ILogService _logService;

    public AgendaService(
        IRepositoryBase<DiaSemGasto> diaSemGastoRepository,
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<ContaPagar> contaPagarRepository,
        ITransacaoService transacaoService,
        ILancamentoFixoService lancamentoFixoService,
        ILogService logService)
    {
        _diaSemGastoRepository = diaSemGastoRepository;
        _transacaoRepository = transacaoRepository;
        _contaPagarRepository = contaPagarRepository;
        _transacaoService = transacaoService;
        _lancamentoFixoService = lancamentoFixoService;
        _logService = logService;
    }

    public AgendaMesDTO Mes(int ano, int mes, AuthData auth)
    {
        if (ano is < 1900 or > 2100 || mes is < 1 or > 12)
        {
            throw new RegraNegocioException("Informe um mês válido.");
        }

        var hoje = LancamentoFixoService.Hoje();
        var inicio = new DateOnly(ano, mes, 1);
        var fim = inicio.AddMonths(1).AddDays(-1);

        var lancamentos = _transacaoService
            .Listar(new TransacaoFiltroDTO { DataInicio = inicio, DataFim = fim, SemTransferencias = true }, auth)
            .ToLookup(x => DateOnly.FromDateTime(x.DataTransacao));
        var previstos = Previstos(inicio, fim, auth);
        var aPagar = ContasPagar(inicio, fim, auth);
        var semGastos = DiasSemGastos(inicio, fim, auth).ToHashSet();

        var dias = new List<AgendaDiaDTO>();
        for (var data = inicio; data <= fim; data = data.AddDays(1))
        {
            var doDia = lancamentos[data].ToList();
            dias.Add(new AgendaDiaDTO
            {
                Data = data,
                TotalGastos = doDia.Where(x => x.Tipo == "D").Sum(x => x.Valor),
                TotalReceitas = doDia.Where(x => x.Tipo == "R").Sum(x => x.Valor),
                SemGastos = semGastos.Contains(data),
                PodeMarcarSemGastos = data <= hoje && !semGastos.Contains(data)
                                      && !doDia.Any(x => x.Tipo == "D" && x.LancamentoFixoId is null && x.Parcela is null or 1),
                Lancamentos = doDia,
                Previstos = previstos[data].Concat(aPagar[data]).ToList()
            });
        }

        return new AgendaMesDTO
        {
            Ano = ano,
            Mes = mes,
            Hoje = hoje,
            TotalGastos = dias.Sum(x => x.TotalGastos),
            TotalReceitas = dias.Sum(x => x.TotalReceitas),
            TotalPrevisto = dias.SelectMany(x => x.Previstos).Where(x => x.Tipo == "D").Sum(x => x.Valor),
            DiasSemGastos = semGastos.Count,
            Dias = dias
        };
    }

    public void MarcarSemGastos(DateOnly? data, AuthData auth, string? ip)
    {
        if (data is not { } dia || dia.Year < 1900)
        {
            throw new RegraNegocioException("Informe o dia sem gastos.");
        }

        if (dia > LancamentoFixoService.Hoje())
        {
            throw new RegraNegocioException("Só é possível marcar dias até hoje.");
        }

        if (DiasComDespesaDigitada(dia, dia, auth).Count > 0)
        {
            throw new RegraNegocioException("Este dia já tem gastos registrados.");
        }

        if (_diaSemGastoRepository.Query(x => x.UsuarioId == auth.IdUsuario && x.Data == dia).Any())
        {
            return;
        }

        _diaSemGastoRepository.Insert(new DiaSemGasto { Data = dia, UsuarioId = auth.IdUsuario, DataCriacao = DateTime.Now });
        _logService.InsereLog(auth, $"Marcou o dia {dia:dd/MM/yyyy} como sem gastos.", ip);
    }

    public void DesmarcarSemGastos(DateOnly data, AuthData auth, string? ip)
    {
        var marca = _diaSemGastoRepository.Query(x => x.UsuarioId == auth.IdUsuario && x.Data == data).FirstOrDefault();
        if (marca is null)
        {
            return;
        }

        _diaSemGastoRepository.Remove(marca);
        _logService.InsereLog(auth, $"Desmarcou o dia {data:dd/MM/yyyy} como sem gastos.", ip);
    }

    public List<DateOnly> DiasSemGastos(DateOnly? inicio, DateOnly? fim, AuthData auth)
    {
        var marcados = _diaSemGastoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario
                        && (inicio == null || x.Data >= inicio)
                        && (fim == null || x.Data <= fim))
            .Select(x => x.Data)
            .OrderBy(x => x)
            .ToList();
        if (marcados.Count == 0)
        {
            return marcados;
        }

        var comDespesa = DiasComDespesaDigitada(marcados[0], marcados[^1], auth);
        return marcados.Where(x => !comDespesa.Contains(x)).ToList();
    }

    // Despesa que o usuário registrou: nem transferência, nem gerada por lançamento fixo, nem parcela seguinte.
    private HashSet<DateOnly> DiasComDespesaDigitada(DateOnly inicio, DateOnly fim, AuthData auth)
    {
        var de = inicio.ToDateTime(TimeOnly.MinValue);
        var ateExclusivo = fim.AddDays(1).ToDateTime(TimeOnly.MinValue);

        return _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario
                        && x.Tipo == TipoTransacao.Despesa
                        && x.TransferenciaId == null
                        && x.LancamentoFixoId == null
                        && (x.Parcela == null || x.Parcela == 1)
                        && x.DataTransacao >= de
                        && x.DataTransacao < ateExclusivo)
            .Select(x => x.DataTransacao)
            .AsEnumerable()
            .Select(DateOnly.FromDateTime)
            .ToHashSet();
    }

    private ILookup<DateOnly, AgendaPrevistoDTO> ContasPagar(DateOnly inicio, DateOnly fim, AuthData auth)
        => _contaPagarRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && x.TransacaoId == null && x.Vencimento >= inicio && x.Vencimento <= fim)
            .Select(x => new { x.Id, x.Descricao, x.Valor, x.Vencimento, Categoria = x.Categoria!.Descricao })
            .ToLookup(x => x.Vencimento, x => new AgendaPrevistoDTO
            {
                ContaPagarId = x.Id,
                Descricao = x.Descricao,
                Valor = x.Valor,
                Tipo = "D",
                CategoriaDescricao = x.Categoria
            });

    private ILookup<DateOnly, AgendaPrevistoDTO> Previstos(DateOnly inicio, DateOnly fim, AuthData auth)
        => _lancamentoFixoService.Listar(auth)
            .SelectMany(x => LancamentoFixoService.OcorrenciasPrevistas(x, inicio, fim).Select(data => (Data: data, Fixo: x)))
            .ToLookup(x => x.Data, x => new AgendaPrevistoDTO
            {
                LancamentoFixoId = x.Fixo.Id,
                Descricao = x.Fixo.Descricao,
                Valor = x.Fixo.Valor,
                Tipo = x.Fixo.Tipo,
                ContaDescricao = x.Fixo.ContaDescricao,
                CategoriaDescricao = x.Fixo.CategoriaDescricao
            });
}
