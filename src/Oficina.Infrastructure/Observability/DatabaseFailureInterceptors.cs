using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Oficina.Application.Metrics;

namespace Oficina.Infrastructure.Observability;

public sealed class DatabaseCommandFailureInterceptor : DbCommandInterceptor
{
    public override void CommandFailed(DbCommand command, CommandErrorEventData eventData) =>
        Record(eventData.Exception, CancellationToken.None);

    public override Task CommandFailedAsync(DbCommand command, CommandErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Record(eventData.Exception, cancellationToken);
        return Task.CompletedTask;
    }

    private static void Record(Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
            return;

        BusinessMetrics.RecordIntegrationFailure("database", IntegrationFailureReason.FromException(exception, "command_error"));
    }
}

public sealed class DatabaseConnectionFailureInterceptor : DbConnectionInterceptor
{
    public override void ConnectionFailed(DbConnection connection, ConnectionErrorEventData eventData) =>
        Record(eventData.Exception, CancellationToken.None);

    public override Task ConnectionFailedAsync(DbConnection connection, ConnectionErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Record(eventData.Exception, cancellationToken);
        return Task.CompletedTask;
    }

    private static void Record(Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
            return;

        BusinessMetrics.RecordIntegrationFailure("database", IntegrationFailureReason.FromException(exception, "connection"));
    }
}
