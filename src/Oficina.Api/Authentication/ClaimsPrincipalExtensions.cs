using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Oficina.Api.Authentication;

public static class ClaimsPrincipalExtensions
{
    public static Guid? CustomerId(this ClaimsPrincipal user) =>
        user.IsInRole(UserRoles.Customer)
        && Guid.TryParse(user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var subject)
            ? subject
            : null;
}
