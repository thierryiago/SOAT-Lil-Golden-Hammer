namespace Oficina.Application.Common;

public interface ICorrelationContext
{
    string? CorrelationId { get; }
    IDisposable BeginScope(string correlationId);
}
