using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Lançamentos fixos (recorrentes). Cada ocorrência vira um lançamento comum no extrato, com LancamentoFixoId.
// UltimaOcorrencia = data até a qual as ocorrências já foram geradas: a rotina só olha dali para frente, então
// um lançamento gerado e depois excluído pelo usuário não é recriado.
public class LancamentoFixoService : ILancamentoFixoService
{
    public const string MensagemNaoEncontrado = "Lançamento fixo não encontrado.";
    private const int MesesRetroativosPermitidos = 12;

    private readonly IRepositoryBase<LancamentoFixo> _fixoRepository;
    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;
    private readonly ILogErroService _logErroService;

    public LancamentoFixoService(
        IRepositoryBase<LancamentoFixo> fixoRepository,
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        IUnitOfWork unitOfWork,
        ILogService logService,
        ILogErroService logErroService)
    {
        _fixoRepository = fixoRepository;
        _transacaoRepository = transacaoRepository;
        _contaRepository = contaRepository;
        _categoriaRepository = categoriaRepository;
        _unitOfWork = unitOfWork;
        _logService = logService;
        _logErroService = logErroService;
    }

    public static DateOnly Hoje()
        => DateOnly.FromDateTime(DateTime.Now);

    public List<LancamentoFixoDTO> Listar(AuthData auth)
    {
        var fixos = _fixoRepository.Query(x => x.UsuarioId == auth.IdUsuario).OrderBy(x => x.Id).ToList();
        var contas = _contaRepository.Query(x => x.UsuarioId == auth.IdUsuario).ToDictionary(x => x.Id, x => x.Descricao);
        var categorias = _categoriaRepository.Query(x => x.UsuarioId == auth.IdUsuario).ToDictionary(x => x.Id, x => x.Descricao);

        return fixos
            .Select(x => Mapear(x, contas.GetValueOrDefault(x.ContaId, ""), categorias.GetValueOrDefault(x.CategoriaId, "")))
            .OrderBy(x => x.Ativo ? 0 : 1)
            .ThenBy(x => x.ProximaOcorrencia ?? DateOnly.MaxValue)
            .ToList();
    }

    public LancamentoFixoDTO Incluir(LancamentoFixoRequestDTO request, AuthData auth, string? ip)
    {
        var hoje = Hoje();
        var dados = Validar(request, auth, hoje, dataInicioAtual: null);

        var fixo = new LancamentoFixo
        {
            UsuarioId = auth.IdUsuario,
            Ativo = true,
            DataCriacao = DateTime.Now
        };
        Aplicar(fixo, dados);

        // Cadastro e ocorrências já vencidas juntos: se a geração falhar, o fixo não fica salvo pela metade
        // (o usuário tentaria de novo e teria dois fixos iguais).
        var gerados = _unitOfWork.ExecuteInTransaction(() =>
        {
            _fixoRepository.Insert(fixo);
            return GerarDoFixo(fixo, hoje);
        });

        _logService.InsereLog(auth,
            $"Cadastrou o lançamento fixo {fixo.Id} ({fixo.Descricao}, {Recorrencia.Descrever(fixo.Regra, fixo.Dia).ToLowerInvariant()}). Lançamentos gerados na hora: {gerados}.",
            ip, depois: JsonLog.Serializar(Resumo(fixo)));
        return Mapear(fixo, dados.Conta.Descricao, dados.Categoria.Descricao);
    }

    public LancamentoFixoDTO Alterar(int id, LancamentoFixoRequestDTO request, AuthData auth, string? ip)
    {
        var fixo = BuscarDoUsuario(id, auth);
        var antes = JsonLog.Serializar(Resumo(fixo));
        var hoje = Hoje();
        var dados = Validar(request, auth, hoje, fixo.DataInicio);

        Aplicar(fixo, dados);
        SalvarEGerar(fixo, hoje);

        _logService.InsereLog(auth, $"Alterou o lançamento fixo {fixo.Id} ({fixo.Descricao}).", ip,
            antes: antes, depois: JsonLog.Serializar(Resumo(fixo)));
        return Mapear(fixo, dados.Conta.Descricao, dados.Categoria.Descricao);
    }

