using System.Net.Mail;

namespace Oficina.Infrastructure.Notifications;

public interface ISmtpMessageSender
{
    Task SendAsync(MailMessage message, SmtpOptions options, CancellationToken cancellationToken);
}
