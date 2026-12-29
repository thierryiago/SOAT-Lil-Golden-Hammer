using Microsoft.AspNetCore.Authorization;

namespace Oficina.Api.Authentication;

public sealed class CustomerOwnershipHandler : AuthorizationHandler<CustomerOwnershipRequirement, Guid>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        CustomerOwnershipRequirement requirement,
        Guid customerId)
    {
        if (context.User.IsInRole(UserRoles.Admin) || context.User.CustomerId() == customerId)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
