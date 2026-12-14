using System.Diagnostics;
using System.Net.Mail;
using System.Net.Sockets;
using Npgsql;
using Serilog.Events;

namespace Oficina.Api.Observability;

internal static class LogExceptionDetails
{
    public static IEnumerable<LogEventProperty> Describe(Exception exception)
    {
        yield return new("failureType", new ScalarValue(exception.GetType().Name));
        var pending = new Queue<Exception>();
        var chain = new List<LogEventPropertyValue>();
        pending.Enqueue(exception);

        while (pending.Count > 0 && chain.Count < 8)
        {
            var current = pending.Dequeue();
            chain.Add(DescribeException(current));

            if (current is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions.Take(8 - chain.Count))
                    pending.Enqueue(inner);
            }
            else if (current.InnerException is { } inner)
            {
                pending.Enqueue(inner);
            }
        }

        yield return new("exceptionChain", new SequenceValue(chain));
    }

    private static StructureValue DescribeException(Exception exception)
    {
        var fields = new List<LogEventProperty>
        {
            new("type", new ScalarValue(exception.GetType().FullName)),
            new("stackTrace", new SequenceValue(new StackTrace(exception, fNeedFileInfo: true).GetFrames().Take(20).Select(DescribeFrame)))
        };
        switch (exception)
        {
            case PostgresException postgres when postgres.SqlState.Length == 5 && postgres.SqlState.All(char.IsAsciiLetterOrDigit):
                fields.Add(new("sqlState", new ScalarValue(postgres.SqlState)));
                break;
            case SmtpException smtp:
                fields.Add(new("smtpStatusCode", new ScalarValue((int)smtp.StatusCode)));
                break;
            case SocketException socket:
                fields.Add(new("socketErrorCode", new ScalarValue(socket.SocketErrorCode.ToString())));
                break;
        }

        return new StructureValue(fields);
    }

    private static StructureValue DescribeFrame(StackFrame frame)
    {
        var method = frame.GetMethod();
        var fields = new List<LogEventProperty>
        {
            new("type", new ScalarValue(method?.DeclaringType?.FullName)),
            new("method", new ScalarValue(method?.Name))
        };
        if (frame.GetFileLineNumber() is > 0 and var line)
            fields.Add(new("line", new ScalarValue(line)));

        return new StructureValue(fields);
    }
}
