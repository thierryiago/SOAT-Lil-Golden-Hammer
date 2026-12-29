namespace Oficina.Api.Authentication;

public sealed class AdminClientOptions
{
    public const string SectionName = "AdminClient";

    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
}
