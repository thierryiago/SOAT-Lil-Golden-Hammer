using Microsoft.OpenApi.Models;
using Oficina.Application.Common;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Oficina.Api.OpenApi;

public sealed class CorrelationOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = CorrelationId.HeaderName,
            In = ParameterLocation.Header,
            Required = false,
            Description = "Optional opaque correlation identifier. Invalid or personal-document values are replaced. The effective identifier is returned in the response.",
            Schema = new OpenApiSchema { Type = "string", MinLength = 1, MaxLength = 128, Pattern = CorrelationId.HeaderPattern }
        });
        foreach (var response in operation.Responses.Values)
            response.Headers[CorrelationId.HeaderName] = new OpenApiHeader
            {
                Description = "Effective request correlation identifier.",
                Schema = new OpenApiSchema { Type = "string" }
            };
    }
}
