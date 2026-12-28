using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

public class CategoriaService : ICategoriaService
{
    public const string DescricaoTransferencia = "Transferência";
    public const string MensagemNaoEncontrada = "Categoria não encontrada.";

    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<LancamentoFixo> _fixoRepository;
    private readonly IRepositoryBase<ContaPagar> _contaPagarRepository;
    private readonly IRepositoryBase<Orcamento> _orcamentoRepository;
    private readonly ILogService _logService;

    public CategoriaService(
        IRepositoryBase<Categoria> categoriaRepository,
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<LancamentoFixo> fixoRepository,
        IRepositoryBase<ContaPagar> contaPagarRepository,
        IRepositoryBase<Orcamento> orcamentoRepository,
        ILogService logService)
    {
        _categoriaRepository = categoriaRepository;
        _transacaoRepository = transacaoRepository;
        _fixoRepository = fixoRepository;
        _contaPagarRepository = contaPagarRepository;
        _orcamentoRepository = orcamentoRepository;
        _logService = logService;
    }

    public List<CategoriaDTO> Listar(AuthData auth)
        => _categoriaRepository
            .Query(x => x.UsuarioId == auth.IdUsuario)
            .OrderBy(x => x.Id)
            .AsEnumerable()
            .Select(Mapear)
            .ToList();

    public CategoriaDTO Incluir(CategoriaRequestDTO request, AuthData auth, string? ip)
    {
        var categoria = new Categoria
        {
            Descricao = ValidarDescricao(request.Descricao),
            Tipo = string.IsNullOrWhiteSpace(request.Tipo) ? TipoCategoria.Ambos : ValidarTipo(request.Tipo),
            UsuarioId = auth.IdUsuario
        };

        _categoriaRepository.Insert(categoria);

        _logService.InsereLog(auth, $"Cadastrou a categoria {categoria.Id} ({categoria.Descricao}).", ip);
        return Mapear(categoria);
    }

    public CategoriaDTO Alterar(int id, CategoriaRequestDTO request, AuthData auth, string? ip)
    {
        var categoria = BuscarDoUsuario(id, auth);
        var antes = JsonLog.Serializar(Mapear(categoria));

        categoria.Descricao = ValidarDescricao(request.Descricao);
        if (!string.IsNullOrWhiteSpace(request.Tipo))
        {
            categoria.Tipo = ValidarTipo(request.Tipo);
        }

        // Limite e conta a pagar só existem em categoria que aceita despesa.
        if (categoria.Tipo == TipoCategoria.Receita
            && (_orcamentoRepository.Query(x => x.CategoriaId == id && x.UsuarioId == auth.IdUsuario).Any()
                || _contaPagarRepository.Query(x => x.CategoriaId == id && x.UsuarioId == auth.IdUsuario).Any()))
        {
            throw new RegraNegocioException("Esta categoria tem limite ou conta a pagar e não pode ser só de receita.");
        }

        _categoriaRepository.Update(categoria);

        var dto = Mapear(categoria);
        _logService.InsereLog(auth, $"Alterou a categoria {categoria.Id} ({categoria.Descricao}).", ip,
            antes: antes, depois: JsonLog.Serializar(dto));
        return dto;
    }

    public void Excluir(int id, AuthData auth, string? ip)
    {
        var categoria = BuscarDoUsuario(id, auth);

        if (_transacaoRepository.Query(x => x.CategoriaId == id && x.UsuarioId == auth.IdUsuario).Any())
        {
            throw new RegraNegocioException("Não é possível excluir uma categoria que possui lançamentos vinculados.");
        }

        if (_fixoRepository.Query(x => x.CategoriaId == id && x.UsuarioId == auth.IdUsuario).Any())
        {
            throw new RegraNegocioException("Não é possível excluir uma categoria usada em lançamentos fixos. Altere ou exclua o lançamento fixo antes.");
        }

        if (_contaPagarRepository.Query(x => x.CategoriaId == id && x.UsuarioId == auth.IdUsuario).Any())
        {
            throw new RegraNegocioException("Não é possível excluir uma categoria usada em contas a pagar. Altere ou exclua a conta a pagar antes.");
        }

        _categoriaRepository.Remove(categoria);

        _logService.InsereLog(auth, $"Excluiu a categoria {categoria.Id} ({categoria.Descricao}).", ip,
            antes: JsonLog.Serializar(Mapear(categoria)));
    }

    // Sempre filtra pelo usuário do token: id de categoria de outra pessoa = "não encontrada".
    private Categoria BuscarDoUsuario(int id, AuthData auth)
        => _categoriaRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
           ?? throw new RegraNegocioException(MensagemNaoEncontrada);

    private static string ValidarDescricao(string? descricao)
    {
        var texto = descricao?.Trim() ?? string.Empty;
        if (texto.Length == 0)
        {
            throw new RegraNegocioException("Informe o nome da categoria.");
        }

        if (texto.Length > 150)
        {
            throw new RegraNegocioException("O nome da categoria deve ter no máximo 150 caracteres.");
        }

        return texto;
    }

    private static TipoCategoria ValidarTipo(string? codigo)
        => CodigoTipo.ParaTipoCategoria(codigo)
           ?? throw new RegraNegocioException("Tipo de categoria inválido. Use Receita, Despesa ou Ambos.");

    public static CategoriaDTO Mapear(Categoria categoria)
        => new() { Id = categoria.Id, Descricao = categoria.Descricao, Tipo = categoria.Tipo.ParaCodigo() };
}