    public LancamentoFixoDTO AlterarStatus(int id, bool ativo, AuthData auth, string? ip)
    {
        var fixo = BuscarDoUsuario(id, auth);
        var hoje = Hoje();

        if (ativo && !fixo.Ativo)
        {
            // Reativar não lança o que ficou para trás enquanto estava pausado: segue a partir de hoje.
            var ontem = hoje.AddDays(-1);
            if (fixo.UltimaOcorrencia is null || fixo.UltimaOcorrencia < ontem)
            {
                fixo.UltimaOcorrencia = fixo.DataInicio > ontem ? null : ontem;
            }
        }

        fixo.Ativo = ativo;
        SalvarEGerar(fixo, hoje);

        _logService.InsereLog(auth, $"{(ativo ? "Reativou" : "Pausou")} o lançamento fixo {fixo.Id} ({fixo.Descricao}).", ip);

        var conta = _contaRepository.Query(x => x.Id == fixo.ContaId).Select(x => x.Descricao).FirstOrDefault() ?? "";
        var categoria = _categoriaRepository.Query(x => x.Id == fixo.CategoriaId).Select(x => x.Descricao).FirstOrDefault() ?? "";
        return Mapear(fixo, conta, categoria);
    }

    public void Excluir(int id, AuthData auth, string? ip)
    {
        var fixo = BuscarDoUsuario(id, auth);

        _fixoRepository.Remove(fixo);

        _logService.InsereLog(auth, $"Excluiu o lançamento fixo {fixo.Id} ({fixo.Descricao}). Os lançamentos já gerados foram mantidos.", ip,
            antes: JsonLog.Serializar(Resumo(fixo)));
    }

    public SimulacaoRecorrenciaDTO Simular(int regra, int dia, DateOnly? dataInicio, int quantidade)
    {
        var regraEnum = (RegraRecorrencia)regra;
        Recorrencia.Validar(regraEnum, dia);
        var de = dataInicio ?? Hoje();

        return new SimulacaoRecorrenciaDTO
        {
            RegraDescricao = Recorrencia.Descrever(regraEnum, dia),
            ProximasDatas = Recorrencia.Ocorrencias(regraEnum, dia, de, de.AddYears(2)).Take(Math.Clamp(quantidade, 1, 12)).ToList()
        };
    }

