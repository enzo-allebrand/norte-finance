namespace App.Domain.Interfaces.Infrastructure;

// Envio de e-mail (SMTP). Falha vira RegraNegocioException com mensagem para o usuário.
public interface IEmailSender
{
    Task Enviar(string destinatario, string assunto, string html, CancellationToken cancellationToken);
}
