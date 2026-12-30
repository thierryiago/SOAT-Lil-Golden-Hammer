namespace Oficina.Api.Authentication;

public sealed record AccessTokenRequest(string? ClientId, string? ClientSecret);
