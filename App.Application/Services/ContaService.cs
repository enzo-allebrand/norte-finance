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
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;

    public ContaService(
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<LancamentoFixo> fixoRepository,
        ITransacaoService transacaoService,
        IUnitOfWork unitOfWork,
        ILogService logService)
    {
        _contaRepository = contaRepository;
        _transacaoRepository = transacaoRepository;
        _fixoRepository = fixoRepository;
        _transacaoService = transacaoService;
        _unitOfWork = unitOfWork;
        _logService = logService;
    }

    public List<ContaSaldoDTO> Listar(AuthData auth)
        => Listar(auth, _transacaoService.AgregarSaldos(auth.IdUsuario));

    public List<ContaSaldoDTO> Listar(AuthData auth, IReadOnlyCollection<SaldoAgregadoDTO> agregados)
    {
        var contas = _contaRepository
            .Query(x => x.UsuarioId == auth.IdUsuario)
            .OrderBy(x => x.Id)
            .AsEnumerable()
            .Select(conta => MontarSaldo(conta, agregados))
            .ToList();

        if (contas.Any(x => x.Cofrinho))
        {
            var mes = CofrinhoService.IdentificadorRendimento(DateOnly.FromDateTime(DateTime.Today));
            var rendimentos = _transacaoRepository
                .Query(x => x.UsuarioId == auth.IdUsuario && x.IdentificadorBanco == mes)
                .Select(x => new { x.ContaId, x.Valor })
                .ToList();
            foreach (var cofrinho in contas.Where(x => x.Cofrinho))
            {
                cofrinho.RendimentoMes = rendimentos.Where(x => x.ContaId == cofrinho.Id).Sum(x => x.Valor);
            }
        }
        return contas;
    }

    public ContaSaldoDTO Incluir(ContaRequestDTO request, AuthData auth, string? ip)
    {
        if (request is { Cartao: true, Cofrinho: true })
        {
            throw new RegraNegocioException("Escolha um só tipo de conta.");
        }

        var conta = new Conta
        {
            Descricao = ValidarDescricao(request.Descricao),
            // O que já se deve no cartão entra como despesa, para cair na fatura certa.
            SaldoInicial = request.Cartao ? 0m : ValidarSaldo(request.SaldoInicial ?? 0m),
            SaldoDesde = request.Cartao ? null : ValidarSaldoDesde(request.SaldoDesde),
            Tipo = request.Cartao ? TipoConta.Cartao : request.Cofrinho ? TipoConta.Cofrinho : TipoConta.Conta,
            UsuarioId = auth.IdUsuario,
            DataCriacao = DateTime.Now
        };
        AplicarCartao(conta, request);
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            AplicarCofrinho(conta, request, auth);
            _contaRepository.Insert(conta);
        });

        _logService.InsereLog(auth, $"Cadastrou a conta {conta.Id} ({conta.Descricao}).", ip,
            depois: JsonLog.Serializar(Resumo(conta)));
        return MontarSaldo(conta, []);
    }

    public ContaSaldoDTO Alterar(int id, ContaRequestDTO request, AuthData auth, string? ip)
    {
        Conta conta = null!;
        string? antes = null;

        // Exclusivo: a rotina do cofrinho grava na mesma linha.
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            conta = BuscarDoUsuario(id, auth);
            antes = JsonLog.Serializar(Resumo(conta));

            conta.Descricao = ValidarDescricao(request.Descricao);
            AplicarCartao(conta, request);
            AplicarCofrinho(conta, request, auth);
            if (request.SaldoInicial.HasValue && conta.Tipo != TipoConta.Cartao)
            {
                conta.SaldoInicial = ValidarSaldo(request.SaldoInicial.Value);
                conta.SaldoDesde = ValidarSaldoDesde(request.SaldoDesde);
            }

            _contaRepository.Update(conta);
        });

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

    // Saldo atual = inicial + receitas - despesas da conta, de SaldoDesde até hoje (transferências incluídas). No cartão entram também
    // as próximas parcelas: a compra inteira já ocupa o limite.
    public static ContaSaldoDTO MontarSaldo(Conta conta, IEnumerable<SaldoAgregadoDTO> agregados)
    {
        var daConta = agregados.Where(x => x.ContaId == conta.Id && !x.AntesDoSaldo && (!x.Futuro || conta.Tipo == TipoConta.Cartao)).ToList();
        var receitas = daConta.Where(x => x.Tipo == TipoTransacao.Receita).Sum(x => x.Total);
        var despesas = daConta.Where(x => x.Tipo == TipoTransacao.Despesa).Sum(x => x.Total);
        var saldo = conta.SaldoInicial + receitas - despesas;

        return new ContaSaldoDTO
        {
            Id = conta.Id,
            Descricao = conta.Descricao,
            SaldoInicial = conta.SaldoInicial,
            SaldoDesde = conta.SaldoDesde,
            TotalReceitas = receitas,
            TotalDespesas = despesas,
            SaldoAtual = saldo,
            Cartao = conta.Tipo == TipoConta.Cartao,
            Limite = conta.Limite,
            LimiteDisponivel = conta.Limite + saldo,
            DiaFechamento = conta.DiaFechamento,
            DiaVencimento = conta.DiaVencimento,
            Cofrinho = conta.Tipo == TipoConta.Cofrinho,
            PercentualCdi = conta.PercentualCdi,
            TrocoContaId = conta.TrocoContaId,
            TrocoMultiplicador = conta.TrocoMultiplicador
        };
    }

    // Sempre filtra pelo usuário do token: id de conta de outra pessoa = "não encontrada".
    private Conta BuscarDoUsuario(int id, AuthData auth)
        => _contaRepository.Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario).FirstOrDefault()
           ?? throw new RegraNegocioException(MensagemNaoEncontrada);

    private static object Resumo(Conta conta)
        => new { conta.Id, conta.Descricao, conta.SaldoInicial, conta.SaldoDesde, Tipo = conta.Tipo.ToString(), conta.Limite, conta.DiaFechamento, conta.DiaVencimento, conta.PercentualCdi, conta.TrocoContaId, conta.TrocoMultiplicador };

    // Dinheiro só entra e sai do cofrinho por transferência.
    public static void RecusarCofrinho(Conta conta)
    {
        if (conta.Tipo == TipoConta.Cofrinho)
        {
            throw new RegraNegocioException("Cofrinho não recebe lançamento direto. Transfira o dinheiro entre ele e a conta.");
        }
    }

    private void AplicarCofrinho(Conta conta, ContaRequestDTO request, AuthData auth)
    {
        if (conta.Tipo != TipoConta.Cofrinho)
        {
            return;
        }

        if (request.PercentualCdi is <= 0 or > 1000 || !Valores.TemAteDuasCasas(request.PercentualCdi ?? 0m))
        {
            throw new RegraNegocioException("Informe um percentual do CDI entre 0,01 e 1000.");
        }

        if (request.TrocoContaId is { } trocoContaId)
        {
            if (BuscarDoUsuario(trocoContaId, auth).Tipo != TipoConta.Conta)
            {
                throw new RegraNegocioException("O troco só pode vir de uma conta comum.");
            }

            if (request.TrocoMultiplicador is not (>= 1 and <= Troco.MaximoMultiplicador))
            {
                throw new RegraNegocioException($"Escolha guardar de 1 a {Troco.MaximoMultiplicador} vezes o troco.");
            }

            if (_contaRepository.Query(x => x.UsuarioId == auth.IdUsuario && x.TrocoContaId == trocoContaId && x.Id != conta.Id).Any())
            {
                throw new RegraNegocioException("Esta conta já guarda o troco em outro cofrinho.");
            }
        }

        // Começa a render hoje: o que passou sem percentual não é lançado depois.
        if (request.PercentualCdi is not null && conta.PercentualCdi is null)
        {
            conta.RendimentoAte = DateOnly.FromDateTime(DateTime.Today).AddDays(-1);
            conta.RendimentoPendente = 0;
        }

        conta.PercentualCdi = request.PercentualCdi;
        conta.TrocoContaId = request.TrocoContaId;
        conta.TrocoMultiplicador = request.TrocoContaId is null ? null : request.TrocoMultiplicador;
    }

    private static void AplicarCartao(Conta conta, ContaRequestDTO request)
    {
        if (conta.Tipo != TipoConta.Cartao)
        {
            return;
        }

        if (request.DiaFechamento is not (>= 1 and <= 31) || request.DiaVencimento is not (>= 1 and <= 31))
        {
            throw new RegraNegocioException("Informe os dias de fechamento e de vencimento da fatura (1 a 31).");
        }

        if (request.DiaFechamento == request.DiaVencimento)
        {
            throw new RegraNegocioException("O vencimento da fatura não pode ser no dia do fechamento.");
        }

        if (request.Limite is < 0 || !Valores.DentroDoLimite(request.Limite ?? 0m) || !Valores.TemAteDuasCasas(request.Limite ?? 0m))
        {
            throw new RegraNegocioException("Informe um limite válido para o cartão.");
        }

        conta.Limite = request.Limite;
        conta.DiaFechamento = request.DiaFechamento;
        conta.DiaVencimento = request.DiaVencimento;
    }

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

    // Um dia de folga: a data vem do relógio de quem usa.
    private static DateOnly? ValidarSaldoDesde(DateOnly? data)
        => data is null || (data.Value.Year >= 1900 && data <= DateOnly.FromDateTime(DateTime.Today).AddDays(1))
            ? data
            : throw new RegraNegocioException("A data do saldo não pode ser futura.");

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
