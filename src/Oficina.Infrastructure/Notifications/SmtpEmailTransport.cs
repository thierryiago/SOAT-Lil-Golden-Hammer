using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Oficina.Application.Common;
using Oficina.Application.Metrics;
using Oficina.Application.Notifications;
using Oficina.Infrastructure.Observability;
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
            BusinessMetrics.RecordIntegrationFailure("smtp", "configuration");
            throw new InvalidOperationException("SMTP settings are incomplete.");
        }

        var started = _timeProvider.GetTimestamp();
        try
        {
            using var message = new MailMessage(_options.From, recipient, subject, body)
            {
                IsBodyHtml = isHtml
            };
            if (_correlationContext.CorrelationId is { } correlationId)
                message.Headers.Add(CorrelationId.HeaderName, correlationId);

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
            var fallback = exception is FormatException or ArgumentException ? "invalid_message" : "smtp_error";
            BusinessMetrics.RecordIntegrationFailure("smtp", IntegrationFailureReason.FromException(exception, fallback));
            _logger.LogError(exception, "SMTP delivery failed. Duration: {durationMs}",
                _timeProvider.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
    }
}
