namespace Oficina.Api.Observability;

internal sealed class TelemetrySettings(bool exportEnabled, string? apiKey, string environment, string serviceVersion)
{
    public const string NewRelicEndpoint = "https://otlp.nr-data.net:443";
    public bool ExportEnabled { get; } = exportEnabled;
    public string? ApiKey { get; } = apiKey;

    public Dictionary<string, object> ResourceAttributes() => new()
    {
        ["service.name"] = "oficina-api",
        ["deployment.environment"] = environment,
        ["service.version"] = serviceVersion
    };

    public static TelemetrySettings Read(IConfiguration configuration)
    {
        var section = configuration.GetSection("Telemetry");
        var enabled = section.GetValue<bool>("ExportEnabled");
        var apiKey = section["ApiKey"]?.Trim();
        if (enabled && (string.IsNullOrEmpty(apiKey) || apiKey.Any(char.IsControl)))
            throw new InvalidOperationException("Configure Telemetry:ApiKey with a valid New Relic ingest key when OTLP export is enabled.");

        var environment = section["Environment"] ?? "local";
        if (environment is not ("local" or "prod"))
            throw new InvalidOperationException("Telemetry:Environment must be 'local' or 'prod'.");

        var version = section["ServiceVersion"] ?? "dev";
        var isDigest = version.StartsWith("sha256:", StringComparison.Ordinal) && version.Length == 71
            && version.AsSpan(7).IndexOfAnyExcept("0123456789abcdef") == -1;
        if (!isDigest && (version != "dev" || environment == "prod" && enabled))
            throw new InvalidOperationException("Telemetry:ServiceVersion must be the published image digest for production export (sha256:…).");

        return new TelemetrySettings(enabled, apiKey, environment, version);
    }
}
