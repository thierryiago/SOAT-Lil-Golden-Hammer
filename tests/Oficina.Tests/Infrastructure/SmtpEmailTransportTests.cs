using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Oficina.Application.Common;
using Oficina.Infrastructure.Notifications;
using Oficina.Infrastructure.Observability;
using System.Net.Mail;

namespace Oficina.Tests.Infrastructure;

public sealed class SmtpEmailTransportTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("smtp-user")]
    public async Task SendAsync_should_forward_message_options_correlation_and_cancellation(string? username)
    {
        var context = new CorrelationContext();
        using var scope = context.BeginScope("request-smtp-1");
        var capture = new CapturingSender();
        var options = new SmtpOptions { Host = "smtp.example.test", From = "sender@example.test", Username = username, Password = "test-secret" };
        var transport = CreateTransport(options, context, capture);
        using var cancellation = new CancellationTokenSource();

        await transport.SendAsync("customer@example.test", "Subject", "Body", true, cancellation.Token);

        Assert.Equal("request-smtp-1", capture.CorrelationId);
        Assert.Equal("customer@example.test", capture.Recipient);
        Assert.Equal("Subject", capture.Subject);
        Assert.Equal("Body", capture.Body);
        Assert.True(capture.IsHtml);
        Assert.Same(options, capture.Options);
        Assert.Equal(cancellation.Token, capture.CancellationToken);
    }

    [Fact]
    public async Task SendAsync_should_not_invent_an_identifier_without_a_request()
    {
        var capture = new CapturingSender();
        await CreateTransport(new SmtpOptions { Host = "smtp.example.test", From = "sender@example.test" }, new CorrelationContext(), capture)
            .SendAsync("customer@example.test", "Subject", "Body", false, CancellationToken.None);
        Assert.Null(capture.CorrelationId);
    }

    [Theory]
    [InlineData("", "sender@example.test")]
    [InlineData("smtp.example.test", "")]
    public async Task SendAsync_should_reject_incomplete_settings_without_attempting_delivery(string host, string from)
    {
        var capture = new CapturingSender();
        var transport = CreateTransport(new SmtpOptions { Host = host, From = from }, new CorrelationContext(), capture);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            transport.SendAsync("customer@example.test", "Subject", "Body", false, CancellationToken.None));
        Assert.Null(capture.Options);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendAsync_should_preserve_delivery_failures_and_cancellation(bool canceled)
    {
        using var cancellation = new CancellationTokenSource();
        if (canceled) cancellation.Cancel();
        Exception failure = canceled ? new OperationCanceledException(cancellation.Token) : new SmtpException("customer@example.test");
        var transport = CreateTransport(new SmtpOptions { Host = "smtp.example.test", From = "sender@example.test" },
            new CorrelationContext(), new CapturingSender { Failure = failure });
        var actual = await Assert.ThrowsAnyAsync<Exception>(() =>
            transport.SendAsync("customer@example.test", "Subject", "Body", false, cancellation.Token));
        Assert.Same(failure, actual);
    }

    private static SmtpEmailTransport CreateTransport(SmtpOptions options, ICorrelationContext context, ISmtpMessageSender sender) =>
        new(Options.Create(options), context, sender, NullLogger<SmtpEmailTransport>.Instance, TimeProvider.System);

    private sealed class CapturingSender : ISmtpMessageSender
    {
        public string? CorrelationId { get; private set; }
        public string? Recipient { get; private set; }
        public string? Subject { get; private set; }
        public string? Body { get; private set; }
        public bool IsHtml { get; private set; }
        public SmtpOptions? Options { get; private set; }
        public CancellationToken CancellationToken { get; private set; }
        public Exception? Failure { get; init; }

        public Task SendAsync(MailMessage message, SmtpOptions options, CancellationToken cancellationToken)
        {
            CorrelationId = message.Headers[Oficina.Application.Common.CorrelationId.HeaderName];
            Recipient = message.To.Single().Address;
            Subject = message.Subject;
            Body = message.Body;
            IsHtml = message.IsBodyHtml;
            Options = options;
            CancellationToken = cancellationToken;
            return Failure is { } failure ? Task.FromException(failure) : Task.CompletedTask;
        }
    }
}
