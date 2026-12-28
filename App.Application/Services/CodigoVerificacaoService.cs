using System.Globalization;
using System.Security.Cryptography;
using App.Common;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Infrastructure;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Código de 6 dígitos por e-mail. Poucos dígitos exigem limites: validade curta, poucas tentativas por código e
// poucos envios por dia (cada envio dá novas tentativas).
public class CodigoVerificacaoService : ICodigoVerificacaoService
{
    public const string MensagemCodigoInvalido = "Código inválido ou expirado. Confira o e-mail mais recente ou peça um novo código.";
    public const int MaximoTentativas = 5;
    public const int MaximoEnviosPorDia = 10;
    private const int MinutosValidade = 15;
    private static readonly TimeSpan IntervaloEntreEnvios = TimeSpan.FromSeconds(60);

    private readonly IRepositoryBase<CodigoVerificacao> _repository;
    private readonly IEmailSender _emailSender;

    public CodigoVerificacaoService(IRepositoryBase<CodigoVerificacao> repository, IEmailSender emailSender)
    {
        _repository = repository;
        _emailSender = emailSender;
    }

    public async Task Enviar(Usuario usuario, FinalidadeCodigo finalidade, CancellationToken cancellationToken)
    {
        var agora = DateTime.Now;
        var registro = _repository.Query(x => x.UsuarioId == usuario.Id && x.Finalidade == finalidade).FirstOrDefault();

        // Acabou de receber um que ainda vale: não manda outro (clique repetido).
        if (registro is not null && registro.CodigoHash.Length > 0 && agora - registro.EnviadoEm < IntervaloEntreEnvios)
        {
            return;
        }

        if (registro is null || agora - registro.InicioJanela >= TimeSpan.FromHours(24))
        {
            registro ??= new CodigoVerificacao { UsuarioId = usuario.Id, Finalidade = finalidade };
            registro.InicioJanela = agora;
            registro.EnviosNaJanela = 0;
        }

        if (registro.EnviosNaJanela >= MaximoEnviosPorDia)
        {
            throw new RegraNegocioException("Limite de códigos por dia atingido. Tente novamente amanhã.");
        }

        var codigo = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        registro.CodigoHash = Criptografia.GeraHash(codigo);
        registro.EnviadoEm = agora;
        registro.ExpiraEm = agora.AddMinutes(MinutosValidade);
        registro.Tentativas = 0;
        registro.EnviosNaJanela++;
        Gravar(registro);

        try
        {
            var (assunto, texto) = finalidade == FinalidadeCodigo.ConfirmarEmail
                ? ("Confirme seu e-mail no Norte", "Use este código para confirmar seu cadastro:")
                : ("Código para redefinir sua senha no Norte", "Use este código para criar uma nova senha:");
            await _emailSender.Enviar(usuario.Email, assunto, Html(texto, codigo), cancellationToken);
        }
        catch
        {
            // Não entregue: libera um novo pedido na hora.
            registro.CodigoHash = string.Empty;
            Gravar(registro);
            throw;
        }
    }

    public void Validar(int usuarioId, FinalidadeCodigo finalidade, string? codigo)
    {
        var registro = _repository.Query(x => x.UsuarioId == usuarioId && x.Finalidade == finalidade).FirstOrDefault();
        if (registro is null || registro.CodigoHash.Length == 0 || registro.ExpiraEm < DateTime.Now
            || registro.Tentativas >= MaximoTentativas)
        {
            throw new RegraNegocioException(MensagemCodigoInvalido);
        }

        // Conta a tentativa antes de conferir: a Versao (xmin) barra tentativas simultâneas.
        registro.Tentativas++;
        Gravar(registro);

        if (!Criptografia.VerificarHash(codigo?.Trim() ?? string.Empty, registro.CodigoHash, out _))
        {
            throw new RegraNegocioException(MensagemCodigoInvalido);
        }

        registro.CodigoHash = string.Empty;
        Gravar(registro);
    }

    private void Gravar(CodigoVerificacao registro)
    {
        if (registro.Id == 0)
        {
            _repository.Insert(registro);
        }
        else
        {
            _repository.Update(registro);
        }
    }

    private static string Html(string texto, string codigo)
        => $"""
            <div style="font-family:Arial,sans-serif;max-width:480px;margin:0 auto;color:#161d26">
              <h2 style="color:#1e40af">Norte</h2>
              <p>{texto}</p>
              <p style="font-size:32px;font-weight:bold;letter-spacing:8px;margin:24px 0">{codigo}</p>
              <p>O código vale por {MinutosValidade} minutos. Se não foi você que pediu, ignore este e-mail e não informe o código a ninguém.</p>
            </div>
            """;
}
