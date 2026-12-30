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

        decimal? troco = null;
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            var cofrinho = CofrinhoDoTroco(dados.Conta.Id, auth);
            if (cofrinho is not null && Troco.SeAplica(transacao, dados.Conta, cofrinho))
            {
                transacao.TrocoMultiplicador = cofrinho.TrocoMultiplicador;
            }

            _transacaoRepository.Insert(transacao);
            troco = GuardarTroco(transacao, dados.Conta, cofrinho, auth);
        });

        var dto = Mapear(transacao, dados.Conta, dados.Categoria);
        dto.Troco = troco;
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
            throw new RegraNegocioException("Este lançamento é uma transferência. Edite pela tela de transferência.");
        }

        var antes = JsonLog.Serializar(Resumo(transacao));
        var dados = Validar(request, auth, transacao.DataTransacao, transacao.ContaId);

        if (transacao.ParcelamentoId.HasValue && (dados.Conta.Id != transacao.ContaId || dados.Tipo != transacao.Tipo))
        {
            throw new RegraNegocioException("Não é possível mudar a conta ou o tipo de uma parcela. Exclua a compra e registre novamente.");
        }

        // Só quem gerou troco ao ser registrado (importado e antigo não têm o multiplicador).
        var refazerTroco = transacao.TrocoMultiplicador is not null
                           && (transacao.Valor != dados.Valor || transacao.Tipo != dados.Tipo || transacao.ContaId != dados.Conta.Id
                               || transacao.DataTransacao.Date != dados.Data.Date);

        transacao.Descricao = dados.Descricao;
        transacao.Valor = dados.Valor;
        transacao.Tipo = dados.Tipo;
        transacao.DataTransacao = dados.Data;
        transacao.ContaId = dados.Conta.Id;
        transacao.CategoriaId = dados.Categoria.Id;

        decimal? troco = null;
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            _transacaoRepository.Update(transacao);
            if (refazerTroco)
            {
                _transacaoRepository.RemoveRange(_transacaoRepository
                    .Query(x => x.TrocoDeId == transacao.Id && x.UsuarioId == auth.IdUsuario).ToList());
                troco = GuardarTroco(transacao, dados.Conta, CofrinhoDoTroco(dados.Conta.Id, auth), auth);
            }
        });

        var dto = Mapear(transacao, dados.Conta, dados.Categoria);
        dto.Troco = troco;
        _logService.InsereLog(auth, $"Alterou o lançamento {transacao.Id}.", ip,
            antes: antes, depois: JsonLog.Serializar(Resumo(transacao)));
        return dto;
    }

    private Conta? CofrinhoDoTroco(int contaId, AuthData auth)
        => _contaRepository.Query(x => x.UsuarioId == auth.IdUsuario && x.TrocoContaId == contaId).FirstOrDefault();

    // Chamar dentro de ExecuteExclusivo, com a despesa já gravada. Devolve o valor guardado (null = nenhum).
    private decimal? GuardarTroco(Transacao despesa, Conta conta, Conta? cofrinho, AuthData auth)
    {
        if (cofrinho is null || despesa.TrocoMultiplicador is not { } multiplicador || !Troco.SeAplica(despesa, conta, cofrinho))
        {
            return null;
        }

        var valor = Troco.Calcular(despesa.Valor, multiplicador);
        if (valor <= 0)
        {
            return null;
        }

        var transferenciaId = Guid.NewGuid();
        var agora = DateTime.Now;
        var saida = new Transacao { Tipo = TipoTransacao.Despesa, TransferenciaId = transferenciaId, TrocoDeId = despesa.Id, UsuarioId = auth.IdUsuario, DataCriacao = agora };
        var entrada = new Transacao { Tipo = TipoTransacao.Receita, TransferenciaId = transferenciaId, TrocoDeId = despesa.Id, UsuarioId = auth.IdUsuario, DataCriacao = agora };
        AplicarTransferencia(saida, entrada, new DadosTransferencia(conta, cofrinho, valor, null, "Troco guardado"),
            despesa.DataTransacao, CategoriaTransferencia(auth).Id, comSufixo: true);
        _transacaoRepository.InsertRange([saida, entrada]);
        return valor;
    }

    public Guid Transferir(TransferenciaRequestDTO request, AuthData auth, string? ip)
    {
        var dados = ValidarTransferencia(request, auth);
        var transferenciaId = Guid.NewGuid();
        var agora = DateTime.Now;

        List<Transacao> lancamentos = [];
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            var saida = new Transacao { Tipo = TipoTransacao.Despesa, TransferenciaId = transferenciaId, UsuarioId = auth.IdUsuario, DataCriacao = agora };
            var entrada = new Transacao { Tipo = TipoTransacao.Receita, TransferenciaId = transferenciaId, UsuarioId = auth.IdUsuario, DataCriacao = agora };
            AplicarTransferencia(saida, entrada, dados, dados.Data ?? Agora(), CategoriaDaTransferencia(request, auth), comSufixo: true);
            lancamentos = [saida, entrada];

            // Um SaveChanges só: saída e entrada são gravadas juntas ou nenhuma.
            _transacaoRepository.InsertRange(lancamentos);
        });

        _logService.InsereLog(auth,
            $"Transferiu {Valores.FormatarReais(dados.Valor)} da conta {dados.Origem.Id} ({dados.Origem.Descricao}) para a conta {dados.Destino.Id} ({dados.Destino.Descricao}). Transferência {transferenciaId}.",
            ip, depois: JsonLog.Serializar(lancamentos.Select(Resumo)));
        return transferenciaId;
    }

    public TransferenciaDTO ObterTransferencia(Guid transferenciaId, AuthData auth)
    {
        var (saida, entrada) = BuscarTransferencia(transferenciaId, auth);
        return new TransferenciaDTO
        {
            TransferenciaId = transferenciaId,
            ContaOrigemId = saida.ContaId,
            ContaDestinoId = entrada.ContaId,
            CategoriaId = saida.CategoriaId,
            Valor = saida.Valor,
            Descricao = DescricaoSemSufixo(saida, entrada, auth) ?? saida.Descricao,
            DataTransacao = saida.DataTransacao
        };
    }

    public void AlterarTransferencia(Guid transferenciaId, TransferenciaRequestDTO request, AuthData auth, string? ip)
    {
        string? antes = null, depois = null;
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            var (saida, entrada) = BuscarTransferencia(transferenciaId, auth);
            antes = JsonLog.Serializar(new[] { Resumo(saida), Resumo(entrada) });

            // Pagamento de fatura importado guarda a descrição do banco, sem complemento: continua assim.
            var comSufixo = DescricaoSemSufixo(saida, entrada, auth) is not null;
            var dados = ValidarTransferencia(request, auth, comSufixo ? TamanhoDescricaoTransferencia : TamanhoDescricao);
            AplicarTransferencia(saida, entrada, dados, dados.Data ?? saida.DataTransacao, CategoriaDaTransferencia(request, auth), comSufixo);

            _transacaoRepository.Update(saida);
            _transacaoRepository.Update(entrada);
            depois = JsonLog.Serializar(new[] { Resumo(saida), Resumo(entrada) });
        });

        _logService.InsereLog(auth, $"Alterou a transferência {transferenciaId}.", ip, antes: antes, depois: depois);
    }

    private record DadosTransferencia(Conta Origem, Conta Destino, decimal Valor, DateTime? Data, string Descricao);

    private DadosTransferencia ValidarTransferencia(TransferenciaRequestDTO request, AuthData auth, int tamanhoDescricao = TamanhoDescricaoTransferencia)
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
        var data = ValidarData(request.DataTransacao);

        var descricao = request.Descricao?.Trim();
        if (string.IsNullOrEmpty(descricao))
        {
            descricao = DescricaoTransferenciaPadrao;
        }
        else if (descricao.Length > tamanhoDescricao)
        {
            throw new RegraNegocioException($"A descrição da transferência deve ter no máximo {tamanhoDescricao} caracteres.");
        }

        var origem = BuscarConta(request.ContaOrigemId.Value, auth, "Conta de origem não encontrada.");
        var destino = BuscarConta(request.ContaDestinoId.Value, auth, "Conta de destino não encontrada.");
        if (origem.Tipo == TipoConta.Cartao)
        {
            throw new RegraNegocioException("Não é possível transferir a partir de um cartão de crédito.");
        }

        if (origem.Tipo == TipoConta.Cofrinho && destino.Tipo == TipoConta.Cartao)
        {
            throw new RegraNegocioException("Resgate o dinheiro do cofrinho para uma conta antes de pagar a fatura.");
        }

        return new DadosTransferencia(origem, destino, valor, data, descricao);
    }

    // Chamar dentro de ExecuteExclusivo (pode criar a categoria).
    private int CategoriaDaTransferencia(TransferenciaRequestDTO request, AuthData auth)
        => request.CategoriaId is not { } id
            ? CategoriaTransferencia(auth).Id
            : _categoriaRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()?.Id
              ?? throw new RegraNegocioException("Categoria informada não encontrada.");

    private static void AplicarTransferencia(Transacao saida, Transacao entrada, DadosTransferencia dados, DateTime data, int categoriaId, bool comSufixo)
    {
        saida.ContaId = dados.Origem.Id;
        saida.Descricao = comSufixo ? DescricaoComSufixo(dados.Descricao, SufixoSaida(dados.Destino)) : dados.Descricao;
        entrada.ContaId = dados.Destino.Id;
        entrada.Descricao = comSufixo ? DescricaoComSufixo(dados.Descricao, SufixoEntrada(dados.Origem)) : dados.Descricao;
        foreach (var ponta in new[] { saida, entrada })
        {
            ponta.Valor = dados.Valor;
            ponta.DataTransacao = data;
            ponta.CategoriaId = categoriaId;
        }
    }

    private (Transacao Saida, Transacao Entrada) BuscarTransferencia(Guid transferenciaId, AuthData auth)
    {
        var pontas = _transacaoRepository.Query(x => x.TransferenciaId == transferenciaId && x.UsuarioId == auth.IdUsuario).ToList();
        if (pontas.Count == 0)
        {
            throw new RegraNegocioException("Transferência não encontrada.");
        }

        var saida = pontas.FirstOrDefault(x => x.Tipo == TipoTransacao.Despesa);
        var entrada = pontas.FirstOrDefault(x => x.Tipo == TipoTransacao.Receita);
        return pontas.Count == 2 && saida is not null && entrada is not null
            ? (saida, entrada)
            : throw new RegraNegocioException("Esta transferência está incompleta. Exclua e registre novamente.");
    }

    private static string SufixoSaida(Conta destino) => $" (para {destino.Descricao})";
    private static string SufixoEntrada(Conta origem) => $" (de {origem.Descricao})";

    // A descrição digitada, sem o complemento das pontas. Null = não tem complemento (veio da importação).
    private string? DescricaoSemSufixo(Transacao saida, Transacao entrada, AuthData auth)
    {
        var sufixoSaida = SufixoSaida(BuscarConta(entrada.ContaId, auth, ContaService.MensagemNaoEncontrada));
        var sufixoEntrada = SufixoEntrada(BuscarConta(saida.ContaId, auth, ContaService.MensagemNaoEncontrada));
        if (saida.Descricao.EndsWith(sufixoSaida, StringComparison.Ordinal) && entrada.Descricao.EndsWith(sufixoEntrada, StringComparison.Ordinal))
        {
            return saida.Descricao[..^sufixoSaida.Length];
        }

        // Conta renomeada depois: o complemento tem o nome antigo.
        var daSaida = AntesDoMarcador(saida.Descricao, " (para ");
        return daSaida is not null && daSaida == AntesDoMarcador(entrada.Descricao, " (de ") ? daSaida : null;
    }

    private static string? AntesDoMarcador(string descricao, string marcador)
    {
        var posicao = descricao.LastIndexOf(marcador, StringComparison.Ordinal);
        return posicao > 0 && descricao.EndsWith(')') ? descricao[..posicao] : null;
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

    private DadosLancamento Validar(TransacaoRequestDTO request, AuthData auth, DateTime? dataAtual = null, int? contaAtualId = null)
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

        // O rendimento e o ajuste do cofrinho podem ser corrigidos no extrato, sem mudar de conta.
        if (conta.Id != contaAtualId)
        {
            ContaService.RecusarCofrinho(conta);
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
            TotalParcelas = x.TotalParcelas,
            TemTroco = x.TrocoMultiplicador != null && x.Valor != Math.Ceiling(x.Valor)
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

    // Também usado pela exclusão.
    internal static object Resumo(Transacao x)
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
