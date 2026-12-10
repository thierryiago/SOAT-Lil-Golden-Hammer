using System.Diagnostics;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Primitives;
using Oficina.Application.Common;

namespace Oficina.Api.Observability;

public sealed class CorrelationMiddleware(RequestDelegate next, ILogger<CorrelationMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, ICorrelationContext correlationContext, TimeProvider timeProvider)
    {
        var correlationId = ReadIdentifier(context.Request.Headers[CorrelationId.HeaderName])
            ?? ReadIdentifier(context.Request.Headers[CorrelationId.GatewayHeaderName])
            ?? CorrelationId.Create();
        using var correlationScope = correlationContext.BeginScope(correlationId);
        using var fallbackActivity = Activity.Current is null
            ? new Activity("Oficina.Request").SetIdFormat(ActivityIdFormat.W3C).Start()
            : null;
        var activity = Activity.Current!;
        var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "<unmatched>";
        using var logScope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["correlationId"] = correlationId,
            ["traceId"] = activity.TraceId.ToHexString(),
            ["spanId"] = activity.SpanId.ToHexString(),
            ["route"] = route
        });
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationId.HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        var started = timeProvider.GetTimestamp();
        var statusCode = StatusCodes.Status500InternalServerError;
        var outcome = "completed";
        try
        {
            await next(context);
            statusCode = context.Response.StatusCode;
            if (context.RequestAborted.IsCancellationRequested)
            {
                statusCode = 499;
                outcome = "aborted";
            }
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            statusCode = 499;
            outcome = "aborted";
            throw;
        }
        catch
        {
            outcome = "failed";
            throw;
        }
        finally
        {
            var level = statusCode >= 500 ? LogLevel.Error
                : statusCode >= 400 ? LogLevel.Warning : LogLevel.Information;
            logger.Log(level,
                "HTTP request completed. Method: {method}, Status: {statusCode}, Duration: {durationMs}, Outcome: {outcome}",
                context.Request.Method, statusCode, timeProvider.GetElapsedTime(started).TotalMilliseconds, outcome);
        }
    }

    private static string? ReadIdentifier(StringValues values) =>
        values.Count == 1 && CorrelationId.IsValid(values[0]) ? values[0] : null;
}
