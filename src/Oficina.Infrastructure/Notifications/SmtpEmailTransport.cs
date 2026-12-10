using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Oficina.Application.Common;
using Oficina.Application.Notifications;
using System.Net.Mail;

namespace Oficina.Infrastructure.Notifications;

public sealed class SmtpEmailTransport : IEmailTransport
{
    private readonly SmtpOptions _options;
    private readonly ICorrelationContext _correlationContext;
    private readonly ISmtpMessageSender _sender;
    private readonly ILogger<SmtpEmailTransport> _logger;
    private readonly TimeProvider _timeProvider;

    public SmtpEmailTransport(IOptions<SmtpOptions> options, ICorrelationContext correlationContext,
        ISmtpMessageSender sender, ILogger<SmtpEmailTransport> logger, TimeProvider timeProvider)
    {
        _options = options.Value;
        _correlationContext = correlationContext;
        _sender = sender;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public async Task SendAsync(string recipient, string subject, string body, bool isHtml, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Host) || string.IsNullOrWhiteSpace(_options.From))
        {
            throw new InvalidOperationException("SMTP settings are incomplete.");
        }

        using var message = new MailMessage(_options.From, recipient, subject, body)
        {
            IsBodyHtml = isHtml
        };
        if (_correlationContext.CorrelationId is { } correlationId)
            message.Headers.Add(CorrelationId.HeaderName, correlationId);

        var started = _timeProvider.GetTimestamp();
        using var logScope = _logger.BeginScope(new Dictionary<string, object?>
        {
            ["correlationId"] = _correlationContext.CorrelationId
        });
        try
        {
            await _sender.SendAsync(message, _options, cancellationToken);
            _logger.LogInformation("SMTP delivery completed. Duration: {durationMs}", _timeProvider.GetElapsedTime(started).TotalMilliseconds);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("SMTP delivery canceled. Duration: {durationMs}", _timeProvider.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError("SMTP delivery failed. FailureType: {failureType}, Duration: {durationMs}",
                exception.GetType().Name, _timeProvider.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
    }
}
