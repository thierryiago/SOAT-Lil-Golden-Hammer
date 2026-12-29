using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Oficina.Api.Authentication;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Oficina.Api.OpenApi;

public sealed class BearerSecurityOperationFilter : IOperationFilter
{
    public const string AdminProfile = "Perfil exigido: admin.";
    public const string AdminOrCustomerProfile =
        "Perfis aceitos: admin ou cliente. O cliente acessa só os próprios dados.";

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var actionAttributes = context.MethodInfo.GetCustomAttributes(true);
        var controllerAttributes = context.MethodInfo.DeclaringType?.GetCustomAttributes(true) ?? [];

        if (actionAttributes.OfType<IAllowAnonymous>().Any()
            || controllerAttributes.OfType<IAllowAnonymous>().Any())
        {
            return;
        }

        var policies = actionAttributes.OfType<IAuthorizeData>()
            .Concat(controllerAttributes.OfType<IAuthorizeData>())
            .ToList();
        if (policies.Count == 0)
        {
            return;
        }

        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            }] = []
        });

        var profile = ProfileOf(policies);
        if (profile is null)
        {
            return;
        }

        operation.Description = string.IsNullOrWhiteSpace(operation.Description)
            ? profile
            : $"{profile}\n\n{operation.Description}";
    }

    private static string? ProfileOf(IReadOnlyCollection<IAuthorizeData> policies)
    {
        if (policies.Any(policy => policy.Policy == AuthorizationPolicies.Admin))
        {
            return AdminProfile;
        }

        return policies.Any(policy => policy.Policy == AuthorizationPolicies.AdminOrCustomer)
            ? AdminOrCustomerProfile
            : null;
    }
}
