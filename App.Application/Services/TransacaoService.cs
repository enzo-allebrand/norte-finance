using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Lançamentos e transferências. Gravação síncrona (o sistema anterior enfileirava no Kafka):
// a resposta da API já reflete o lançamento salvo.
public class TransacaoService : ITransacaoService
{
    public const string MensagemNaoEncontrada = "Lançamento não encontrado.";
    public const string DescricaoTransferenciaPadrao = "Transferência entre contas";

    private const int TamanhoDescricao = 500;
    private const int TamanhoDescricaoTransferencia = 340;
    private const int TamanhoBusca = 100;
    private const int MaximoParcelas = 48;
    private const int MaximoPorPagina = 500;
    private const int LancamentosParaSugestao = 1000;
    private const int MaximoSugestoes = 300;

    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;

    public TransacaoService(
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        IUnitOfWork unitOfWork,
        ILogService logService)
    {
        _transacaoRepository = transacaoRepository;
        _contaRepository = contaRepository;
        _categoriaRepository = categoriaRepository;
        _unitOfWork = unitOfWork;
        _logService = logService;
    }

    public List<TransacaoDTO> Listar(TransacaoFiltroDTO filtro, AuthData auth)
        => Projetar(Ordenar(Filtrar(filtro, auth)));

    public ExtratoPaginaDTO ListarPagina(TransacaoFiltroDTO filtro, int pagina, int tamanho, AuthData auth)
    {
        pagina = Math.Clamp(pagina, 1, 1_000_000);
        tamanho = Math.Clamp(tamanho, 1, MaximoPorPagina);

        var query = Filtrar(filtro, auth);
        var totais = query
            .GroupBy(x => x.Tipo)
            .Select(g => new { g.Key, Quantidade = g.Count(), Total = g.Sum(x => x.Valor) })
            .ToList();

        return new ExtratoPaginaDTO
        {
            Itens = Projetar(Ordenar(query).Skip((pagina - 1) * tamanho).Take(tamanho)),
            Quantidade = totais.Sum(x => x.Quantidade),
            TotalReceitas = totais.Where(x => x.Key == TipoTransacao.Receita).Sum(x => x.Total),
            TotalDespesas = totais.Where(x => x.Key == TipoTransacao.Despesa).Sum(x => x.Total)
        };
    }

