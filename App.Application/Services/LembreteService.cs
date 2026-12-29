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

// Lembrete diário de registrar os gastos, por Web Push. Sai todo dia no horário escolhido, exceto quando o dia
// já foi marcado como "Não tive gastos" e não há conta vencendo.
public class LembreteService : ILembreteService
{
    public static readonly TimeOnly HorarioPadrao = new(20, 0);
    private const string MensagemIndisponivel = "As notificações não estão disponíveis neste servidor.";
    private const int MaximoAparelhos = 10;

    private readonly IRepositoryBase<LembreteConfiguracao> _configuracaoRepository;
    private readonly IRepositoryBase<InscricaoPush> _inscricaoRepository;
    private readonly IRepositoryBase<DiaSemGasto> _diaSemGastoRepository;
    private readonly IRepositoryBase<ContaPagar> _contaPagarRepository;
    private readonly IPushSender _pushSender;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;
    private readonly ILogErroService _logErroService;

    public LembreteService(
        IRepositoryBase<LembreteConfiguracao> configuracaoRepository,
        IRepositoryBase<InscricaoPush> inscricaoRepository,
        IRepositoryBase<DiaSemGasto> diaSemGastoRepository,
        IRepositoryBase<ContaPagar> contaPagarRepository,
        IPushSender pushSender,
        IUnitOfWork unitOfWork,
        ILogService logService,
        ILogErroService logErroService)
    {
        _configuracaoRepository = configuracaoRepository;
        _inscricaoRepository = inscricaoRepository;
        _diaSemGastoRepository = diaSemGastoRepository;
        _contaPagarRepository = contaPagarRepository;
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

        GravarConfiguracao(BuscarConfiguracao(auth.IdUsuario), request.Ativo, horario, auth, DateTime.Now);

        _logService.InsereLog(auth, request.Ativo
            ? $"Ligou o lembrete diário às {horario:HH\\:mm}."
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
                GravarConfiguracao(null, true, HorarioPadrao, auth, DateTime.Now);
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

                var notificacao = MontarLembrete(configuracao.UsuarioId, hoje);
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

    // Uma notificação só por dia: as contas que vencem até amanhã entram no mesmo aviso. Sem valores nem nomes,
    // porque aparece na tela bloqueada.
    private NotificacaoPush? MontarLembrete(int usuarioId, DateOnly hoje)
    {
        var semGastos = _diaSemGastoRepository.Query(x => x.UsuarioId == usuarioId && x.Data == hoje).Any();
        var amanha = hoje.AddDays(1);
        var vencendo = _contaPagarRepository
            .Query(x => x.UsuarioId == usuarioId && x.TransacaoId == null && x.Vencimento <= amanha)
            .Count();
        var textoContas = vencendo == 1 ? "Você tem 1 conta vencida ou vencendo até amanhã."
            : $"Você tem {vencendo} contas vencidas ou vencendo até amanhã.";

        if (semGastos)
        {
            return vencendo > 0 ? new NotificacaoPush("Contas a pagar", textoContas, "/contas-a-pagar") : null;
        }

        var agenda = $"/agenda?data={hoje.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        return new NotificacaoPush("Como foram os gastos de hoje?",
            "Registre o que você gastou ou marque que não teve gastos." + (vencendo > 0 ? " " + textoContas : ""),
            agenda + "&novo=1", agenda + "&semGastos=1");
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

    private void GravarConfiguracao(LembreteConfiguracao? existente, bool ativo, TimeOnly horario, AuthData auth, DateTime agora)
    {
        var configuracao = existente ?? new LembreteConfiguracao { UsuarioId = auth.IdUsuario };
        var mudouHorario = configuracao.Horario != horario;
        var hoje = DateOnly.FromDateTime(agora);
        configuracao.Ativo = ativo;
        configuracao.Horario = horario;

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
