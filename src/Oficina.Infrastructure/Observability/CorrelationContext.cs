using Oficina.Application.Common;

namespace Oficina.Infrastructure.Observability;

public sealed class CorrelationContext : ICorrelationContext
{
    private readonly AsyncLocal<string?> _current = new();

    public string? CorrelationId => _current.Value;

    public IDisposable BeginScope(string correlationId)
    {
        if (!Application.Common.CorrelationId.IsValid(correlationId))
            throw new ArgumentException("Invalid correlation identifier.", nameof(correlationId));

        var previous = _current.Value;
        _current.Value = correlationId;
        return new Scope(() => _current.Value = previous);
    }

    private sealed class Scope(Action restore) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            restore();
            _disposed = true;
        }
    }
}
