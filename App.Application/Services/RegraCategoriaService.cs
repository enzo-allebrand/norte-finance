using App.Application.Extratos;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Regras de categoria automática da importação ("contém UBER" = Transporte) e as categorias padrão.
public class RegraCategoriaService : IRegraCategoriaService
{
    public const string MensagemNaoEncontrada = "Regra não encontrada.";
    private const int TamanhoTexto = 100;
    private const int MaximoRegras = 200;

    private readonly IRepositoryBase<RegraCategoria> _regraRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly ITransacaoService _transacaoService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;

    public RegraCategoriaService(
        IRepositoryBase<RegraCategoria> regraRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        ITransacaoService transacaoService,
        IUnitOfWork unitOfWork,
        ILogService logService)
    {
        _regraRepository = regraRepository;
        _categoriaRepository = categoriaRepository;
        _transacaoService = transacaoService;
        _unitOfWork = unitOfWork;
        _logService = logService;
    }

    public RegrasCategoriaDTO Listar(AuthData auth)
    {
        var categorias = Categorias(auth);
        var regras = DoUsuario(auth);
        return new RegrasCategoriaDTO
        {
            Regras = regras.Where(x => x.Texto is not null)
                .OrderBy(x => x.Texto, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => Mapear(x, categorias[x.CategoriaId]))
                .ToList(),
            PadraoDespesaId = Padrao(regras, TipoTransacao.Despesa)?.CategoriaId,
            PadraoReceitaId = Padrao(regras, TipoTransacao.Receita)?.CategoriaId
        };
    }

