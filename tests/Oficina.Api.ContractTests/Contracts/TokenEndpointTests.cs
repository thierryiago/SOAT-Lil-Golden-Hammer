using Oficina.Api.Authentication;
using Oficina.Api.ContractTests.Infrastructure;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace Oficina.Api.ContractTests.Contracts;

public sealed class TokenEndpointTests(OficinaApiFactory factory) : IClassFixture<OficinaApiFactory>
{
    private const string TokenRoute = "/api/v1/auth/token";

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Token_endpoint_should_issue_an_admin_jwt_to_the_technical_client()
    {
        var response = await _client.RequestAdminTokenAsync();
        var tokenResponse = await response.Content.ReadFromJsonAsync<AccessTokenResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(tokenResponse);
        Assert.Equal("Bearer", tokenResponse.TokenType);
        Assert.True(tokenResponse.ExpiresAt > DateTimeOffset.UtcNow);

        var token = new JwtSecurityTokenHandler().ReadJwtToken(tokenResponse.AccessToken);
        Assert.Equal(OficinaApiFactory.JwtIssuer, token.Issuer);
        Assert.Contains(OficinaApiFactory.JwtAudience, token.Audiences);
        Assert.Equal("oficina-admin", token.Subject);
        Assert.Equal("admin", Assert.Single(token.Claims, claim => claim.Type is "role" or "roles").Value);
    }

    [Theory]
    [InlineData(OficinaApiFactory.AdminClientId, "wrong-secret")]
    [InlineData("wrong-client", OficinaApiFactory.AdminClientSecret)]
    [InlineData(OficinaApiFactory.AdminClientId, "")]
    [InlineData("", OficinaApiFactory.AdminClientSecret)]
    [InlineData(OficinaApiFactory.AdminClientId, null)]
    [InlineData(null, null)]
    public async Task Token_endpoint_should_reject_invalid_credentials(string? clientId, string? clientSecret)
    {
        var response = await _client.PostAsJsonAsync(TokenRoute, new { clientId, clientSecret });

        await AssertRejectedAsync(response);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    public async Task Token_endpoint_should_reject_a_body_without_credentials(string body)
    {
        var response = await _client.PostAsync(TokenRoute, new StringContent(body, Encoding.UTF8, "application/json"));

        await AssertRejectedAsync(response);
    }

    [Fact]
    public async Task Token_endpoint_should_reject_a_request_without_body()
    {
        var response = await _client.PostAsync(TokenRoute, content: null);

        await AssertRejectedAsync(response);
    }

    private static async Task AssertRejectedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain("accessToken", await response.Content.ReadAsStringAsync());
    }
}
