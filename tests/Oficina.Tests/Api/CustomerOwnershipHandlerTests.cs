using Microsoft.AspNetCore.Authorization;
using Oficina.Api.Authentication;
using System.Security.Claims;

namespace Oficina.Tests.Api;

public sealed class CustomerOwnershipHandlerTests
{
    private static readonly Guid CustomerId = Guid.Parse("8a1c6e2f-3b4d-4e5f-9a0b-1c2d3e4f5a6b");

    [Fact]
    public async Task Admin_should_access_any_customer_resource()
    {
        Assert.True(await IsAuthorizedAsync(User(("sub", "oficina-admin"), ("role", "admin")), CustomerId));
    }

    [Fact]
    public async Task Customer_should_access_its_own_resources()
    {
        Assert.True(await IsAuthorizedAsync(User(("sub", CustomerId.ToString()), ("role", "customer")), CustomerId));
    }

    [Fact]
    public async Task Customer_should_not_access_another_customer_resources()
    {
        Assert.False(await IsAuthorizedAsync(User(("sub", Guid.NewGuid().ToString()), ("role", "customer")), CustomerId));
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("")]
    public async Task Customer_with_an_invalid_subject_should_not_access_customer_resources(string subject)
    {
        Assert.False(await IsAuthorizedAsync(User(("sub", subject), ("role", "customer")), CustomerId));
    }

    [Fact]
    public async Task Customer_without_a_subject_should_not_access_customer_resources()
    {
        Assert.False(await IsAuthorizedAsync(User(("role", "customer")), CustomerId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("mechanic")]
    public async Task Token_without_a_known_role_should_not_access_even_matching_resources(string? role)
    {
        var user = role is null
            ? User(("sub", CustomerId.ToString()))
            : User(("sub", CustomerId.ToString()), ("role", role));

        Assert.False(await IsAuthorizedAsync(user, CustomerId));
    }

    private static async Task<bool> IsAuthorizedAsync(ClaimsPrincipal user, Guid customerId)
    {
        var requirement = new CustomerOwnershipRequirement();
        var context = new AuthorizationHandlerContext([requirement], user, customerId);

        await new CustomerOwnershipHandler().HandleAsync(context);

        return context.HasSucceeded;
    }

    private static ClaimsPrincipal User(params (string Type, string Value)[] claims) =>
        new(new ClaimsIdentity(
            claims.Select(claim => new Claim(claim.Type, claim.Value)),
            authenticationType: "Bearer",
            nameType: "sub",
            roleType: UserRoles.ClaimType));
}
