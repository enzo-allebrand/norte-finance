using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Infrastructure;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Cofrinho: conta que rende um percentual do CDI por dia útil. O valor é bruto (não desconta IR nem IOF); Ajustar
// iguala o saldo ao do banco. O troco é lançado pelo TransacaoService, junto com a despesa.
public class CofrinhoService : ICofrinhoService
{
    public const string DescricaoAjuste = "Ajuste de saldo";
    private const string CategoriaRendimentos = "Rendimentos";

    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly IRepositoryBase<TaxaCdi> _taxaRepository;
    private readonly ITaxaCdiClient _taxaClient;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;
    private readonly ILogErroService _logErroService;

    public CofrinhoService(
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        IRepositoryBase<TaxaCdi> taxaRepository,
        ITaxaCdiClient taxaClient,
        IUnitOfWork unitOfWork,
        ILogService logService,
        ILogErroService logErroService)
    {
        _contaRepository = contaRepository;
        _transacaoRepository = transacaoRepository;
        _categoriaRepository = categoriaRepository;
        _taxaRepository = taxaRepository;
        _taxaClient = taxaClient;
        _unitOfWork = unitOfWork;
        _logService = logService;
        _logErroService = logErroService;
    }

    // Um lançamento por mês, atualizado a cada dia útil: um por dia encheria o extrato.
    public static string IdentificadorRendimento(DateOnly data)
        => $"rendimento {data.Year:0000}-{data.Month:00}";