    public int GerarPendentes(DateOnly hoje)
    {
        // Só os que podem ter ocorrência pendente: já processados até hoje ou encerrados ficam de fora.
        var pendentes = _fixoRepository
            .Query(x => x.Ativo
                        && x.DataInicio <= hoje
                        && (x.UltimaOcorrencia == null
                            || (x.UltimaOcorrencia < hoje && (x.DataFim == null || x.UltimaOcorrencia < x.DataFim))))
            .OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.UsuarioId })
            .ToList();

        var total = 0;
        foreach (var pendente in pendentes)
        {
            try
            {
                // Relido um a um (e não da lista acima): o usuário pode ter alterado, pausado ou excluído o fixo
                // enquanto a rotina passava pelos anteriores. A Versao (xmin) cobre o intervalo que sobra.
                var fixo = _fixoRepository.Query(x => x.Id == pendente.Id && x.Ativo).FirstOrDefault();
                if (fixo is not null)
                {
                    total += GerarDoFixo(fixo, hoje);
                }
            }
            catch (Exception ex)
            {
                _logErroService.RegistrarInterno(ex, new AuthData(pendente.UsuarioId, TipoUsuario.Usuario));
            }
        }
        return total;
    }

    // Alteração do usuário + ocorrências vencidas (se ativo) na mesma transação.
    private void SalvarEGerar(LancamentoFixo fixo, DateOnly hoje)
    {
        _unitOfWork.ExecuteInTransaction(() =>
        {
            _fixoRepository.Update(fixo);
            if (fixo.Ativo)
            {
                GerarDoFixo(fixo, hoje);
            }
        });
    }

    // Gera as ocorrências entre a última processada e hoje (ou a data final) e avança UltimaOcorrencia,
    // tudo na mesma transação. Devolve quantos lançamentos criou.
    private int GerarDoFixo(LancamentoFixo fixo, DateOnly hoje)
    {
        var inicio = fixo.UltimaOcorrencia?.AddDays(1) ?? fixo.DataInicio;
        if (inicio < fixo.DataInicio)
        {
            inicio = fixo.DataInicio;
        }

        var fim = fixo.DataFim is { } dataFim && dataFim < hoje ? dataFim : hoje;
        if (fim < inicio)
        {
            return 0;
        }

        var agora = DateTime.Now;
        var lancamentos = Recorrencia.Ocorrencias(fixo.Regra, fixo.Dia, inicio, fim)
            .Select(data => new Transacao
            {
                Descricao = fixo.Descricao,
                Valor = fixo.Valor,
                Tipo = fixo.Tipo,
                DataTransacao = data.ToDateTime(TimeOnly.MinValue),
                ContaId = fixo.ContaId,
                CategoriaId = fixo.CategoriaId,
                UsuarioId = fixo.UsuarioId,
                LancamentoFixoId = fixo.Id,
                DataCriacao = agora
            })
            .ToList();

        _unitOfWork.ExecuteInTransaction(() =>
        {
            if (lancamentos.Count > 0)
            {
                _transacaoRepository.InsertRange(lancamentos);
            }

            fixo.UltimaOcorrencia = fim;
            _fixoRepository.Update(fixo);
        });

        if (lancamentos.Count > 0)
        {
            _logService.InsereLog(new AuthData(fixo.UsuarioId, TipoUsuario.Usuario),
                $"Lançamento fixo {fixo.Id} ({fixo.Descricao}) gerou {lancamentos.Count} lançamento(s): {string.Join(", ", lancamentos.Select(x => x.DataTransacao.ToString("dd/MM/yyyy")))}.",
                null);
        }

        return lancamentos.Count;
    }

    private record DadosFixo(string Descricao, decimal Valor, TipoTransacao Tipo, Conta Conta, Categoria Categoria,
        RegraRecorrencia Regra, int Dia, DateOnly DataInicio, DateOnly? DataFim);

    private DadosFixo Validar(LancamentoFixoRequestDTO request, AuthData auth, DateOnly hoje, DateOnly? dataInicioAtual)
    {
        var descricao = request.Descricao?.Trim() ?? string.Empty;
        if (descricao.Length == 0)
        {
            throw new RegraNegocioException("Informe a descrição do lançamento fixo.");
        }

        if (descricao.Length > 500)
        {
            throw new RegraNegocioException("A descrição deve ter no máximo 500 caracteres.");
        }

        var valor = TransacaoService.ValidarValor(request.Valor);
        var tipo = CodigoTipo.ParaTipoTransacao(request.Tipo)
                   ?? throw new RegraNegocioException("Tipo de lançamento inválido. Use Receita ou Despesa.");

        if (!request.ContaId.HasValue || !request.CategoriaId.HasValue)
        {
            throw new RegraNegocioException("Selecione a conta e a categoria do lançamento fixo.");
        }

        var conta = _contaRepository.Query(x => x.Id == request.ContaId.Value && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
                    ?? throw new RegraNegocioException(ContaService.MensagemNaoEncontrada);
        ContaService.RecusarCofrinho(conta);
        var categoria = _categoriaRepository.Query(x => x.Id == request.CategoriaId.Value && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
                        ?? throw new RegraNegocioException(CategoriaService.MensagemNaoEncontrada);

        if (!categoria.Tipo.Aceita(tipo))
        {
            throw new RegraNegocioException("A categoria selecionada não é compatível com o tipo do lançamento.");
        }

        if (request.Regra is null || !Enum.IsDefined(typeof(RegraRecorrencia), request.Regra.Value))
        {
            throw new RegraNegocioException("Escolha quando o lançamento se repete.");
        }

        var regra = (RegraRecorrencia)request.Regra.Value;
        var dia = regra == RegraRecorrencia.UltimoDiaUtil ? 0 : request.Dia ?? -1;
        Recorrencia.Validar(regra, dia);

        var dataInicio = request.DataInicio ?? dataInicioAtual ?? hoje;
        // Data de início no passado lança as ocorrências desde então: limite para não gerar anos de lançamentos.
        if (dataInicio != dataInicioAtual && dataInicio < hoje.AddMonths(-MesesRetroativosPermitidos))
        {
            throw new RegraNegocioException($"A data de início pode ser no máximo {MesesRetroativosPermitidos} meses atrás.");
        }

        if (request.DataFim.HasValue && request.DataFim.Value < dataInicio)
        {
            throw new RegraNegocioException("A data final deve ser igual ou posterior à data de início.");
        }

        return new DadosFixo(descricao, valor, tipo, conta, categoria, regra, dia, dataInicio, request.DataFim);
    }

    private static void Aplicar(LancamentoFixo fixo, DadosFixo dados)
    {
        fixo.Descricao = dados.Descricao;
        fixo.Valor = dados.Valor;
        fixo.Tipo = dados.Tipo;
        fixo.ContaId = dados.Conta.Id;
        fixo.CategoriaId = dados.Categoria.Id;
        fixo.Regra = dados.Regra;
        fixo.Dia = dados.Dia;
        fixo.DataInicio = dados.DataInicio;
        fixo.DataFim = dados.DataFim;
    }

    private LancamentoFixo BuscarDoUsuario(int id, AuthData auth)
        => _fixoRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
           ?? throw new RegraNegocioException(MensagemNaoEncontrado);

    // ProximaOcorrencia (null = pausado ou encerrado) é a primeira data que a rotina ainda não gerou: dali para
    // frente é previsão; antes dela o lançamento já existe ou foi excluído pelo usuário.
    public static IEnumerable<DateOnly> OcorrenciasPrevistas(LancamentoFixoDTO fixo, DateOnly inicio, DateOnly fim)
    {
        if (fixo.ProximaOcorrencia is not { } proxima)
        {
            return [];
        }

        var de = proxima > inicio ? proxima : inicio;
        var ate = fixo.DataFim is { } dataFim && dataFim < fim ? dataFim : fim;
        return Recorrencia.Ocorrencias((RegraRecorrencia)fixo.Regra, fixo.Dia, de, ate);
    }

    public static LancamentoFixoDTO Mapear(LancamentoFixo x, string conta, string categoria)
    {
        var proximaDe = x.UltimaOcorrencia?.AddDays(1) ?? x.DataInicio;
        if (proximaDe < x.DataInicio)
        {
            proximaDe = x.DataInicio;
        }

        return new LancamentoFixoDTO
        {
            Id = x.Id,
            Descricao = x.Descricao,
            Valor = x.Valor,
            Tipo = x.Tipo.ParaCodigo(),
            ContaId = x.ContaId,
            ContaDescricao = conta,
            CategoriaId = x.CategoriaId,
            CategoriaDescricao = categoria,
            Regra = (int)x.Regra,
            Dia = x.Dia,
            RegraDescricao = Recorrencia.Descrever(x.Regra, x.Dia),
            DataInicio = x.DataInicio,
            DataFim = x.DataFim,
            UltimaOcorrencia = x.UltimaOcorrencia,
            ProximaOcorrencia = x.Ativo ? Recorrencia.Proxima(x.Regra, x.Dia, proximaDe, x.DataFim) : null,
            Ativo = x.Ativo
        };
    }

    private static object Resumo(LancamentoFixo x)
        => new
        {
            x.Id,
            x.Descricao,
            x.Valor,
            Tipo = x.Tipo.ParaCodigo(),
            x.ContaId,
            x.CategoriaId,
            Regra = x.Regra.ToString(),
            x.Dia,
            x.DataInicio,
            x.DataFim,
            x.Ativo
        };
}