    public RegraCategoriaDTO Incluir(RegraCategoriaRequestDTO request, AuthData auth, string? ip)
    {
        var regra = new RegraCategoria { UsuarioId = auth.IdUsuario };
        Categoria? categoria = null;
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            if (_regraRepository.Query(x => x.UsuarioId == auth.IdUsuario && x.Texto != null).Count() >= MaximoRegras)
            {
                throw new RegraNegocioException($"O máximo é de {MaximoRegras} regras.");
            }

            categoria = Aplicar(regra, request, auth);
            _regraRepository.Insert(regra);
        });

        _logService.InsereLog(auth, $"Cadastrou a regra de categoria {regra.Id} (\"{regra.Texto}\" = {categoria!.Descricao}).", ip);
        return Mapear(regra, categoria);
    }

    public RegraCategoriaDTO Alterar(int id, RegraCategoriaRequestDTO request, AuthData auth, string? ip)
    {
        RegraCategoria? regra = null;
        Categoria? categoria = null;
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            regra = BuscarDoUsuario(id, auth);
            categoria = Aplicar(regra, request, auth);
            _regraRepository.Update(regra);
        });

        _logService.InsereLog(auth, $"Alterou a regra de categoria {id} (\"{regra!.Texto}\" = {categoria!.Descricao}).", ip);
        return Mapear(regra, categoria);
    }

    public void Excluir(int id, AuthData auth, string? ip)
    {
        var regra = BuscarDoUsuario(id, auth);
        _regraRepository.Remove(regra);
        _logService.InsereLog(auth, $"Excluiu a regra de categoria {id} (\"{regra.Texto}\").", ip);
    }

    public void SalvarPadrao(CategoriasPadraoRequestDTO request, AuthData auth, string? ip)
    {
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            var regras = DoUsuario(auth);
            GravarPadrao(regras, TipoTransacao.Despesa, request.PadraoDespesaId, auth);
            GravarPadrao(regras, TipoTransacao.Receita, request.PadraoReceitaId, auth);
        });
        _logService.InsereLog(auth, "Alterou as categorias padrão da importação.", ip);
    }

    public void Categorizar(List<ImportacaoItemDTO> itens, AuthData auth)
    {
        var categorias = Categorias(auth);
        var regras = DoUsuario(auth);

        // A mais específica primeiro: "uber eats" ganha de "uber".
        var porTexto = regras.Where(x => x.Texto is not null)
            .Select(x => (Texto: LeituraExtrato.Normalizar(x.Texto!), x.CategoriaId))
            .OrderByDescending(x => x.Texto.Length)
            .ToList();
        var usadas = _transacaoService.Sugestoes(auth)
            .GroupBy(x => (x.Tipo, LeituraExtrato.Normalizar(x.Descricao)))
            .ToDictionary(g => g.Key, g => g.First().CategoriaId);

        foreach (var item in itens)
        {
            if (CodigoTipo.ParaTipoTransacao(item.Tipo) is not { } tipo)
            {
                continue;
            }

            var descricao = LeituraExtrato.Normalizar(item.Descricao);
            // Regra de categoria que não aceita o tipo não vale: "uber" de despesa não categoriza um estorno.
            var regra = porTexto.FirstOrDefault(x => descricao.Contains(x.Texto, StringComparison.Ordinal) && Aceita(x.CategoriaId, tipo));
            if (regra.Texto is not null)
            {
                item.CategoriaId = regra.CategoriaId;
            }
            else if (usadas.TryGetValue((item.Tipo, descricao), out var categoria))
            {
                item.CategoriaId = categoria;
            }
            else if (Padrao(regras, tipo) is { } padrao && Aceita(padrao.CategoriaId, tipo))
            {
                item.CategoriaId = padrao.CategoriaId;
                item.CategoriaPadrao = true;
            }
        }

        bool Aceita(int categoriaId, TipoTransacao tipo) => categorias[categoriaId].Tipo.Aceita(tipo);
    }

    private Categoria Aplicar(RegraCategoria regra, RegraCategoriaRequestDTO request, AuthData auth)
    {
        var texto = request.Texto?.Trim() ?? string.Empty;
        if (texto.Length is < 2 or > TamanhoTexto)
        {
            throw new RegraNegocioException($"Informe um texto de 2 a {TamanhoTexto} caracteres.");
        }

        var normalizado = LeituraExtrato.Normalizar(texto);
        if (DoUsuario(auth).Any(x => x.Id != regra.Id && x.Texto is not null && LeituraExtrato.Normalizar(x.Texto) == normalizado))
        {
            throw new RegraNegocioException($"Já existe uma regra para \"{texto}\".");
        }

        var categoria = BuscarCategoria(request.CategoriaId, auth);
        regra.Texto = texto;
        regra.CategoriaId = categoria.Id;
        return categoria;
    }

    private void GravarPadrao(List<RegraCategoria> regras, TipoTransacao tipo, int? categoriaId, AuthData auth)
    {
        var atual = Padrao(regras, tipo);
        if (categoriaId is null)
        {
            if (atual is not null)
            {
                _regraRepository.Remove(atual);
            }
            return;
        }

        var categoria = BuscarCategoria(categoriaId, auth);
        if (!categoria.Tipo.Aceita(tipo))
        {
            throw new RegraNegocioException($"A categoria \"{categoria.Descricao}\" não aceita {(tipo == TipoTransacao.Despesa ? "despesa" : "receita")}.");
        }

        if (atual is null)
        {
            _regraRepository.Insert(new RegraCategoria { UsuarioId = auth.IdUsuario, TipoPadrao = tipo, CategoriaId = categoria.Id });
            return;
        }

        atual.CategoriaId = categoria.Id;
        _regraRepository.Update(atual);
    }

    private static RegraCategoria? Padrao(List<RegraCategoria> regras, TipoTransacao tipo)
        => regras.FirstOrDefault(x => x.Texto is null && x.TipoPadrao == tipo);

    private List<RegraCategoria> DoUsuario(AuthData auth)
        => _regraRepository.Query(x => x.UsuarioId == auth.IdUsuario).ToList();

    private Dictionary<int, Categoria> Categorias(AuthData auth)
        => _categoriaRepository.Query(x => x.UsuarioId == auth.IdUsuario).ToDictionary(x => x.Id);

    private Categoria BuscarCategoria(int? id, AuthData auth)
        => _categoriaRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
           ?? throw new RegraNegocioException(CategoriaService.MensagemNaoEncontrada);

    // Sempre filtra pelo usuário do token. As categorias padrão não são editadas por aqui.
    private RegraCategoria BuscarDoUsuario(int id, AuthData auth)
        => _regraRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario && x.Texto != null).FirstOrDefault()
           ?? throw new RegraNegocioException(MensagemNaoEncontrada);

    private static RegraCategoriaDTO Mapear(RegraCategoria x, Categoria categoria)
        => new() { Id = x.Id, Texto = x.Texto!, CategoriaId = x.CategoriaId, CategoriaDescricao = categoria.Descricao };
}
