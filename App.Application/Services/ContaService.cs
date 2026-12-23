using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

public class ContaService : IContaService
{
    public const string MensagemNaoEncontrada = "Conta não encontrada.";

    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<LancamentoFixo> _fixoRepository;
    private readonly ITransacaoService _transacaoService;
    private readonly ILogService _logService;

    public ContaService(
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<LancamentoFixo> fixoRepository,
        ITransacaoService transacaoService,
        ILogService logService)
    {
        _contaRepository = contaRepository;
        _transacaoRepository = transacaoRepository;
        _fixoRepository = fixoRepository;
        _transacaoService = transacaoService;
        _logService = logService;
    }

    public List<ContaSaldoDTO> Listar(AuthData auth)
        => Listar(auth, _transacaoService.AgregarSaldos(auth.IdUsuario));

    public List<ContaSaldoDTO> Listar(AuthData auth, IReadOnlyCollection<SaldoAgregadoDTO> agregados)
        => _contaRepository
            .Query(x => x.UsuarioId == auth.IdUsuario)
            .OrderBy(x => x.Id)
            .AsEnumerable()
            .Select(conta => MontarSaldo(conta, agregados))
            .ToList();

    public ContaSaldoDTO Incluir(ContaRequestDTO request, AuthData auth, string? ip)
    {
        var conta = new Conta
        {
            Descricao = ValidarDescricao(request.Descricao),
            SaldoInicial = ValidarSaldo(request.SaldoInicial ?? 0m),
            UsuarioId = auth.IdUsuario,
            DataCriacao = DateTime.Now
        };

        _contaRepository.Insert(conta);

        _logService.InsereLog(auth, $"Cadastrou a conta {conta.Id} ({conta.Descricao}).", ip,
            depois: JsonLog.Serializar(Resumo(conta)));
        return MontarSaldo(conta, []);
    }

    public ContaSaldoDTO Alterar(int id, ContaRequestDTO request, AuthData auth, string? ip)
    {
        var conta = BuscarDoUsuario(id, auth);
        var antes = JsonLog.Serializar(Resumo(conta));

        conta.Descricao = ValidarDescricao(request.Descricao);
        if (request.SaldoInicial.HasValue)
        {
            conta.SaldoInicial = ValidarSaldo(request.SaldoInicial.Value);
        }

        _contaRepository.Update(conta);

        _logService.InsereLog(auth, $"Alterou a conta {conta.Id} ({conta.Descricao}).", ip,
            antes: antes, depois: JsonLog.Serializar(Resumo(conta)));
        return MontarSaldo(conta, _transacaoService.AgregarSaldos(auth.IdUsuario));
    }

    public void Excluir(int id, AuthData auth, string? ip)
    {
        var conta = BuscarDoUsuario(id, auth);

        if (_transacaoRepository.Query(x => x.ContaId == id && x.UsuarioId == auth.IdUsuario).Any())
        {
            throw new RegraNegocioException("Não é possível excluir uma conta que possui lançamentos vinculados.");
        }

        if (_fixoRepository.Query(x => x.ContaId == id && x.UsuarioId == auth.IdUsuario).Any())
        {
            throw new RegraNegocioException("Não é possível excluir uma conta usada em lançamentos fixos. Altere ou exclua o lançamento fixo antes.");
        }

        _contaRepository.Remove(conta);

        _logService.InsereLog(auth, $"Excluiu a conta {conta.Id} ({conta.Descricao}).", ip,
            antes: JsonLog.Serializar(Resumo(conta)));
    }

    // Saldo atual = inicial + receitas - despesas da conta (transferências incluídas).
    public static ContaSaldoDTO MontarSaldo(Conta conta, IEnumerable<SaldoAgregadoDTO> agregados)
    {
        var daConta = agregados.Where(x => x.ContaId == conta.Id).ToList();
        var receitas = daConta.Where(x => x.Tipo == TipoTransacao.Receita).Sum(x => x.Total);
        var despesas = daConta.Where(x => x.Tipo == TipoTransacao.Despesa).Sum(x => x.Total);

        return new ContaSaldoDTO
        {
            Id = conta.Id,
            Descricao = conta.Descricao,
            SaldoInicial = conta.SaldoInicial,
            TotalReceitas = receitas,
            TotalDespesas = despesas,
            SaldoAtual = conta.SaldoInicial + receitas - despesas
        };
    }

    // Sempre filtra pelo usuário do token: id de conta de outra pessoa = "não encontrada".
    private Conta BuscarDoUsuario(int id, AuthData auth)
        => _contaRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
           ?? throw new RegraNegocioException(MensagemNaoEncontrada);

    private static object Resumo(Conta conta)
        => new { conta.Id, conta.Descricao, conta.SaldoInicial };

    private static string ValidarDescricao(string? descricao)
    {
        var texto = descricao?.Trim() ?? string.Empty;
        if (texto.Length == 0)
        {
            throw new RegraNegocioException("Informe o nome da conta.");
        }

        if (texto.Length > 150)
        {
            throw new RegraNegocioException("O nome da conta deve ter no máximo 150 caracteres.");
        }

        return texto;
    }

    private static decimal ValidarSaldo(decimal saldo)
    {
        if (!Valores.DentroDoLimite(saldo))
        {
            throw new RegraNegocioException("O saldo inicial está acima do limite permitido.");
        }

        if (!Valores.TemAteDuasCasas(saldo))
        {
            throw new RegraNegocioException("O saldo inicial deve ter no máximo 2 casas decimais.");
        }

        return saldo;
    }
}
