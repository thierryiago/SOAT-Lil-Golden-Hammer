using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Oficina.Api.Authentication;
using Oficina.Api.Configuration;
using Oficina.Api.OpenApi;
using Oficina.Api.Observability;
using Oficina.Application;
using Oficina.Application.Common;
using Oficina.Domain.Stocks;
using Oficina.Infrastructure;
using Oficina.Infrastructure.Persistence;
using System.Text;

DotEnvLoader.LoadFromProjectRoot();
var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsEnvironment("Testing"))
    builder.Configuration["Telemetry:ExportEnabled"] = "false";
builder.AddOficinaObservability();

builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("Database"), builder.Configuration);
builder.Services.AddControllers();
builder.Services.AddApplication();
builder.Services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
builder.Services.AddOptions<JwtOptions>()
    .BindConfiguration(JwtOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<AdminClientOptions>, AdminClientOptionsValidator>();
builder.Services.AddOptions<AdminClientOptions>()
    .BindConfiguration(AdminClientOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<AdminClientCredentials>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAccessTokenGenerator, JwtAccessTokenGenerator>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((options, configuredOptions) =>
    {
        var jwtOptions = configuredOptions.Value;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = UserRoles.ClaimType
        };
    });
builder.Services.AddSingleton<IAuthorizationHandler, CustomerOwnershipHandler>();
builder.Services.AddAuthorization(AuthorizationPolicies.Configure);
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(
        "postgres",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["ready"]);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Oficina API",
        Version = "v1",
        Description = "MVP RESTful para gestao de clientes, pecas e ordens de servico."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Informe somente o access token JWT."
    });
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "Oficina.Api.xml"));
    options.OperationFilter<BearerSecurityOperationFilter>();
    options.OperationFilter<CorrelationOperationFilter>();
});
var app = builder.Build();

app.UseRouting();
app.UseMiddleware<CorrelationMiddleware>();
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        var statusCode = exception switch
        {
            KeyNotFoundException => StatusCodes.Status404NotFound,
            ConflictException => StatusCodes.Status409Conflict,
            InsufficientStockException => StatusCodes.Status409Conflict,
            ArgumentException or InvalidOperationException => StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status500InternalServerError
        };

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(new
        {
            title = "It was not possible to process the request.",
            status = statusCode,
            detail = statusCode == StatusCodes.Status500InternalServerError
                ? null
                : exception?.Message,
            traceId = context.TraceIdentifier
        });
    });
});

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Oficina API v1");
});

// Desligado no container/K8s (HttpsRedirection__Enabled=false): o TLS termina no proxy/ingress.
if (app.Configuration.GetValue("HttpsRedirection:Enabled", true))
{
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
// /health e /health/live nao consultam dependencias; somente /health/ready verifica o Postgres.
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false, AllowCachingResponses = false });
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false, AllowCachingResponses = false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    AllowCachingResponses = false
});
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
app.MapControllers();

await app.RunAsync();

public partial class Program;
