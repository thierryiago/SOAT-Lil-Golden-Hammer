using Oficina.Application.Common;

namespace Oficina.Infrastructure.Persistence;

public sealed class UnitOfWork(AppDbContext appDbContext) : IUnitOfWork
{
    public Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken) =>
        ExecuteInTransactionAsync(async token =>
        {
            await operation(token);
            return true;
        }, cancellationToken);

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken)
    {
        await using var transaction = await appDbContext.Database.BeginTransactionAsync(cancellationToken);
        appDbContext.BufferTransactionEvents();
        try
        {
            var result = await operation(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            appDbContext.PublishTransactionEvents();
            return result;
        }
        finally
        {
            appDbContext.ClearTransactionEvents();
        }
    }
}
