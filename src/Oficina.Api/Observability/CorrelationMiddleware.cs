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
            [CorrelationId.LogProperty] = correlationId,
            [RequestLogFields.TraceId] = activity.TraceId.ToHexString(),
            [RequestLogFields.SpanId] = activity.SpanId.ToHexString(),
            [RequestLogFields.Route] = route
        });
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationId.HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        var started = timeProvider.GetTimestamp();
        var statusCode = StatusCodes.Status500InternalServerError;
        var outcome = "completed";
        Exception? failure = null;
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
        catch (Exception exception)
        {
            outcome = "failed";
            failure = exception;
            throw;
        }
        finally
        {
            var level = statusCode switch
            {
                >= 500 => LogLevel.Error,
                >= 400 => LogLevel.Warning,
                >= 200 and < 300 when route is "/health" or "/health/live" or "/health/ready" => LogLevel.Debug,
                _ => LogLevel.Information
            };
            logger.Log(level, failure,
                "HTTP request completed. Method: {method:l}, Status: {statusCode}, Duration: {durationMs}, Outcome: {outcome:l}",
                context.Request.Method, statusCode, timeProvider.GetElapsedTime(started).TotalMilliseconds, outcome);
        }
    }

    private static string? ReadIdentifier(StringValues values) =>
        values.Count == 1 && CorrelationId.IsValid(values[0]) ? values[0] : null;
}
