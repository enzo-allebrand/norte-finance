using App.Application.Extratos;
using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Importação do extrato do banco em dois passos: Analisar (não grava nada) e Confirmar, com o que o usuário revisou.
public class ImportacaoService : IImportacaoService
{
    private const int MaximoCaracteres = 2_000_000;
    private const int MaximoItens = 1000;
    private const int DiasTolerancia = 3;

    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly ITransacaoService _transacaoService;
    private readonly IReadOnlyList<ILeitorExtrato> _leitores;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;

    public ImportacaoService(
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        ITransacaoService transacaoService,
        IEnumerable<ILeitorExtrato> leitores,
        IUnitOfWork unitOfWork,
        ILogService logService)
    {
        _transacaoRepository = transacaoRepository;
        _contaRepository = contaRepository;
        _categoriaRepository = categoriaRepository;
        _transacaoService = transacaoService;
        _leitores = leitores.ToList();
        _unitOfWork = unitOfWork;
        _logService = logService;
    }

    public List<BancoExtratoDTO> ListarBancos()
        => _leitores
            .OrderByDescending(x => x.Banco == BancoExtrato.Outro)
            .ThenBy(x => x.Nome)
            .Select(x => new BancoExtratoDTO { Id = x.Banco, Nome = x.Nome, Instrucao = x.Instrucao })
            .ToList();

    public ImportacaoAnaliseDTO Analisar(AnalisarImportacaoRequestDTO request, AuthData auth)
    {
        var conta = BuscarConta(request.ContaId, auth);
        if (string.IsNullOrWhiteSpace(request.Conteudo))
        {
            throw new RegraNegocioException("O arquivo está vazio.");
        }

        if (request.Conteudo.Length > MaximoCaracteres)
        {
            throw new RegraNegocioException("Arquivo grande demais. Exporte um período menor.");
        }

        var leitor = _leitores.FirstOrDefault(x => x.Banco == request.Banco)
                     ?? throw new RegraNegocioException("Escolha o banco do extrato.");
        var analise = leitor.Ler(request.Conteudo);
        if (analise.Itens.Count == 0)
        {
            throw new RegraNegocioException("Nenhuma movimentação encontrada no arquivo.");
        }

        if (analise.Itens.Count > MaximoItens)
        {
            throw new RegraNegocioException($"O arquivo tem mais de {MaximoItens} movimentações. Exporte um período menor.");
        }

        // CSV de cartão costuma trazer a compra como valor positivo.
        if (conta.Tipo == TipoConta.Cartao && analise.Formato == LeitorExtratoPadrao.FormatoCsv
                                           && analise.Itens.Count(x => x.Tipo == "R") > analise.Itens.Count / 2)
        {
            analise.Itens.ForEach(x => x.Tipo = x.Tipo == "R" ? "D" : "R");
        }

        if (request.Inverter)
        {
            analise.Itens.ForEach(x => x.Tipo = x.Tipo == "R" ? "D" : "R");
        }

        SugerirCategorias(analise.Itens, auth);
        MarcarDuplicados(analise.Itens, conta.Id, auth);
        return analise;
    }

