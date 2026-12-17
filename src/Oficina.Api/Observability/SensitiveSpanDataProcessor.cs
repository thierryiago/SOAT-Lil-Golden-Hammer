using System.Diagnostics;
using OpenTelemetry;

namespace Oficina.Api.Observability;

internal sealed class SensitiveSpanDataProcessor : BaseProcessor<Activity>
{
    private static readonly string[] SensitiveTags =
    [
        "url.full", "url.path", "url.query", "url.template", "http.url", "http.target",
        "db.query.text", "db.statement", "db.query.parameter", "db.connection_string"
    ];

    public override void OnEnd(Activity activity)
    {
        foreach (var tag in SensitiveTags)
            activity.SetTag(tag, null);

        if (activity.Source.Name == "Npgsql")
        {
            foreach (var tag in activity.TagObjects.ToArray())
                if (tag.Key.StartsWith("db.query.parameter.", StringComparison.Ordinal))
                    activity.SetTag(tag.Key, null);
        }

        if (activity.Kind == ActivityKind.Server && activity.GetTagItem("http.request.method") is string method)
            activity.DisplayName = activity.GetTagItem("http.route") is string route ? $"{method} {route}" : method;
    }
}