    public List<SugestaoLancamentoDTO> Sugestoes(AuthData auth)
        => _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && x.TransferenciaId == null)
            .OrderByDescending(x => x.Id)
            .Take(LancamentosParaSugestao)
            .Select(x => new { x.Descricao, x.Tipo, x.CategoriaId, x.ContaId })
            .AsEnumerable()
            .DistinctBy(x => (x.Tipo, x.Descricao.ToLowerInvariant()))
            .Take(MaximoSugestoes)
            .Select(x => new SugestaoLancamentoDTO
            {
                Descricao = x.Descricao,
                Tipo = x.Tipo.ParaCodigo(),
                CategoriaId = x.CategoriaId,
                ContaId = x.ContaId
            })
            .ToList();

    private static IQueryable<Transacao> Ordenar(IQueryable<Transacao> query)
        => query.OrderByDescending(x => x.DataTransacao).ThenByDescending(x => x.Id);

    private IQueryable<Transacao> Filtrar(TransacaoFiltroDTO filtro, AuthData auth)
    {
        var query = _transacaoRepository.Query(x => x.UsuarioId == auth.IdUsuario);

        if (filtro.ContaId.HasValue)
        {
            query = query.Where(x => x.ContaId == filtro.ContaId.Value);
        }

        if (filtro.CategoriaId.HasValue)
        {
            query = query.Where(x => x.CategoriaId == filtro.CategoriaId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Tipo))
        {
            var tipo = CodigoTipo.ParaTipoTransacao(filtro.Tipo)
                       ?? throw new RegraNegocioException("Tipo de lançamento inválido. Use Entradas ou Saídas.");
            query = query.Where(x => x.Tipo == tipo);
        }

        if (filtro is { DataInicio: not null, DataFim: not null } && filtro.DataInicio > filtro.DataFim)
        {
            throw new RegraNegocioException("A data inicial deve ser anterior ou igual à data final.");
        }

        if (filtro.DataInicio.HasValue)
        {
            var inicio = filtro.DataInicio.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(x => x.DataTransacao >= inicio);
        }

        if (filtro.DataFim.HasValue)
        {
            // Até o fim do dia: tudo antes da 0h do dia seguinte.
            var fimExclusivo = filtro.DataFim.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(x => x.DataTransacao < fimExclusivo);
        }

        if (filtro is { SemFuturos: true, DataFim: null })
        {
            var amanha = DateTime.Today.AddDays(1);
            query = query.Where(x => x.DataTransacao < amanha);
        }

        if (filtro.SemTransferencias)
        {
            query = query.Where(x => x.TransferenciaId == null);
        }

        var busca = Texto.Limitar(filtro.Busca?.Trim(), TamanhoBusca);
        if (!string.IsNullOrEmpty(busca))
        {
            var termo = busca.ToLower();
            query = query.Where(x => x.Descricao.ToLower().Contains(termo));
        }

        return query;
    }

    public List<TransacaoDTO> ListarUltimas(AuthData auth, int quantidade)
    {
        var amanha = DateTime.Today.AddDays(1);
        return Projetar(_transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && x.DataTransacao < amanha)
            .OrderByDescending(x => x.DataTransacao)
            .ThenByDescending(x => x.Id)
            .Take(quantidade));
    }

    public TransacaoDTO Incluir(TransacaoRequestDTO request, AuthData auth, string? ip)
    {
        var dados = Validar(request, auth);
        if (request.Parcelas is > 1)
        {
            return IncluirParcelado(request.Parcelas.Value, dados, auth, ip);
        }

        var transacao = new Transacao
        {
            Descricao = dados.Descricao,
            Valor = dados.Valor,
            Tipo = dados.Tipo,
            DataTransacao = dados.Data,
            ContaId = dados.Conta.Id,
            CategoriaId = dados.Categoria.Id,
            UsuarioId = auth.IdUsuario,
            DataCriacao = DateTime.Now
        };

        _transacaoRepository.Insert(transacao);

        var dto = Mapear(transacao, dados.Conta, dados.Categoria);
        _logService.InsereLog(auth, $"Registrou o lançamento {transacao.Id} ({NomeTipo(transacao.Tipo)} de {Valores.FormatarReais(transacao.Valor)}).", ip,
            depois: JsonLog.Serializar(dto));
        return dto;
    }

    private TransacaoDTO IncluirParcelado(int parcelas, DadosLancamento dados, AuthData auth, string? ip)
    {
        if (dados.Conta.Tipo != TipoConta.Cartao || dados.Tipo != TipoTransacao.Despesa)
        {
            throw new RegraNegocioException("Só despesa em cartão de crédito pode ser parcelada.");
        }

        if (parcelas > MaximoParcelas)
        {
            throw new RegraNegocioException($"O máximo é de {MaximoParcelas} parcelas.");
        }

        // Os centavos que não dividem vão na primeira parcela.
        var valorParcela = Math.Floor(dados.Valor * 100 / parcelas) / 100;
        if (valorParcela <= 0)
        {
            throw new RegraNegocioException("O valor é baixo demais para esse número de parcelas.");
        }

        var parcelamentoId = Guid.NewGuid();
        var agora = DateTime.Now;
        var primeiraFatura = FaturaService.MesDaFatura(DateOnly.FromDateTime(dados.Data), dados.Conta.DiaFechamento!.Value);
        var lancamentos = Enumerable.Range(1, parcelas).Select(numero => new Transacao
        {
            Descricao = dados.Descricao,
            Valor = numero == 1 ? dados.Valor - valorParcela * (parcelas - 1) : valorParcela,
            Tipo = dados.Tipo,
            DataTransacao = DataDaParcela(dados.Data, numero - 1, primeiraFatura, dados.Conta.DiaFechamento!.Value),
            ContaId = dados.Conta.Id,
            CategoriaId = dados.Categoria.Id,
            UsuarioId = auth.IdUsuario,
            ParcelamentoId = parcelamentoId,
            Parcela = numero,
            TotalParcelas = parcelas,
            DataCriacao = agora
        }).ToList();
        _transacaoRepository.InsertRange(lancamentos);

        _logService.InsereLog(auth, $"Registrou a compra parcelada {parcelamentoId} ({parcelas}x, {Valores.FormatarReais(dados.Valor)}).", ip,
            depois: JsonLog.Serializar(lancamentos.Select(Resumo)));
        return Mapear(lancamentos[0], dados.Conta, dados.Categoria);
    }

    // Mesmo dia nos meses seguintes. Em mês curto, a data ou o fechamento recuam para o último dia e a parcela cairia
    // na fatura vizinha: nesse caso usa o dia mais próximo dentro da fatura certa (uma parcela por fatura).
    private static DateTime DataDaParcela(DateTime compra, int meses, DateOnly primeiraFatura, int diaFechamento)
    {
        var data = compra.AddMonths(meses);
        var fatura = primeiraFatura.AddMonths(meses);
        var abertura = FaturaService.NoDia(fatura.AddMonths(-1), diaFechamento).ToDateTime(TimeOnly.FromDateTime(compra));
        var ultimoDia = FaturaService.NoDia(fatura, diaFechamento).AddDays(-1).ToDateTime(TimeOnly.FromDateTime(compra));
        return data < abertura ? abertura : data > ultimoDia ? ultimoDia : data;
    }

    public TransacaoDTO Alterar(int id, TransacaoRequestDTO request, AuthData auth, string? ip)
    {
        var transacao = BuscarDoUsuario(id, auth);

        if (transacao.TransferenciaId.HasValue)
        {
            throw new RegraNegocioException("Não é possível editar uma transferência. Exclua e registre novamente.");
        }

        var antes = JsonLog.Serializar(Resumo(transacao));
        var dados = Validar(request, auth, transacao.DataTransacao);

        if (transacao.ParcelamentoId.HasValue && (dados.Conta.Id != transacao.ContaId || dados.Tipo != transacao.Tipo))
        {
            throw new RegraNegocioException("Não é possível mudar a conta ou o tipo de uma parcela. Exclua a compra e registre novamente.");
        }

        transacao.Descricao = dados.Descricao;
        transacao.Valor = dados.Valor;
        transacao.Tipo = dados.Tipo;
        transacao.DataTransacao = dados.Data;
        transacao.ContaId = dados.Conta.Id;
        transacao.CategoriaId = dados.Categoria.Id;

        _transacaoRepository.Update(transacao);

        var dto = Mapear(transacao, dados.Conta, dados.Categoria);
        _logService.InsereLog(auth, $"Alterou o lançamento {transacao.Id}.", ip,
            antes: antes, depois: JsonLog.Serializar(Resumo(transacao)));
        return dto;
    }

    public void Excluir(int id, bool excluirPar, AuthData auth, string? ip)
    {
        var transacao = BuscarDoUsuario(id, auth);

        if (excluirPar && transacao.TransferenciaId.HasValue)
        {
            var transferenciaId = transacao.TransferenciaId.Value;
            var par = _transacaoRepository
                .Query(x => x.TransferenciaId == transferenciaId && x.UsuarioId == auth.IdUsuario)
                .ToList();

            _transacaoRepository.RemoveRange(par);

            _logService.InsereLog(auth, $"Excluiu a transferência {transferenciaId} (lançamentos {string.Join(", ", par.Select(x => x.Id))}).", ip,
                antes: JsonLog.Serializar(par.Select(Resumo)));
            return;
        }

        if (transacao.ParcelamentoId is { } parcelamentoId)
        {
            var parcelas = _transacaoRepository
                .Query(x => x.ParcelamentoId == parcelamentoId && x.UsuarioId == auth.IdUsuario)
                .ToList();
            _transacaoRepository.RemoveRange(parcelas);
            _logService.InsereLog(auth, $"Excluiu a compra parcelada {parcelamentoId} ({parcelas.Count} parcelas).", ip,
                antes: JsonLog.Serializar(parcelas.Select(Resumo)));
            return;
        }

        _transacaoRepository.Remove(transacao);

        _logService.InsereLog(auth, $"Excluiu o lançamento {transacao.Id}.", ip,
            antes: JsonLog.Serializar(Resumo(transacao)));
    }

    public Guid Transferir(TransferenciaRequestDTO request, AuthData auth, string? ip)
    {
        if (!request.ContaOrigemId.HasValue || !request.ContaDestinoId.HasValue)
        {
            throw new RegraNegocioException("Selecione as contas de origem e de destino.");
        }

        if (request.ContaOrigemId == request.ContaDestinoId)
        {
            throw new RegraNegocioException("As contas de origem e destino devem ser diferentes.");
        }

        var valor = ValidarValor(request.Valor);
        var data = ValidarData(request.DataTransacao) ?? Agora();

        var descricaoBase = request.Descricao?.Trim();
        if (string.IsNullOrEmpty(descricaoBase))
        {
            descricaoBase = DescricaoTransferenciaPadrao;
        }
        else if (descricaoBase.Length > TamanhoDescricaoTransferencia)
        {
            throw new RegraNegocioException($"A descrição da transferência deve ter no máximo {TamanhoDescricaoTransferencia} caracteres.");
        }

        var origem = BuscarConta(request.ContaOrigemId.Value, auth, "Conta de origem não encontrada.");
        var destino = BuscarConta(request.ContaDestinoId.Value, auth, "Conta de destino não encontrada.");
        if (origem.Tipo == TipoConta.Cartao)
        {
            throw new RegraNegocioException("Não é possível transferir a partir de um cartão de crédito.");
        }

        var transferenciaId = Guid.NewGuid();
        var agora = DateTime.Now;

        List<Transacao> lancamentos = [];
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            var categoria = request.CategoriaId is { } categoriaId
                ? _categoriaRepository.Query(x => x.Id == categoriaId && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
                  ?? throw new RegraNegocioException("Categoria informada não encontrada.")
                : CategoriaTransferencia(auth);

            lancamentos =
            [
                new()
                {
                    Descricao = DescricaoComSufixo(descricaoBase, $" (para {destino.Descricao})"),
                    Valor = valor,
                    Tipo = TipoTransacao.Despesa,
                    DataTransacao = data,
                    TransferenciaId = transferenciaId,
                    ContaId = origem.Id,
                    CategoriaId = categoria.Id,
                    UsuarioId = auth.IdUsuario,
                    DataCriacao = agora
                },
                new()
                {
                    Descricao = DescricaoComSufixo(descricaoBase, $" (de {origem.Descricao})"),
                    Valor = valor,
                    Tipo = TipoTransacao.Receita,
                    DataTransacao = data,
                    TransferenciaId = transferenciaId,
                    ContaId = destino.Id,
                    CategoriaId = categoria.Id,
                    UsuarioId = auth.IdUsuario,
                    DataCriacao = agora
                }
            ];

            // Um SaveChanges só: saída e entrada são gravadas juntas ou nenhuma.
            _transacaoRepository.InsertRange(lancamentos);
        });

        _logService.InsereLog(auth,
            $"Transferiu {Valores.FormatarReais(valor)} da conta {origem.Id} ({origem.Descricao}) para a conta {destino.Id} ({destino.Descricao}). Transferência {transferenciaId}.",
            ip, depois: JsonLog.Serializar(lancamentos.Select(Resumo)));
        return transferenciaId;
    }

    public List<SaldoAgregadoDTO> AgregarSaldos(int usuarioId)
    {
        var amanha = DateTime.Today.AddDays(1);
        return _transacaoRepository
            .Query(x => x.UsuarioId == usuarioId)
            .Join(_contaRepository.Query(x => x.UsuarioId == usuarioId), x => x.ContaId, x => x.Id, (x, conta) => new
            {
                x.ContaId,
                x.Tipo,
                x.Valor,
                Transferencia = x.TransferenciaId != null,
                Futuro = x.DataTransacao >= amanha,
                AntesDoSaldo = conta.SaldoDesde != null && DateOnly.FromDateTime(x.DataTransacao) < conta.SaldoDesde
            })
            .GroupBy(x => new { x.ContaId, x.Tipo, x.Transferencia, x.Futuro, x.AntesDoSaldo })
            .Select(g => new SaldoAgregadoDTO(g.Key.ContaId, g.Key.Tipo, g.Key.Transferencia, g.Sum(x => x.Valor), g.Key.Futuro, g.Key.AntesDoSaldo))
            .ToList();
    }

    private record DadosLancamento(string Descricao, decimal Valor, TipoTransacao Tipo, DateTime Data, Conta Conta, Categoria Categoria);

    private DadosLancamento Validar(TransacaoRequestDTO request, AuthData auth, DateTime? dataAtual = null)
    {
        var descricao = request.Descricao?.Trim() ?? string.Empty;
        if (descricao.Length == 0)
        {
            throw new RegraNegocioException("Informe a descrição do lançamento.");
        }

        if (descricao.Length > TamanhoDescricao)
        {
            throw new RegraNegocioException($"A descrição deve ter no máximo {TamanhoDescricao} caracteres.");
        }

        var valor = ValidarValor(request.Valor);

        var tipo = CodigoTipo.ParaTipoTransacao(request.Tipo)
                   ?? throw new RegraNegocioException("Tipo de lançamento inválido. Use Receita ou Despesa.");

        if (!request.ContaId.HasValue || !request.CategoriaId.HasValue)
        {
            throw new RegraNegocioException("Selecione a conta e a categoria do lançamento.");
        }

        var conta = BuscarConta(request.ContaId.Value, auth, ContaService.MensagemNaoEncontrada);
        var categoria = _categoriaRepository
                            .Query(x => x.Id == request.CategoriaId.Value && x.UsuarioId == auth.IdUsuario)
                            .FirstOrDefault()
                        ?? throw new RegraNegocioException(CategoriaService.MensagemNaoEncontrada);

        if (!categoria.Tipo.Aceita(tipo))
        {
            throw new RegraNegocioException("A categoria selecionada não é compatível com o tipo do lançamento.");
        }

        // Sem data: agora no cadastro; na edição mantém a data que já estava.
        var data = ValidarData(request.DataTransacao) ?? dataAtual ?? Agora();

        return new DadosLancamento(descricao, valor, tipo, data, conta, categoria);
    }

    // Também usado pelos lançamentos fixos.
    public static decimal ValidarValor(decimal? valor)
    {
        if (valor is not > 0m)
        {
            throw new RegraNegocioException("Informe um valor maior que zero.");
        }

        if (!Valores.DentroDoLimite(valor.Value))
        {
            throw new RegraNegocioException("O valor está acima do limite permitido.");
        }

        if (!Valores.TemAteDuasCasas(valor.Value))
        {
            throw new RegraNegocioException("O valor deve ter no máximo 2 casas decimais.");
        }

        return valor.Value;
    }

    // Data informada pelo usuário (horário local, sem fuso). Fora de 1900–2100 é digitação errada.
    private static DateTime? ValidarData(DateTime? data)
    {
        if (!data.HasValue)
        {
            return null;
        }

        if (data.Value.Year is < 1900 or > 2100)
        {
            throw new RegraNegocioException("Informe uma data válida para o lançamento.");
        }

        // Sem fuso e sem frações de segundo (o front manda "aaaa-mm-ddThh:mm:ss").
        return new DateTime(data.Value.Ticks - data.Value.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Unspecified);
    }

    // Horário atual sem frações de segundo (mesma precisão da data digitada no front).
    private static DateTime Agora()
    {
        var agora = DateTime.Now;
        return new DateTime(agora.Ticks - agora.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Unspecified);
    }

    private Conta BuscarConta(int id, AuthData auth, string mensagem)
        => _contaRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
           ?? throw new RegraNegocioException(mensagem);

    private Transacao BuscarDoUsuario(int id, AuthData auth)
        => _transacaoRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
           ?? throw new RegraNegocioException(MensagemNaoEncontrada);

    public Categoria CategoriaTransferencia(AuthData auth)
    {
        var existente = _categoriaRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && x.Tipo == TipoCategoria.Ambos && x.Descricao.ToLower().StartsWith("transfer"))
            .OrderBy(x => x.Id)
            .FirstOrDefault();

        if (existente is not null)
        {
            return existente;
        }

        var nova = new Categoria
        {
            Descricao = CategoriaService.DescricaoTransferencia,
            Tipo = TipoCategoria.Ambos,
            UsuarioId = auth.IdUsuario
        };
        _categoriaRepository.Insert(nova);
        return nova;
    }

    private static string DescricaoComSufixo(string baseTexto, string sufixo)
    {
        var maximoBase = TamanhoDescricao - sufixo.Length;
        return maximoBase <= 0
            ? Texto.Limitar(sufixo.Trim(), TamanhoDescricao)!
            : Texto.Limitar(baseTexto, maximoBase) + sufixo;
    }

    // Também usado pelo painel.
    public static List<TransacaoDTO> Projetar(IQueryable<Transacao> query)
        => query.Select(x => new TransacaoDTO
        {
            Id = x.Id,
            Descricao = x.Descricao,
            Valor = x.Valor,
            Tipo = x.Tipo == TipoTransacao.Receita ? "R" : "D",
            DataTransacao = x.DataTransacao,
            TransferenciaId = x.TransferenciaId,
            ContaId = x.ContaId,
            ContaDescricao = x.Conta!.Descricao,
            CategoriaId = x.CategoriaId,
            CategoriaDescricao = x.Categoria!.Descricao,
            LancamentoFixoId = x.LancamentoFixoId,
            Parcela = x.Parcela,
            TotalParcelas = x.TotalParcelas
        })
            .ToList();

    private static TransacaoDTO Mapear(Transacao x, Conta conta, Categoria categoria)
        => new()
        {
            Id = x.Id,
            Descricao = x.Descricao,
            Valor = x.Valor,
            Tipo = x.Tipo.ParaCodigo(),
            DataTransacao = x.DataTransacao,
            TransferenciaId = x.TransferenciaId,
            ContaId = conta.Id,
            ContaDescricao = conta.Descricao,
            CategoriaId = categoria.Id,
            CategoriaDescricao = categoria.Descricao,
            LancamentoFixoId = x.LancamentoFixoId,
            Parcela = x.Parcela,
            TotalParcelas = x.TotalParcelas
        };

    private static object Resumo(Transacao x)
        => new
        {
            x.Id,
            x.Descricao,
            x.Valor,
            Tipo = x.Tipo.ParaCodigo(),
            x.DataTransacao,
            x.TransferenciaId,
            x.ContaId,
            x.CategoriaId
        };

    private static string NomeTipo(TipoTransacao tipo)
        => tipo == TipoTransacao.Receita ? "receita" : "despesa";
}