    public (int Incluidos, int Ignorados) Confirmar(ConfirmarImportacaoRequestDTO request, AuthData auth, string? ip)
    {
        var conta = BuscarConta(request.ContaId, auth);
        var itens = request.Itens ?? [];
        if (itens.Count is 0 or > MaximoItens)
        {
            throw new RegraNegocioException("Selecione ao menos uma movimentação para importar.");
        }

        var categorias = _categoriaRepository.Query(x => x.UsuarioId == auth.IdUsuario).ToDictionary(x => x.Id);
        var contas = _contaRepository.Query(x => x.UsuarioId == auth.IdUsuario).ToDictionary(x => x.Id);
        var agora = DateTime.Now;

        // Tudo que não depende do que já foi gravado é validado antes de abrir a transação.
        var validados = itens
            .Select(x =>
            {
                var descricao = x.Descricao?.Trim() ?? string.Empty;
                if (descricao.Length is 0 or > 500 || x.Data.Year is < 1900 or > 2100 || x.Identificador?.Length > 100)
                {
                    throw new RegraNegocioException("Há movimentação com descrição ou data inválida.");
                }

                var tipo = CodigoTipo.ParaTipoTransacao(x.Tipo) ?? throw new RegraNegocioException("Há movimentação com tipo inválido.");
                if (x.TransferenciaContaId is { } outraContaId)
                {
                    // Dinheiro só sai da conta e entra no cartão.
                    var outra = contas.GetValueOrDefault(outraContaId) ?? throw new RegraNegocioException(ContaService.MensagemNaoEncontrada);
                    var (paga, cartao) = tipo == TipoTransacao.Despesa ? (conta, outra) : (outra, conta);
                    if (paga.Tipo == TipoConta.Cartao || cartao.Tipo != TipoConta.Cartao)
                    {
                        throw new RegraNegocioException($"\"{Texto.Limitar(descricao, 60)}\" não pode ser pagamento de fatura.");
                    }
                }
                else if (x.CategoriaId is not { } id || !categorias.TryGetValue(id, out var categoria) || !categoria.Tipo.Aceita(tipo))
                {
                    throw new RegraNegocioException($"Escolha uma categoria válida para \"{Texto.Limitar(descricao, 60)}\".");
                }

                return (Item: x, OutraContaId: x.TransferenciaContaId, Lancamento: new Transacao
                {
                    Descricao = descricao,
                    Valor = TransacaoService.ValidarValor(x.Valor),
                    Tipo = tipo,
                    DataTransacao = x.Data.ToDateTime(x.Hora ?? new TimeOnly(12, 0)),
                    ContaId = conta.Id,
                    CategoriaId = x.TransferenciaContaId is null ? x.CategoriaId!.Value : 0,
                    TransferenciaId = x.TransferenciaContaId is null ? null : Guid.NewGuid(),
                    UsuarioId = auth.IdUsuario,
                    IdentificadorBanco = x.Identificador,
                    DataCriacao = agora
                });
            })
            .ToList();

        // Exclusivo: o mesmo arquivo confirmado duas vezes ao mesmo tempo entraria em dobro.
        var incluidos = 0;
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            var existentes = JaImportados(itens, conta.Id, auth);
            var novos = validados.Where(x => !existentes.Any(e => MesmoMovimento(e, x.Item))).ToList();

            // Pagamento de fatura: grava também a outra ponta, como em Transferir.
            var pagamentos = novos.Where(x => x.Lancamento.TransferenciaId is not null).ToList();
            if (pagamentos.Count > 0)
            {
                var categoriaId = _transacaoService.CategoriaTransferencia(auth).Id;
                pagamentos.ForEach(x => x.Lancamento.CategoriaId = categoriaId);
            }

            if (novos.Count > 0)
            {
                // Um SaveChanges só: importa tudo ou nada.
                _transacaoRepository.InsertRange(novos.Select(x => x.Lancamento)
                    .Concat(pagamentos.Select(x => OutraPonta(x.Lancamento, x.OutraContaId!.Value)))
                    .ToList());
            }
            incluidos = novos.Count;
        });

        _logService.InsereLog(auth, $"Importou {incluidos} lançamento(s) para a conta {conta.Id} ({conta.Descricao}).", ip);
        return (incluidos, itens.Count - incluidos);
    }

    private static Transacao OutraPonta(Transacao x, int contaId)
        => new()
        {
            Descricao = x.Descricao,
            Valor = x.Valor,
            Tipo = x.Tipo == TipoTransacao.Receita ? TipoTransacao.Despesa : TipoTransacao.Receita,
            DataTransacao = x.DataTransacao,
            TransferenciaId = x.TransferenciaId,
            ContaId = contaId,
            CategoriaId = x.CategoriaId,
            UsuarioId = x.UsuarioId,
            DataCriacao = x.DataCriacao
        };

    private void SugerirCategorias(List<ImportacaoItemDTO> itens, AuthData auth)
    {
        var usadas = _transacaoService.Sugestoes(auth)
            .GroupBy(x => (x.Tipo, LeituraExtrato.Normalizar(x.Descricao)))
            .ToDictionary(g => g.Key, g => g.First().CategoriaId);
        foreach (var item in itens)
        {
            item.CategoriaId = usadas.TryGetValue((item.Tipo, LeituraExtrato.Normalizar(item.Descricao)), out var categoria) ? categoria : null;
        }
    }

    // Cada lançamento existente explica no máximo um item: duas compras iguais no arquivo e uma no extrato = uma nova.
    private void MarcarDuplicados(List<ImportacaoItemDTO> itens, int contaId, AuthData auth)
    {
        var importados = JaImportados(itens, contaId, auth);
        var de = itens.Min(x => x.Data).AddDays(-DiasTolerancia).ToDateTime(TimeOnly.MinValue);
        var ate = itens.Max(x => x.Data).AddDays(DiasTolerancia + 1).ToDateTime(TimeOnly.MinValue);
        var livres = _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && x.ContaId == contaId && x.DataTransacao >= de && x.DataTransacao < ate)
            .Select(x => new { x.Id, x.DataTransacao, x.Tipo, x.Valor, x.IdentificadorBanco, x.Descricao, x.LancamentoFixoId, x.TransferenciaId })
            .ToList();

        foreach (var item in itens)
        {
            // Um dado mudou (o usuário editou o lançamento) ainda é o mesmo; tudo diferente é o banco repetindo o número.
            var importado = importados.FirstOrDefault(x => MesmoMovimento(x, item))
                            ?? importados.FirstOrDefault(x => x.IdentificadorBanco == item.Identificador
                                && (x.Valor == item.Valor || DateOnly.FromDateTime(x.DataTransacao) == item.Data || MesmaDescricao(x.Descricao, item.Descricao)));
            if (importado is not null)
            {
                item.Duplicado = "Já importado";
                livres.RemoveAll(x => x.Id == importado.Id);
                continue;
            }

            var tipo = CodigoTipo.ParaTipoTransacao(item.Tipo);
            var igual = livres
                .Where(x => x.Tipo == tipo && x.Valor == item.Valor)
                .Select(x => (Lancamento: x, Dias: Math.Abs(DateOnly.FromDateTime(x.DataTransacao).DayNumber - item.Data.DayNumber)))
                // Fixo e transferência: o banco pode registrar um pouco antes ou depois da data gravada.
                .Where(x => x.Dias == 0 || ((x.Lancamento.LancamentoFixoId is not null || x.Lancamento.TransferenciaId is not null) && x.Dias <= DiasTolerancia))
                .OrderByDescending(x => MesmaDescricao(x.Lancamento.Descricao, item.Descricao))
                .ThenBy(x => x.Dias)
                .Select(x => x.Lancamento)
                .FirstOrDefault();
            if (igual is null)
            {
                continue;
            }

            livres.Remove(igual);
            item.Duplicado = igual.LancamentoFixoId is not null ? "Parece um lançamento fixo"
                : igual.TransferenciaId is not null ? "Parece uma transferência"
                : MesmaDescricao(igual.Descricao, item.Descricao) ? "Já está no extrato"
                : $"Parecido com \"{Texto.Limitar(igual.Descricao, 40)}\"";
        }
    }

    private static bool MesmaDescricao(string a, string b)
        => LeituraExtrato.Normalizar(a) == LeituraExtrato.Normalizar(b);

    // Só o identificador não basta: há banco que recomeça a numeração a cada extrato.
    private static bool MesmoMovimento(Transacao x, ImportacaoItemDTO item)
        => item.Identificador is not null && x.IdentificadorBanco == item.Identificador && x.Valor == item.Valor
           && x.Tipo == CodigoTipo.ParaTipoTransacao(item.Tipo) && DateOnly.FromDateTime(x.DataTransacao) == item.Data;

    private List<Transacao> JaImportados(List<ImportacaoItemDTO> itens, int contaId, AuthData auth)
    {
        var identificadores = itens.Select(x => x.Identificador).OfType<string>().Distinct().ToList();
        return identificadores.Count == 0
            ? []
            : _transacaoRepository
                .Query(x => x.UsuarioId == auth.IdUsuario && x.ContaId == contaId
                                                          && x.IdentificadorBanco != null && identificadores.Contains(x.IdentificadorBanco))
                .ToList();
    }

    private Conta BuscarConta(int? id, AuthData auth)
        => _contaRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
           ?? throw new RegraNegocioException(ContaService.MensagemNaoEncontrada);
}
