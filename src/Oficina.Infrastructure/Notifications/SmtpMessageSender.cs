using System.Net;
using System.Net.Mail;

namespace Oficina.Infrastructure.Notifications;

public sealed class SmtpMessageSender : ISmtpMessageSender
{
    public async Task SendAsync(MailMessage message, SmtpOptions options, CancellationToken cancellationToken)
    {
        using var client = new SmtpClient(options.Host, options.Port) { EnableSsl = options.EnableSsl };
        if (!string.IsNullOrWhiteSpace(options.Username))
            client.Credentials = new NetworkCredential(options.Username, options.Password);

        await client.SendMailAsync(message, cancellationToken);
    }
}
