using System.Globalization;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Infrastructure;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Lembrete diário de registrar os gastos, por Web Push. Sai todo dia no horário escolhido. Com LembrarSempre
// desligado, o dia já registrado só recebe aviso se houver conta a pagar.
public class LembreteService : ILembreteService
{
    public static readonly TimeOnly HorarioPadrao = new(20, 0);

    // Antecedência do aviso de conta a pagar, além do dia do vencimento e das vencidas.
    private static readonly int[] DiasDeAviso = [5, 3, 1];
    private const string MensagemIndisponivel = "As notificações não estão disponíveis neste servidor.";
    private const int MaximoAparelhos = 10;

    private readonly IRepositoryBase<LembreteConfiguracao> _configuracaoRepository;
    private readonly IRepositoryBase<InscricaoPush> _inscricaoRepository;
    private readonly IRepositoryBase<DiaSemGasto> _diaSemGastoRepository;
    private readonly IRepositoryBase<ContaPagar> _contaPagarRepository;
    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IPushSender _pushSender;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;
    private readonly ILogErroService _logErroService;

    public LembreteService(
        IRepositoryBase<LembreteConfiguracao> configuracaoRepository,
        IRepositoryBase<InscricaoPush> inscricaoRepository,
        IRepositoryBase<DiaSemGasto> diaSemGastoRepository,
        IRepositoryBase<ContaPagar> contaPagarRepository,
        IRepositoryBase<Transacao> transacaoRepository,
        IPushSender pushSender,
        IUnitOfWork unitOfWork,
        ILogService logService,
        ILogErroService logErroService)
    {
        _configuracaoRepository = configuracaoRepository;
        _inscricaoRepository = inscricaoRepository;
        _diaSemGastoRepository = diaSemGastoRepository;
        _contaPagarRepository = contaPagarRepository;
        _transacaoRepository = transacaoRepository;
        _pushSender = pushSender;
        _unitOfWork = unitOfWork;
        _logService = logService;
        _logErroService = logErroService;
    }

    public LembreteDTO Obter(AuthData auth)
    {
        var configuracao = BuscarConfiguracao(auth.IdUsuario);
        return new LembreteDTO
        {
            Disponivel = _pushSender.Configurado,
            ChavePublica = _pushSender.ChavePublica,
            Ativo = configuracao?.Ativo ?? false,
            LembrarSempre = configuracao?.LembrarSempre ?? true,
            Horario = (configuracao?.Horario ?? HorarioPadrao).ToString("HH:mm", CultureInfo.InvariantCulture),
            Endpoints = _inscricaoRepository.Query(x => x.UsuarioId == auth.IdUsuario).Select(x => x.Endpoint).ToList()
        };
    }

    public LembreteDTO Salvar(LembreteRequestDTO request, AuthData auth, string? ip)
    {
        if (!TimeOnly.TryParseExact(request.Horario, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var horario))
        {
            throw new RegraNegocioException("Informe um horário válido para o lembrete.");
        }

        GravarConfiguracao(BuscarConfiguracao(auth.IdUsuario), request.Ativo, horario, request.LembrarSempre, auth, DateTime.Now);

        _logService.InsereLog(auth, request.Ativo
            ? $"Ligou o lembrete diário às {horario:HH\\:mm}{(request.LembrarSempre ? "" : ", só em dia sem lançamentos")}."
            : "Desligou o lembrete diário.", ip);
        return Obter(auth);
    }

