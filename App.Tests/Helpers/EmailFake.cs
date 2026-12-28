using System.Text.RegularExpressions;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Infrastructure;

namespace App.Tests.Helpers;

// Guarda os e-mails em vez de enviar; UltimoCodigo é o código de 6 dígitos do último.
public class EmailFake : IEmailSender
{
    public List<(string Destinatario, string Html)> Enviados { get; } = [];
    public bool Falhar { get; set; }

    public string UltimoCodigo => Regex.Match(Enviados[^1].Html, @">(\d{6})<").Groups[1].Value;

    public Task Enviar(string destinatario, string assunto, string html, CancellationToken cancellationToken)
    {
        if (Falhar)
        {
            throw new RegraNegocioException("Falha no envio.");
        }

        Enviados.Add((destinatario, html));
        return Task.CompletedTask;
    }
}
