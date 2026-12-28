using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

public class OrcamentoService : IOrcamentoService
{
    public const decimal PercentualAlerta = 80m;

    private readonly IRepositoryBase<Orcamento> _orcamentoRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly ILogService _logService;

    public OrcamentoService(
        IRepositoryBase<Orcamento> orcamentoRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        IRepositoryBase<Transacao> transacaoRepository,
        ILogService logService)
    {
        _orcamentoRepository = orcamentoRepository;
        _categoriaRepository = categoriaRepository;
        _transacaoRepository = transacaoRepository;
        _logService = logService;
    }

    // Limites com o gasto do mês atual inteiro (parcela que ainda vai cair no mês já conta).
    public List<OrcamentoDTO> Listar(AuthData auth)
    {
        var orcamentos = _orcamentoRepository.Query(x => x.UsuarioId == auth.IdUsuario).ToList();
        if (orcamentos.Count == 0)
        {
            return [];
        }

        var hoje = DateTime.Today;
        var inicio = new DateTime(hoje.Year, hoje.Month, 1);
        var fim = inicio.AddMonths(1);
        var gastos = _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario && x.Tipo == TipoTransacao.Despesa && x.TransferenciaId == null
                        && x.DataTransacao >= inicio && x.DataTransacao < fim)
            .GroupBy(x => x.CategoriaId)
            .Select(g => new { g.Key, Total = g.Sum(x => x.Valor) })
            .ToDictionary(x => x.Key, x => x.Total);
        var categorias = _categoriaRepository.Query(x => x.UsuarioId == auth.IdUsuario).ToDictionary(x => x.Id, x => x.Descricao);

        return orcamentos
            .Select(x =>
            {
                var gasto = gastos.GetValueOrDefault(x.CategoriaId);
                return new OrcamentoDTO
                {
                    Id = x.Id,
                    CategoriaId = x.CategoriaId,
                    CategoriaDescricao = categorias.GetValueOrDefault(x.CategoriaId, ""),
                    Valor = x.Valor,
                    Gasto = gasto,
                    Percentual = decimal.Round(gasto / x.Valor * 100, 1)
                };
            })
            .OrderByDescending(x => x.Percentual)
            .ToList();
    }

    public void Salvar(OrcamentoRequestDTO request, AuthData auth, string? ip)
    {
        var categoria = _categoriaRepository.Query(x => x.Id == request.CategoriaId && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
                        ?? throw new RegraNegocioException(CategoriaService.MensagemNaoEncontrada);
        if (!categoria.Tipo.Aceita(TipoTransacao.Despesa))
        {
            throw new RegraNegocioException("O limite só vale para categorias de despesa.");
        }

        var valor = TransacaoService.ValidarValor(request.Valor);
        var orcamento = _orcamentoRepository.Query(x => x.UsuarioId == auth.IdUsuario && x.CategoriaId == categoria.Id).FirstOrDefault();
        if (orcamento is null)
        {
            _orcamentoRepository.Insert(new Orcamento { Valor = valor, CategoriaId = categoria.Id, UsuarioId = auth.IdUsuario });
        }
        else
        {
            orcamento.Valor = valor;
            _orcamentoRepository.Update(orcamento);
        }

        _logService.InsereLog(auth, $"Definiu o limite de {categoria.Descricao} em {Valores.FormatarReais(valor)}.", ip);
    }

    public void Excluir(int id, AuthData auth, string? ip)
    {
        var orcamento = _orcamentoRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
                        ?? throw new RegraNegocioException("Limite não encontrado.");
        _orcamentoRepository.Remove(orcamento);
        _logService.InsereLog(auth, $"Removeu o limite da categoria {orcamento.CategoriaId}.", ip);
    }
}
