using Microsoft.AspNetCore.Authorization;

namespace Oficina.Api.Authentication;

public static class AuthorizationPolicies
{
    public const string Admin = "Admin";
    public const string Customer = "Customer";
    public const string AdminOrCustomer = "AdminOrCustomer";
    public const string CustomerOwnership = "CustomerOwnership";

    public static void Configure(AuthorizationOptions options)
    {
        options.AddPolicy(Admin, policy => policy.RequireRole(UserRoles.Admin));
        options.AddPolicy(Customer, policy => policy.RequireRole(UserRoles.Customer));
        options.AddPolicy(AdminOrCustomer, policy => policy.RequireRole(UserRoles.Admin, UserRoles.Customer));
        options.AddPolicy(CustomerOwnership, policy => policy.AddRequirements(new CustomerOwnershipRequirement()));
    }
}
