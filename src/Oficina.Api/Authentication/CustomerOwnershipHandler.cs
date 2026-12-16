using Microsoft.AspNetCore.Authorization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Oficina.Api.Authentication;

public sealed class CustomerOwnershipHandler : AuthorizationHandler<CustomerOwnershipRequirement, Guid>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        CustomerOwnershipRequirement requirement,
        Guid customerId)
    {
        if (context.User.IsInRole(UserRoles.Admin) || IsTheCustomer(context.User, customerId))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }

    private static bool IsTheCustomer(ClaimsPrincipal user, Guid customerId) =>
        user.IsInRole(UserRoles.Customer)
        && Guid.TryParse(user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var subject)
        && subject == customerId;
}
