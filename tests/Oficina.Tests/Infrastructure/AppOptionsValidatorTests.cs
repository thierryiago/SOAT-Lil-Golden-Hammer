using Oficina.Infrastructure.Notifications;

namespace Oficina.Tests.Infrastructure;

public sealed class AppOptionsValidatorTests
{
    [Theory]
    [InlineData("https://oficina.example.test")]
    [InlineData("https://oficina.example.test/")]
    [InlineData("http://localhost:8080")]
    [InlineData("https://gateway.example.test/prod")]
    [InlineData("https://gateway.example.test/prod/")]
    public void Should_accept_http_urls_with_an_optional_path(string publicBaseUrl)
    {
        var result = new AppOptionsValidator().Validate(null, new AppOptions { PublicBaseUrl = publicBaseUrl });

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("https://user:pass@oficina.example.test")]
    [InlineData(" https://oficina.example.test")]
    [InlineData("https://oficina.example.test//prod")]
    [InlineData("https://oficina.example.test/prod/../admin")]
    [InlineData("https://oficina.example.test/prod?source=email")]
    [InlineData("https://oficina.example.test/prod#section")]
    [InlineData("https://oficina.example.test/./")]
    [InlineData("https://oficina.example.test?source=email")]
    public void Should_reject_values_that_are_not_plain_http_urls(string publicBaseUrl)
    {
        var result = new AppOptionsValidator().Validate(null, new AppOptions { PublicBaseUrl = publicBaseUrl });

        Assert.True(result.Failed);
    }
}