    public decimal Ajustar(int id, AjustarCofrinhoRequestDTO request, AuthData auth, string? ip)
    {
        if (request.Saldo is not { } saldo || saldo < 0 || !Valores.DentroDoLimite(saldo) || !Valores.TemAteDuasCasas(saldo))
        {
            throw new RegraNegocioException("Informe o saldo que o banco mostra.");
        }

        var hoje = DateOnly.FromDateTime(DateTime.Today);
        var diferenca = 0m;
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            var conta = _contaRepository
                            .Query(x => x.Id == id && x.UsuarioId == auth.IdUsuario && x.Tipo == TipoConta.Cofrinho)
                            .FirstOrDefault()
                        ?? throw new RegraNegocioException("Cofrinho não encontrado.");

            diferenca = saldo - SaldoEm(conta, hoje, Movimentos(conta));
            if (diferenca != 0)
            {
                var agora = DateTime.Now;
                _transacaoRepository.Insert(new Transacao
                {
                    Descricao = DescricaoAjuste,
                    Valor = Math.Abs(diferenca),
                    Tipo = diferenca > 0 ? TipoTransacao.Receita : TipoTransacao.Despesa,
                    DataTransacao = new DateTime(agora.Year, agora.Month, agora.Day, agora.Hour, agora.Minute, agora.Second, DateTimeKind.Unspecified),
                    ContaId = conta.Id,
                    CategoriaId = CategoriaDe(DescricaoAjuste, TipoCategoria.Ambos, auth.IdUsuario),
                    UsuarioId = auth.IdUsuario,
                    DataCriacao = agora
                });
            }

            // O saldo do banco já inclui o rendimento até ontem: o que faltava lançar não entra de novo.
            var ontem = hoje.AddDays(-1);
            if (conta.RendimentoAte < ontem)
            {
                conta.RendimentoAte = ontem;
            }
            conta.RendimentoPendente = 0;
            _contaRepository.Update(conta);
        });

        _logService.InsereLog(auth, $"Ajustou o saldo do cofrinho {id} para {Valores.FormatarReais(saldo)}.", ip);
        return diferenca;
    }

    public async Task<int> Render(DateOnly hoje, CancellationToken cancellationToken)
    {
        var ontem = hoje.AddDays(-1);
        var pendentes = _contaRepository
            .Query(x => x.Tipo == TipoConta.Cofrinho && x.PercentualCdi != null && x.RendimentoAte != null && x.RendimentoAte < ontem)
            .Select(x => new { x.Id, x.UsuarioId, x.RendimentoAte })
            .ToList();
        if (pendentes.Count == 0)
        {
            return 0;
        }

        var taxas = await ObterTaxas(pendentes.Min(x => x.RendimentoAte!.Value).AddDays(1), ontem, cancellationToken);

        var renderam = 0;
        foreach (var pendente in pendentes)
        {
            try
            {
                _unitOfWork.ExecuteExclusivo(pendente.UsuarioId, () =>
                {
                    // Relido dentro da trava: o usuário pode ter alterado ou excluído o cofrinho.
                    var conta = _contaRepository
                        .Query(x => x.Id == pendente.Id && x.PercentualCdi != null && x.RendimentoAte != null)
                        .FirstOrDefault();
                    if (conta is not null && RenderConta(conta, taxas))
                    {
                        renderam++;
                    }
                });
            }
            catch (Exception ex)
            {
                _logErroService.RegistrarInterno(ex, new AuthData(pendente.UsuarioId, TipoUsuario.Usuario));
            }
        }
        return renderam;
    }

    // Aplica cada taxa sobre o saldo do fim do dia dela. Dia ainda sem taxa publicada fica para a próxima passada.
    private bool RenderConta(Conta conta, List<TaxaCdi> taxas)
    {
        var novas = taxas.Where(x => x.Data > conta.RendimentoAte).OrderBy(x => x.Data).ToList();
        if (novas.Count == 0)
        {
            return false;
        }

        var movimentos = Movimentos(conta);
        var porMes = new Dictionary<string, (DateOnly Data, decimal Valor)>();
        foreach (var taxa in novas)
        {
            conta.RendimentoAte = taxa.Data;

            // Antes da data do saldo informado não se sabe quanto havia.
            if (taxa.Data < conta.SaldoDesde)
            {
                continue;
            }

            var saldo = SaldoEm(conta, taxa.Data, movimentos) + porMes.Values.Sum(x => x.Valor);
            if (saldo <= 0)
            {
                continue;
            }

            // Fração de centavo acumula: com saldo baixo, arredondar todo dia zeraria o rendimento.
            var rendimento = saldo * taxa.Valor / 100 * conta.PercentualCdi!.Value / 100 + conta.RendimentoPendente;
            var centavos = Math.Truncate(rendimento * 100) / 100;
            conta.RendimentoPendente = rendimento - centavos;
            if (centavos > 0)
            {
                var mes = IdentificadorRendimento(taxa.Data);
                porMes[mes] = (taxa.Data, porMes.GetValueOrDefault(mes).Valor + centavos);
            }
        }

        foreach (var (mes, (data, valor)) in porMes)
        {
            GravarRendimento(conta, mes, data, valor);
        }
        _contaRepository.Update(conta);
        return porMes.Count > 0;
    }

    private void GravarRendimento(Conta conta, string mes, DateOnly data, decimal valor)
    {
        // O de antes da data do saldo já está no saldo informado: levado para hoje, contaria de novo.
        var desde = (conta.SaldoDesde ?? DateOnly.MinValue).ToDateTime(TimeOnly.MinValue);
        var existente = _transacaoRepository
            .Query(x => x.ContaId == conta.Id && x.IdentificadorBanco == mes && x.DataTransacao >= desde)
            .OrderBy(x => x.Id)
            .FirstOrDefault();
        if (existente is not null)
        {
            existente.Valor += valor;
            existente.DataTransacao = data.ToDateTime(TimeOnly.MinValue);
            _transacaoRepository.Update(existente);
            return;
        }

        _transacaoRepository.Insert(new Transacao
        {
            Descricao = $"Rendimento de {data:MM/yyyy}",
            Valor = valor,
            Tipo = TipoTransacao.Receita,
            DataTransacao = data.ToDateTime(TimeOnly.MinValue),
            ContaId = conta.Id,
            CategoriaId = CategoriaDe(CategoriaRendimentos, TipoCategoria.Receita, conta.UsuarioId),
            UsuarioId = conta.UsuarioId,
            IdentificadorBanco = mes,
            DataCriacao = DateTime.Now
        });
    }

    private async Task<List<TaxaCdi>> ObterTaxas(DateOnly de, DateOnly ate, CancellationToken cancellationToken)
    {
        var salvas = _taxaRepository.Query(x => x.Data >= de && x.Data <= ate).ToList();
        var datas = salvas.Select(x => x.Data).ToHashSet();
        for (var dia = de; dia <= ate; dia = dia.AddDays(1))
        {
            if (datas.Contains(dia) || !CalendarioDiasUteis.EhDiaUtil(dia))
            {
                continue;
            }

            var novas = (await _taxaClient.Buscar(dia, ate, cancellationToken))
                .Where(x => !datas.Contains(x.Data))
                .Select(x => new TaxaCdi { Data = x.Data, Valor = x.Valor })
                .ToList();
            if (novas.Count > 0)
            {
                _taxaRepository.InsertRange(novas);
                salvas.AddRange(novas);
            }
            break;
        }
        return salvas;
    }

    private record Movimento(DateOnly Data, decimal Valor);

    private List<Movimento> Movimentos(Conta conta)
        => _transacaoRepository.Query(x => x.ContaId == conta.Id)
            .Select(x => new { x.DataTransacao, x.Tipo, x.Valor })
            .AsEnumerable()
            .Select(x => new Movimento(DateOnly.FromDateTime(x.DataTransacao), x.Tipo == TipoTransacao.Receita ? x.Valor : -x.Valor))
            .ToList();

    private static decimal SaldoEm(Conta conta, DateOnly dia, List<Movimento> movimentos)
        => conta.SaldoInicial + movimentos
            .Where(x => x.Data <= dia && (conta.SaldoDesde is null || x.Data >= conta.SaldoDesde))
            .Sum(x => x.Valor);

    private int CategoriaDe(string descricao, TipoCategoria tipo, int usuarioId)
    {
        var existente = _categoriaRepository
            .Query(x => x.UsuarioId == usuarioId && (x.Tipo == tipo || x.Tipo == TipoCategoria.Ambos) && x.Descricao.ToLower() == descricao.ToLower())
            .OrderBy(x => x.Id)
            .FirstOrDefault();
        if (existente is not null)
        {
            return existente.Id;
        }

        var nova = new Categoria { Descricao = descricao, Tipo = tipo, UsuarioId = usuarioId };
        _categoriaRepository.Insert(nova);
        return nova.Id;
    }
}
