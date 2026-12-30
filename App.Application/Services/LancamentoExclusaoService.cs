using App.Common;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Exclusão de lançamentos e o "Desfazer".
public class LancamentoExclusaoService : ILancamentoExclusaoService
{
    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly IRepositoryBase<LancamentoFixo> _fixoRepository;
    private readonly IRepositoryBase<ContaPagar> _contaPagarRepository;
    private readonly LancamentosExcluidos _excluidos;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;

    public LancamentoExclusaoService(
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        IRepositoryBase<LancamentoFixo> fixoRepository,
        IRepositoryBase<ContaPagar> contaPagarRepository,
        LancamentosExcluidos excluidos,
        IUnitOfWork unitOfWork,
        ILogService logService)
    {
        _transacaoRepository = transacaoRepository;
        _contaRepository = contaRepository;
        _categoriaRepository = categoriaRepository;
        _fixoRepository = fixoRepository;
        _contaPagarRepository = contaPagarRepository;
        _excluidos = excluidos;
        _unitOfWork = unitOfWork;
        _logService = logService;
    }

    public Guid Excluir(int id, bool excluirPar, AuthData auth, string? ip)
    {
        List<Transacao> lancamentos = [];
        Dictionary<int, int> contasPagas = [];
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            lancamentos = BuscarJuntos(id, excluirPar, auth);

            // Excluir o lançamento devolve a conta a pagar para pendente (FK): guarda o vínculo antes.
            var ids = lancamentos.Select(x => x.Id).ToList();
            contasPagas = _contaPagarRepository
                .Query(x => x.UsuarioId == auth.IdUsuario && x.TransacaoId != null && ids.Contains(x.TransacaoId.Value))
                .ToDictionary(x => x.Id, x => x.TransacaoId!.Value);

            // Ao remover a despesa, o EF zera em memória o vínculo do troco com ela: o Desfazer precisa dele.
            var trocos = lancamentos.Where(x => x.TrocoDeId is not null).Select(x => (Lancamento: x, x.TrocoDeId)).ToList();
            _transacaoRepository.RemoveRange(lancamentos);
            trocos.ForEach(x => x.Lancamento.TrocoDeId = x.TrocoDeId);
        });

        _logService.InsereLog(auth, Descrever(lancamentos, excluirPar), ip,
            antes: JsonLog.Serializar(lancamentos.Select(TransacaoService.Resumo)));
        return _excluidos.Guardar(auth.IdUsuario, lancamentos, contasPagas);
    }

    public void Desfazer(Guid codigo, AuthData auth, string? ip)
    {
        List<Transacao> lancamentos = [];

        // Exclusivo: dois cliques em Desfazer não gravam em dobro.
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            var exclusao = _excluidos.Buscar(auth.IdUsuario, codigo)
                           ?? throw new RegraNegocioException("Não é mais possível desfazer esta exclusão.");
            lancamentos = exclusao.Lancamentos;
            ValidarContasECategorias(lancamentos, auth);

            var contasPagar = _contaPagarRepository
                .Query(x => x.UsuarioId == auth.IdUsuario && exclusao.ContasPagas.Keys.Contains(x.Id))
                .ToList();
            if (contasPagar.Any(x => x.TransacaoId is not null))
            {
                throw new RegraNegocioException("Não é possível desfazer: a conta a pagar deste lançamento já foi paga de novo.");
            }

            // Só o troco foi excluído, e a despesa dele depois: volta como transferência comum.
            foreach (var troco in lancamentos.Where(x => x.TrocoDeId is { } id && lancamentos.All(l => l.Id != id)))
            {
                if (!_transacaoRepository.Query(x => x.Id == troco.TrocoDeId && x.UsuarioId == auth.IdUsuario).Any())
                {
                    troco.TrocoDeId = null;
                }
            }

            foreach (var lancamento in lancamentos.Where(x => x.LancamentoFixoId is not null))
            {
                // O fixo pode ter sido excluído depois: o lançamento volta sem o vínculo, como ficaria no extrato.
                if (!_fixoRepository.Query(x => x.Id == lancamento.LancamentoFixoId && x.UsuarioId == auth.IdUsuario).Any())
                {
                    lancamento.LancamentoFixoId = null;
                }
            }

            // Voltam com o mesmo Id (a coluna aceita valor informado): a ordem no extrato e o histórico continuam os mesmos.
            _transacaoRepository.InsertRange(lancamentos);
            foreach (var conta in contasPagar)
            {
                conta.TransacaoId = exclusao.ContasPagas[conta.Id];
                _contaPagarRepository.Update(conta);
            }
            _excluidos.Descartar(auth.IdUsuario, exclusao);
        });

        _logService.InsereLog(auth, $"Desfez a exclusão dos lançamentos {string.Join(", ", lancamentos.Select(x => x.Id))}.", ip,
            depois: JsonLog.Serializar(lancamentos.Select(TransacaoService.Resumo)));
    }

    // O lançamento e os que saem com ele: a outra ponta da transferência, as demais parcelas ou o troco dela no cofrinho.
    private List<Transacao> BuscarJuntos(int id, bool excluirPar, AuthData auth)
    {
        var transacao = _transacaoRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
                        ?? throw new RegraNegocioException(TransacaoService.MensagemNaoEncontrada);

        if (excluirPar && transacao.TransferenciaId is { } transferenciaId)
        {
            return _transacaoRepository.Query(x => x.TransferenciaId == transferenciaId && x.UsuarioId == auth.IdUsuario).ToList();
        }

        return transacao.ParcelamentoId is { } parcelamentoId
            ? _transacaoRepository.Query(x => x.ParcelamentoId == parcelamentoId && x.UsuarioId == auth.IdUsuario).ToList()
            // A despesa primeiro: o troco guardado no cofrinho aponta para ela.
            : [transacao, .. _transacaoRepository.Query(x => x.TrocoDeId == id && x.UsuarioId == auth.IdUsuario).ToList()];
    }

    private void ValidarContasECategorias(List<Transacao> lancamentos, AuthData auth)
    {
        var contas = lancamentos.Select(x => x.ContaId).Distinct().ToList();
        var categorias = lancamentos.Select(x => x.CategoriaId).Distinct().ToList();
        if (_contaRepository.Query(x => x.UsuarioId == auth.IdUsuario && contas.Contains(x.Id)).Count() != contas.Count
            || _categoriaRepository.Query(x => x.UsuarioId == auth.IdUsuario && categorias.Contains(x.Id)).Count() != categorias.Count)
        {
            throw new RegraNegocioException("Não é possível desfazer: a conta ou a categoria do lançamento não existe mais.");
        }
    }

    private static string Descrever(List<Transacao> lancamentos, bool excluirPar)
    {
        var primeiro = lancamentos[0];
        if (excluirPar && primeiro.TransferenciaId is { } transferenciaId)
        {
            return $"Excluiu a transferência {transferenciaId} (lançamentos {string.Join(", ", lancamentos.Select(x => x.Id))}).";
        }

        return primeiro.ParcelamentoId is { } parcelamentoId
            ? $"Excluiu a compra parcelada {parcelamentoId} ({lancamentos.Count} parcelas)."
            : $"Excluiu o lançamento {primeiro.Id}.";
    }
}
