using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text;
using Oficina.Infrastructure.Notifications;

namespace Oficina.Tests.Infrastructure;

public sealed class SmtpMessageSenderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Sender_should_deliver_over_loopback_and_authenticate_only_when_credentials_are_configured(bool authenticate)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var message = new MailMessage("sender@example.test", "recipient@example.test", "Test message", "Test body");
        var options = new SmtpOptions
        {
            Host = IPAddress.Loopback.ToString(),
            Port = ((IPEndPoint)listener.LocalEndpoint).Port,
            EnableSsl = false,
            Username = authenticate ? "smtp-user" : "",
            Password = authenticate ? "smtp-password" : ""
        };

        var delivery = new SmtpMessageSender().SendAsync(message, options, timeout.Token);
        var session = CaptureDelivery(listener, timeout.Token);
        await Task.WhenAll(delivery, session);
        var commands = await session;

        Assert.Contains(commands, command => command.StartsWith("MAIL FROM:<sender@example.test>", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(commands, command => command.StartsWith("RCPT TO:<recipient@example.test>", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Subject: Test message", commands);
        Assert.Contains("Test body", commands);
        var authentication = commands.Where(command => command.StartsWith("AUTH ", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (authenticate)
        {
            var username = Convert.ToBase64String(Encoding.ASCII.GetBytes(options.Username));
            var password = Convert.ToBase64String(Encoding.ASCII.GetBytes(options.Password));
            Assert.Equal("AUTH login " + username, Assert.Single(authentication), ignoreCase: true);
            Assert.Contains(password, commands);
        }
        else
        {
            Assert.Empty(authentication);
        }
    }

    [Fact]
    public async Task Sender_should_request_starttls_when_ssl_is_enabled()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var message = new MailMessage("sender@example.test", "recipient@example.test");
        var options = new SmtpOptions
        {
            Host = IPAddress.Loopback.ToString(),
            Port = ((IPEndPoint)listener.LocalEndpoint).Port,
            EnableSsl = true
        };

        var delivery = new SmtpMessageSender().SendAsync(message, options, timeout.Token);
        using var client = await listener.AcceptTcpClientAsync(timeout.Token);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII);
        await using var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 loopback".AsMemory(), timeout.Token);
        Assert.StartsWith("EHLO ", await reader.ReadLineAsync(timeout.Token));
        await writer.WriteLineAsync("250-loopback\r\n250 STARTTLS".AsMemory(), timeout.Token);
        Assert.Equal("STARTTLS", await reader.ReadLineAsync(timeout.Token));
        await writer.WriteLineAsync("454 TLS unavailable for this test".AsMemory(), timeout.Token);

        var failure = await Assert.ThrowsAsync<SmtpException>(() => delivery);
        Assert.Equal(454, (int)failure.StatusCode);
    }

    private static async Task<List<string>> CaptureDelivery(TcpListener listener, CancellationToken cancellationToken)
    {
        using var client = await listener.AcceptTcpClientAsync(cancellationToken);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII);
        await using var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
        var commands = new List<string>();

        await writer.WriteLineAsync("220 loopback".AsMemory(), cancellationToken);
        while (await reader.ReadLineAsync(cancellationToken) is { } command)
        {
            commands.Add(command);
            if (command.StartsWith("EHLO ", StringComparison.OrdinalIgnoreCase))
            {
                await writer.WriteLineAsync("250-loopback\r\n250 AUTH LOGIN".AsMemory(), cancellationToken);
            }
            else if (command.StartsWith("AUTH LOGIN ", StringComparison.OrdinalIgnoreCase))
            {
                await writer.WriteLineAsync("334 UGFzc3dvcmQ6".AsMemory(), cancellationToken);
                commands.Add(await reader.ReadLineAsync(cancellationToken) ?? "");
                await writer.WriteLineAsync("235 authenticated".AsMemory(), cancellationToken);
            }
            else if (command == "DATA")
            {
                await writer.WriteLineAsync("354 send message".AsMemory(), cancellationToken);
                while (await reader.ReadLineAsync(cancellationToken) is { } data && data != ".")
                    commands.Add(data);
                await writer.WriteLineAsync("250 accepted".AsMemory(), cancellationToken);
            }
            else if (command == "QUIT")
            {
                await writer.WriteLineAsync("221 closing".AsMemory(), cancellationToken);
                return commands;
            }
            else
            {
                await writer.WriteLineAsync("250 OK".AsMemory(), cancellationToken);
            }
        }

        return commands;
    }
}
