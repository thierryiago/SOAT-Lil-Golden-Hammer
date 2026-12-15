using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Oficina.Application.Common;
using Oficina.Infrastructure;
using Oficina.Infrastructure.Observability;

namespace Oficina.Tests.Infrastructure;

public sealed class CorrelationPropagationTests
{
    [Fact]
    public async Task Context_should_restore_nested_scopes_and_isolate_parallel_flows()
    {
        var context = new CorrelationContext();
        using (context.BeginScope("outer"))
        {
            using (context.BeginScope("inner")) Assert.Equal("inner", context.CorrelationId);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var child = Task.Run(async () =>
            {
                using var scope = context.BeginScope("child");
                entered.SetResult();
                await release.Task;
                Assert.Equal("child", context.CorrelationId);
            });
            await entered.Task;
            Assert.Equal("outer", context.CorrelationId);
            release.SetResult();
            await child;
            Assert.Equal("outer", context.CorrelationId);
        }
        Assert.Null(context.CorrelationId);
    }

    [Theory]
    [InlineData("request-123")]
    [InlineData(null)]
    public async Task Http_client_should_use_current_context_even_when_factory_reuses_handler(string? correlationId)
    {
        var capture = new CapturingHandler();
        var services = new ServiceCollection();
        services.AddInfrastructure("Host=localhost;Database=test;Username=test;Password=test", new ConfigurationBuilder().Build());
        services.AddHttpClient("webhook").AddCorrelationPropagation().ConfigurePrimaryHttpMessageHandler(() => capture);
        using var provider = services.BuildServiceProvider();
        var context = provider.GetRequiredService<ICorrelationContext>();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("webhook");
        using var scope = correlationId is null ? null : context.BeginScope(correlationId);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://webhook.example.test");
        request.Headers.Add(CorrelationId.HeaderName, "wrong-id");
        using var cancellation = new CancellationTokenSource();

        using var response = await client.SendAsync(request, cancellation.Token);

        Assert.Equal(correlationId, capture.Identifiers.Single());
        Assert.True(capture.CancellationToken.CanBeCanceled);
        using (context.BeginScope("another-request"))
            using (await client.GetAsync("https://webhook.example.test")) { }
        Assert.Equal("another-request", capture.Identifiers.Last());
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public List<string?> Identifiers { get; } = [];
        public CancellationToken CancellationToken { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Identifiers.Add(request.Headers.TryGetValues(CorrelationId.HeaderName, out var values) ? values.Single() : null);
            CancellationToken = cancellationToken;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