    public LembreteDTO InscreverAparelho(InscricaoPushRequestDTO request, AuthData auth, string? ip)
    {
        if (!_pushSender.Configurado)
        {
            throw new RegraNegocioException(MensagemIndisponivel);
        }

        InscricaoPushValidador.Validar(request);

        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            // Sem filtro por usuário de propósito: o endpoint é do navegador e só ele o conhece. Quem ativa agora
            // passa a ser o dono (o dono anterior não pode continuar recebendo aqui).
            var existente = _inscricaoRepository.Query(x => x.Endpoint == request.Endpoint).FirstOrDefault();
            if (existente?.UsuarioId != auth.IdUsuario
                && _inscricaoRepository.Query(x => x.UsuarioId == auth.IdUsuario).Count() >= MaximoAparelhos)
            {
                throw new RegraNegocioException($"Limite de {MaximoAparelhos} aparelhos atingido. Desative as notificações em algum deles.");
            }

            var inscricao = existente ?? new InscricaoPush { Endpoint = request.Endpoint!, DataCriacao = DateTime.Now };
            inscricao.UsuarioId = auth.IdUsuario;
            inscricao.P256dh = request.P256dh!;
            inscricao.Auth = request.Auth!;

            if (existente is null)
            {
                _inscricaoRepository.Insert(inscricao);
            }
            else
            {
                _inscricaoRepository.Update(inscricao);
            }

            if (BuscarConfiguracao(auth.IdUsuario) is null)
            {
                GravarConfiguracao(null, true, HorarioPadrao, true, auth, DateTime.Now);
            }
        });

        _logService.InsereLog(auth, "Ativou as notificações em um aparelho.", ip);
        return Obter(auth);
    }

    public void RemoverAparelho(string? endpoint, AuthData auth, string? ip)
    {
        _unitOfWork.ExecuteExclusivo(auth.IdUsuario, () =>
        {
            var inscricao = _inscricaoRepository.Query(x => x.Endpoint == endpoint && x.UsuarioId == auth.IdUsuario).FirstOrDefault();
            if (inscricao is null)
            {
                return;
            }

            _inscricaoRepository.Remove(inscricao);
            _logService.InsereLog(auth, "Desativou as notificações em um aparelho.", ip);
        });
    }

    public async Task<int> EnviarTeste(AuthData auth, CancellationToken cancellationToken)
    {
        if (!_pushSender.Configurado)
        {
            throw new RegraNegocioException(MensagemIndisponivel);
        }

        var enviados = await EnviarParaUsuario(auth.IdUsuario,
            new NotificacaoPush("Norte", "As notificações estão funcionando neste aparelho.", "/lembretes"), cancellationToken);
        return enviados > 0
            ? enviados
            : throw new RegraNegocioException("Nenhum aparelho recebeu o teste. Ative as notificações novamente neste aparelho.");
    }

    public async Task<int> EnviarPendentes(DateTime agora, CancellationToken cancellationToken)
    {
        if (!_pushSender.Configurado)
        {
            return 0;
        }

        var hoje = DateOnly.FromDateTime(agora);
        var hora = TimeOnly.FromDateTime(agora);
        var pendentes = _configuracaoRepository
            .Query(x => x.Ativo && x.Horario <= hora && (x.UltimoEnvio == null || x.UltimoEnvio < hoje))
            .OrderBy(x => x.Id)
            .ToList();

        var avisados = 0;
        foreach (var configuracao in pendentes)
        {
            try
            {
                // Grava antes de enviar: uma falha no meio pode perder o lembrete do dia, mas nunca repetir a cada
                // passada. Se o usuário alterou a configuração agora há pouco, a Versao (xmin) barra e a próxima
                // passada decide com os dados novos.
                _unitOfWork.ExecuteInTransaction(() =>
                {
                    configuracao.UltimoEnvio = hoje;
                    _configuracaoRepository.Update(configuracao);
                });

                var notificacao = MontarLembrete(configuracao, hoje);
                if (notificacao is null)
                {
                    continue;
                }

                var enviados = await EnviarParaUsuario(configuracao.UsuarioId, notificacao, cancellationToken);
                if (enviados > 0)
                {
                    avisados++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logErroService.RegistrarInterno(ex, new AuthData(configuracao.UsuarioId, TipoUsuario.Usuario));
            }
        }
        return avisados;
    }

    // Uma notificação só por dia: as contas que vencem em 5, 3 ou 1 dia, hoje ou já vencidas entram no mesmo aviso.
    // Sem valores nem nomes, porque aparece na tela bloqueada.
    private NotificacaoPush? MontarLembrete(LembreteConfiguracao configuracao, DateOnly hoje)
    {
        var usuarioId = configuracao.UsuarioId;
        var diaRegistrado = DiaRegistrado(usuarioId, hoje);
        var limite = hoje.AddDays(DiasDeAviso.Max());
        var dias = _contaPagarRepository
            .Query(x => x.UsuarioId == usuarioId && x.TransacaoId == null && x.Vencimento <= limite)
            .Select(x => x.Vencimento)
            .AsEnumerable()
            .Select(x => x.DayNumber - hoje.DayNumber)
            .Where(x => x <= 0 || DiasDeAviso.Contains(x))
            .ToList();
        var vencendo = dias.Count;
        var textoContas = TextoContas(dias);

        if (diaRegistrado && !configuracao.LembrarSempre)
        {
            return vencendo > 0 ? new NotificacaoPush("Contas a pagar", textoContas, "/contas-a-pagar") : null;
        }

        var agenda = $"/agenda?data={hoje.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        if (diaRegistrado)
        {
            return new NotificacaoPush("Registrou todos os lançamentos de hoje?",
                "Confira se não esqueceu nenhum." + (vencendo > 0 ? " " + textoContas : ""), agenda);
        }

        return new NotificacaoPush("Como foram os gastos de hoje?",
            "Registre o que você gastou ou marque que não teve gastos." + (vencendo > 0 ? " " + textoContas : ""),
            agenda + "&novo=1", agenda + "&semGastos=1");
    }

    // Marca "Não tive gastos" ou lançamento do próprio usuário: transferência, fixo e parcela seguinte entram sozinhos.
    private bool DiaRegistrado(int usuarioId, DateOnly dia)
    {
        var de = dia.ToDateTime(TimeOnly.MinValue);
        var ate = de.AddDays(1);
        return _diaSemGastoRepository.Query(x => x.UsuarioId == usuarioId && x.Data == dia).Any()
               || _transacaoRepository.Query(x => x.UsuarioId == usuarioId && x.DataTransacao >= de && x.DataTransacao < ate
                                                  && x.TransferenciaId == null && x.LancamentoFixoId == null
                                                  && (x.Parcela == null || x.Parcela == 1)).Any();
    }

    // "Contas a pagar: 1 vencida, 2 vencem amanhã e 1 vence em 5 dias."
    private static string TextoContas(List<int> dias)
    {
        var partes = dias.GroupBy(x => Math.Max(x, -1)).OrderBy(g => g.Key)
            .Select(g => (Dias: g.Key, Quantidade: g.Count()))
            .Select(x => x.Dias < 0
                ? $"{x.Quantidade} {(x.Quantidade == 1 ? "vencida" : "vencidas")}"
                : $"{x.Quantidade} {(x.Quantidade == 1 ? "vence" : "vencem")} {(x.Dias == 0 ? "hoje" : x.Dias == 1 ? "amanhã" : $"em {x.Dias} dias")}")
            .ToList();
        var texto = partes.Count > 1 ? string.Join(", ", partes[..^1]) + " e " + partes[^1] : string.Concat(partes);
        return $"Contas a pagar: {texto}.";
    }

    private async Task<int> EnviarParaUsuario(int usuarioId, NotificacaoPush notificacao, CancellationToken cancellationToken)
    {
        var inscricoes = _inscricaoRepository.Query(x => x.UsuarioId == usuarioId).ToList();
        var resultados = await Task.WhenAll(inscricoes.Select(x => _pushSender.Enviar(x, notificacao, cancellationToken)));

        var expiradas = inscricoes.Where((_, i) => resultados[i] == ResultadoPush.InscricaoExpirada).Select(x => x.Id).ToList();
        if (expiradas.Count > 0)
        {
            // Relidas: durante o envio, o usuário pode ter removido o aparelho ou trocado a senha.
            _unitOfWork.ExecuteExclusivo(usuarioId, () => _inscricaoRepository.RemoveRange(
                _inscricaoRepository.Query(x => x.UsuarioId == usuarioId && expiradas.Contains(x.Id)).ToList()));
        }
        return resultados.Count(x => x == ResultadoPush.Enviado);
    }

    private LembreteConfiguracao? BuscarConfiguracao(int usuarioId)
        => _configuracaoRepository.Query(x => x.UsuarioId == usuarioId).FirstOrDefault();

    private void GravarConfiguracao(LembreteConfiguracao? existente, bool ativo, TimeOnly horario, bool lembrarSempre, AuthData auth, DateTime agora)
    {
        var configuracao = existente ?? new LembreteConfiguracao { UsuarioId = auth.IdUsuario };
        var mudouHorario = configuracao.Horario != horario;
        var hoje = DateOnly.FromDateTime(agora);
        configuracao.Ativo = ativo;
        configuracao.Horario = horario;
        configuracao.LembrarSempre = lembrarSempre;

        // Horário que já passou começa a valer amanhã, em vez de disparar assim que salvar.
        if (horario <= TimeOnly.FromDateTime(agora))
        {
            configuracao.UltimoEnvio = hoje;
        }
        // Novo horário ainda hoje: vale hoje mesmo.
        else if (mudouHorario && configuracao.UltimoEnvio == hoje)
        {
            configuracao.UltimoEnvio = null;
        }

        if (existente is null)
        {
            _configuracaoRepository.Insert(configuracao);
        }
        else
        {
            _configuracaoRepository.Update(configuracao);
        }
    }
}
