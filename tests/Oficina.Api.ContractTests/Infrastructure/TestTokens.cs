using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;

namespace Oficina.Api.ContractTests.Infrastructure;

public static class TestTokens
{
    public static Task<HttpResponseMessage> RequestAdminTokenAsync(this HttpClient client) =>
        client.PostAsJsonAsync("/api/v1/auth/token", new
        {
            clientId = OficinaApiFactory.AdminClientId,
            clientSecret = OficinaApiFactory.AdminClientSecret
        });

    public static string Admin(int validFromOffsetSeconds = -60) =>
        Create(
            [
                new Claim(JwtRegisteredClaimNames.Sub, "contract-test-admin"),
                new Claim("role", "admin")
            ],
            validFromOffsetSeconds: validFromOffsetSeconds);

    public static string Customer(Guid customerId, int validFromOffsetSeconds = -60) =>
        CustomerWithSubject(customerId.ToString(), validFromOffsetSeconds);

    public static string CustomerWithSubject(string subject, int validFromOffsetSeconds = -60) =>
        Create(
            [
                new Claim(JwtRegisteredClaimNames.Sub, subject),
                new Claim("role", "customer"),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            ],
            validFromOffsetSeconds: validFromOffsetSeconds,
            lifetimeSeconds: 1800);

    public static string Create(
        IEnumerable<Claim> claims,
        string issuer = OficinaApiFactory.JwtIssuer,
        string audience = OficinaApiFactory.JwtAudience,
        string signingKey = OficinaApiFactory.JwtSigningKey,
        int validFromOffsetSeconds = -60,
        int lifetimeSeconds = 900)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims,
            notBefore: now.AddSeconds(validFromOffsetSeconds),
            expires: now.AddSeconds(validFromOffsetSeconds + lifetimeSeconds),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
