using Oficina.Api.Authentication;

namespace Oficina.Tests.Api;

public sealed class AdminClientOptionsValidatorTests
{
    private const string ValidSecret = "unit-tests-only-admin-client-secret-32-bytes";

    [Theory]
    [InlineData("", ValidSecret, "An admin client id is required.")]
    [InlineData("oficina-admin", "", "An admin client secret is required.")]
    [InlineData("oficina-admin", "short", "The admin client secret must contain at least 32 UTF-8 bytes.")]
    public void Validate_should_reject_invalid_settings(string clientId, string clientSecret, string expectedError)
    {
        var options = new AdminClientOptions { ClientId = clientId, ClientSecret = clientSecret };

        var result = new AdminClientOptionsValidator().Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(expectedError, result.Failures);
    }

    [Fact]
    public void Validate_should_accept_valid_options()
    {
        var options = new AdminClientOptions { ClientId = "oficina-admin", ClientSecret = ValidSecret };

        var result = new AdminClientOptionsValidator().Validate(null, options);

        Assert.True(result.Succeeded);
    }
}
