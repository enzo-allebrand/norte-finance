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
    private const int DiasToleranciaFixo = 3;

    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly ITransacaoService _transacaoService;
    private readonly ILogService _logService;

    public ImportacaoService(
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        ITransacaoService transacaoService,
        ILogService logService)
    {
        _transacaoRepository = transacaoRepository;
        _contaRepository = contaRepository;
        _categoriaRepository = categoriaRepository;
        _transacaoService = transacaoService;
        _logService = logService;
    }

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

        var analise = LeitorExtrato.Ler(request.Conteudo);
        if (analise.Itens.Count == 0)
        {
            throw new RegraNegocioException("Nenhuma movimentação encontrada no arquivo.");
        }

        if (analise.Itens.Count > MaximoItens)
        {
            throw new RegraNegocioException($"O arquivo tem mais de {MaximoItens} movimentações. Exporte um período menor.");
        }

        // CSV de cartão costuma trazer a compra como valor positivo.
        if (conta.Tipo == TipoConta.Cartao && analise.Formato == "CSV"
                                           && analise.Itens.Count(x => x.Tipo == "R") > analise.Itens.Count / 2)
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
        var existentes = IdentificadoresExistentes(itens, conta.Id, auth);
        var agora = DateTime.Now;

        var novos = itens
            .Where(x => x.Identificador is null || !existentes.Contains(x.Identificador))
            .Select(x =>
            {
                var descricao = x.Descricao?.Trim() ?? string.Empty;
                if (descricao.Length is 0 or > 500 || x.Data.Year is < 1900 or > 2100 || x.Identificador?.Length > 100)
                {
                    throw new RegraNegocioException("Há movimentação com descrição ou data inválida.");
                }

                var tipo = CodigoTipo.ParaTipoTransacao(x.Tipo) ?? throw new RegraNegocioException("Há movimentação com tipo inválido.");
                if (x.CategoriaId is not { } id || !categorias.TryGetValue(id, out var categoria) || !categoria.Tipo.Aceita(tipo))
                {
                    throw new RegraNegocioException($"Escolha uma categoria válida para \"{Texto.Limitar(descricao, 60)}\".");
                }

                return new Transacao
                {
                    Descricao = descricao,
                    Valor = TransacaoService.ValidarValor(x.Valor),
                    Tipo = tipo,
                    DataTransacao = x.Data.ToDateTime(new TimeOnly(12, 0)),
                    ContaId = conta.Id,
                    CategoriaId = categoria.Id,
                    UsuarioId = auth.IdUsuario,
                    IdentificadorBanco = x.Identificador,
                    DataCriacao = agora
                };
            })
            .ToList();

        if (novos.Count > 0)
        {
            // Um SaveChanges só: importa tudo ou nada.
            _transacaoRepository.InsertRange(novos);
        }

        _logService.InsereLog(auth, $"Importou {novos.Count} lançamento(s) para a conta {conta.Id} ({conta.Descricao}).", ip);
        return (novos.Count, itens.Count - novos.Count);
    }

    private void SugerirCategorias(List<ImportacaoItemDTO> itens, AuthData auth)
    {
        var usadas = _transacaoService.Sugestoes(auth)
            .GroupBy(x => (x.Tipo, LeitorExtrato.Normalizar(x.Descricao)))
            .ToDictionary(g => g.Key, g => g.First().CategoriaId);
        foreach (var item in itens)
        {
            item.CategoriaId = usadas.TryGetValue((item.Tipo, LeitorExtrato.Normalizar(item.Descricao)), out var categoria) ? categoria : null;
        }
    }

    // Cada lançamento existente explica no máximo um item: duas compras iguais no arquivo e uma no extrato = uma nova.
    private void MarcarDuplicados(List<ImportacaoItemDTO> itens, int contaId, AuthData auth)
    {
        var importados = IdentificadoresExistentes(itens, contaId, auth);
        var de = itens.Min(x => x.Data).AddDays(-DiasToleranciaFixo).ToDateTime(TimeOnly.MinValue);
        var ate = itens.Max(x => x.Data).AddDays(DiasToleranciaFixo + 1).ToDateTime(TimeOnly.MinValue);
        var livres = _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && x.ContaId == contaId && x.DataTransacao >= de && x.DataTransacao < ate)
            .Select(x => new { x.DataTransacao, x.Tipo, x.Valor, x.IdentificadorBanco, x.Descricao, x.LancamentoFixoId, x.TransferenciaId })
            .ToList();
        livres.RemoveAll(x => x.IdentificadorBanco is not null && importados.Contains(x.IdentificadorBanco));

        foreach (var item in itens)
        {
            if (item.Identificador is not null && importados.Contains(item.Identificador))
            {
                item.Duplicado = "Já importado";
                continue;
            }

            var tipo = CodigoTipo.ParaTipoTransacao(item.Tipo);
            var igual = livres
                .Where(x => x.Tipo == tipo && x.Valor == item.Valor)
                .Select(x => (Lancamento: x, Dias: Math.Abs(DateOnly.FromDateTime(x.DataTransacao).DayNumber - item.Data.DayNumber)))
                // Fixo cai na data prevista; o banco pode registrar um pouco antes ou depois.
                .Where(x => x.Dias == 0 || (x.Lancamento.LancamentoFixoId is not null && x.Dias <= DiasToleranciaFixo))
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
        => LeitorExtrato.Normalizar(a) == LeitorExtrato.Normalizar(b);

    private HashSet<string> IdentificadoresExistentes(List<ImportacaoItemDTO> itens, int contaId, AuthData auth)
    {
        var identificadores = itens.Select(x => x.Identificador).OfType<string>().Distinct().ToList();
        return identificadores.Count == 0
            ? []
            : _transacaoRepository
                .Query(x => x.UsuarioId == auth.IdUsuario && x.ContaId == contaId
                                                          && x.IdentificadorBanco != null && identificadores.Contains(x.IdentificadorBanco))
                .Select(x => x.IdentificadorBanco!)
                .ToHashSet();
    }

    private Conta BuscarConta(int? id, AuthData auth)
        => _contaRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
           ?? throw new RegraNegocioException(ContaService.MensagemNaoEncontrada);
}
