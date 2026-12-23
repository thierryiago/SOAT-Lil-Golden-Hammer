using Oficina.Application.Common;

namespace Oficina.Tests.Application;

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken) => operation(cancellationToken);

    public Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken) => operation(cancellationToken);
}
