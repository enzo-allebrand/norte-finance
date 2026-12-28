using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

public class ContaPagarService : IContaPagarService
{
    private const int DiasPagasNaLista = 60;

    private readonly IRepositoryBase<ContaPagar> _contaPagarRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly ITransacaoService _transacaoService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;

    public ContaPagarService(
        IRepositoryBase<ContaPagar> contaPagarRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        ITransacaoService transacaoService,
        IUnitOfWork unitOfWork,
        ILogService logService)
    {
        _contaPagarRepository = contaPagarRepository;
        _categoriaRepository = categoriaRepository;
        _transacaoService = transacaoService;
        _unitOfWork = unitOfWork;
        _logService = logService;
    }

    // Todas as pendentes, por vencimento, e depois as pagas recentes.
    public List<ContaPagarDTO> Listar(AuthData auth)
    {
        var hoje = LancamentoFixoService.Hoje();
        var limite = hoje.AddDays(-DiasPagasNaLista);
        return Mapear(_contaPagarRepository
                .Query(x => x.UsuarioId == auth.IdUsuario && (x.TransacaoId == null || x.Vencimento >= limite)), auth, hoje)
            .OrderBy(x => x.Paga)
            .ThenBy(x => x.Paga ? -x.Vencimento.DayNumber : x.Vencimento.DayNumber)
            .ToList();
    }

    public List<ContaPagarDTO> ListarProximas(int dias, AuthData auth)
    {
        var hoje = LancamentoFixoService.Hoje();
        var limite = hoje.AddDays(dias);
        return Mapear(_contaPagarRepository
                .Query(x => x.UsuarioId == auth.IdUsuario && x.TransacaoId == null && x.Vencimento <= limite), auth, hoje)
            .OrderBy(x => x.Vencimento)
            .ToList();
    }

    public void Incluir(ContaPagarRequestDTO request, AuthData auth, string? ip)
    {
        var conta = new ContaPagar { UsuarioId = auth.IdUsuario, DataCriacao = DateTime.Now };
        Aplicar(conta, request, auth);
        _contaPagarRepository.Insert(conta);
        _logService.InsereLog(auth, $"Cadastrou a conta a pagar {conta.Id} ({conta.Descricao}).", ip, depois: JsonLog.Serializar(Resumo(conta)));
    }

    public void Alterar(int id, ContaPagarRequestDTO request, AuthData auth, string? ip)
    {
        var conta = BuscarPendente(id, auth);
        var antes = JsonLog.Serializar(Resumo(conta));
        Aplicar(conta, request, auth);
        _contaPagarRepository.Update(conta);
        _logService.InsereLog(auth, $"Alterou a conta a pagar {conta.Id}.", ip, antes: antes, depois: JsonLog.Serializar(Resumo(conta)));
    }

    public void Excluir(int id, AuthData auth, string? ip)
    {
        var conta = Buscar(id, auth);
        _contaPagarRepository.Remove(conta);
        _logService.InsereLog(auth, $"Excluiu a conta a pagar {conta.Id}.", ip, antes: JsonLog.Serializar(Resumo(conta)));
    }

    public void Pagar(int id, PagarContaRequestDTO request, AuthData auth, string? ip)
    {
        var conta = BuscarPendente(id, auth);
        var data = request.Data ?? LancamentoFixoService.Hoje();

        // Lançamento, baixa e a conta do mês seguinte juntos ou nada.
        _unitOfWork.ExecuteInTransaction(() =>
        {
            var lancamento = _transacaoService.Incluir(new TransacaoRequestDTO
            {
                Descricao = conta.Descricao,
                Valor = request.Valor ?? conta.Valor,
                Tipo = TipoTransacao.Despesa.ParaCodigo(),
                DataTransacao = data.ToDateTime(TimeOnly.FromDateTime(DateTime.Now)),
                ContaId = request.ContaId,
                CategoriaId = conta.CategoriaId
            }, auth, ip);

            var gerarProxima = conta is { Mensal: true, ProximaGerada: false };
            conta.TransacaoId = lancamento.Id;
            conta.ProximaGerada |= gerarProxima;
            _contaPagarRepository.Update(conta);

            if (gerarProxima)
            {
                _contaPagarRepository.Insert(new ContaPagar
                {
                    Descricao = conta.Descricao,
                    Valor = conta.Valor,
                    Vencimento = FaturaService.NoDia(conta.Vencimento.AddMonths(1), conta.DiaVencimento),
                    Mensal = true,
                    DiaVencimento = conta.DiaVencimento,
                    CategoriaId = conta.CategoriaId,
                    UsuarioId = conta.UsuarioId,
                    DataCriacao = DateTime.Now
                });
            }
        });

        _logService.InsereLog(auth, $"Pagou a conta {conta.Id} ({conta.Descricao}). Lançamento {conta.TransacaoId}.", ip);
    }

    private void Aplicar(ContaPagar conta, ContaPagarRequestDTO request, AuthData auth)
    {
        var descricao = request.Descricao?.Trim() ?? string.Empty;
        if (descricao.Length is 0 or > 200)
        {
            throw new RegraNegocioException("Informe a descrição da conta, com até 200 caracteres.");
        }

        if (request.Vencimento is not { Year: >= 1900 and <= 2100 } vencimento)
        {
            throw new RegraNegocioException("Informe um vencimento válido.");
        }

        var categoria = _categoriaRepository.Query(x => x.Id == request.CategoriaId && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
                        ?? throw new RegraNegocioException(CategoriaService.MensagemNaoEncontrada);
        if (!categoria.Tipo.Aceita(TipoTransacao.Despesa))
        {
            throw new RegraNegocioException("Escolha uma categoria de despesa.");
        }

        conta.Descricao = descricao;
        conta.Valor = TransacaoService.ValidarValor(request.Valor);
        if (conta.Vencimento != vencimento)
        {
            conta.Vencimento = vencimento;
            conta.DiaVencimento = vencimento.Day;
        }
        conta.CategoriaId = categoria.Id;
        conta.Mensal = request.Mensal;
    }

    private ContaPagar Buscar(int id, AuthData auth)
        => _contaPagarRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
           ?? throw new RegraNegocioException("Conta a pagar não encontrada.");

    private ContaPagar BuscarPendente(int id, AuthData auth)
        => Buscar(id, auth) is { TransacaoId: null } conta
            ? conta
            : throw new RegraNegocioException("Esta conta já foi paga. Para desfazer, exclua o lançamento no extrato.");

    private List<ContaPagarDTO> Mapear(IQueryable<ContaPagar> query, AuthData auth, DateOnly hoje)
    {
        var contas = query.ToList();
        if (contas.Count == 0)
        {
            return [];
        }

        var categorias = _categoriaRepository.Query(x => x.UsuarioId == auth.IdUsuario).ToDictionary(x => x.Id, x => x.Descricao);
        return contas.Select(x => new ContaPagarDTO
        {
            Id = x.Id,
            Descricao = x.Descricao,
            Valor = x.Valor,
            Vencimento = x.Vencimento,
            Mensal = x.Mensal,
            CategoriaId = x.CategoriaId,
            CategoriaDescricao = categorias.GetValueOrDefault(x.CategoriaId, ""),
            Paga = x.TransacaoId is not null,
            DiasParaVencer = x.Vencimento.DayNumber - hoje.DayNumber
        }).ToList();
    }

    private static object Resumo(ContaPagar x)
        => new { x.Id, x.Descricao, x.Valor, x.Vencimento, x.Mensal, x.CategoriaId };
}
