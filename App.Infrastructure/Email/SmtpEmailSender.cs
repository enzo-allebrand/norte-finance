using App.Domain.Exceptions;
using App.Domain.Interfaces.Infrastructure;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace App.Infrastructure.Email;

public class SmtpEmailSender : IEmailSender
{
    private const string MensagemFalha = "Não foi possível enviar o e-mail agora. Tente novamente em instantes.";

    private readonly EmailOptions _options;
    private readonly IHostEnvironment _ambiente;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<EmailOptions> options, IHostEnvironment ambiente, ILogger<SmtpEmailSender> logger)
    {
        _options = options.Value;
        _ambiente = ambiente;
        _logger = logger;
    }

    public async Task Enviar(string destinatario, string assunto, string html, CancellationToken cancellationToken)
    {
        if (!_options.Configurado)
        {
            // Só na máquina do desenvolvedor: o corpo traz o código, que nunca pode ir para o log de produção.
            if (_ambiente.IsDevelopment())
            {
                _logger.LogWarning("E-mail não configurado (seção Email). Para {Destinatario}: {Assunto}\n{Corpo}", destinatario, assunto, html);
                return;
            }

            _logger.LogError("E-mail não configurado: defina Email__Usuario e Email__Senha.");
            throw new RegraNegocioException(MensagemFalha);
        }

        using var mensagem = new MimeMessage();
        mensagem.From.Add(new MailboxAddress("Norte", _options.Remetente ?? _options.Usuario));
        mensagem.To.Add(MailboxAddress.Parse(destinatario));
        mensagem.Subject = assunto;
        mensagem.Body = new TextPart("html") { Text = html };

        try
        {
            using var client = new SmtpClient { Timeout = 15_000 };
            await client.ConnectAsync(_options.Smtp, _options.Porta,
                _options.Porta == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, cancellationToken);
            await client.AuthenticateAsync(_options.Usuario, _options.Senha, cancellationToken);
            await client.SendAsync(mensagem, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Falha ao enviar e-mail por {Smtp}:{Porta}.", _options.Smtp, _options.Porta);
            throw new RegraNegocioException(MensagemFalha);
        }
    }
}
