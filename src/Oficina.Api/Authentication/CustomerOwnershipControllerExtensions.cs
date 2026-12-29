using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Oficina.Api.Authentication;

public static class CustomerOwnershipControllerExtensions
{
    public static Task<IActionResult> ForOwnerAsync<TResource>(
        this ControllerBase controller,
        IAuthorizationService authorization,
        TResource? resource,
        Func<TResource, Guid> customerId,
        Func<TResource, IActionResult> onAuthorized)
        where TResource : class =>
        controller.ForOwnerAsync(
            authorization,
            resource,
            customerId,
            authorized => Task.FromResult(onAuthorized(authorized)));

    public static async Task<IActionResult> ForOwnerAsync<TResource>(
        this ControllerBase controller,
        IAuthorizationService authorization,
        TResource? resource,
        Func<TResource, Guid> customerId,
        Func<TResource, Task<IActionResult>> onAuthorized)
        where TResource : class
    {
        if (resource is null)
        {
            return controller.NotFound();
        }

        var ownership = await authorization.AuthorizeAsync(
            controller.User,
            customerId(resource),
            AuthorizationPolicies.CustomerOwnership);
        return ownership.Succeeded ? await onAuthorized(resource) : controller.Forbid();
    }
}
