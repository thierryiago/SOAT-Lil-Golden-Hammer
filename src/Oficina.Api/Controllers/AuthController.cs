using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Oficina.Api.Authentication;
using System.Diagnostics.CodeAnalysis;

namespace Oficina.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[ExcludeFromCodeCoverage]
public sealed class AuthController(
    IAccessTokenGenerator tokens,
    AdminClientCredentials adminClient) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("token", Name = "IssueTechnicalToken")]
    [ProducesResponseType(typeof(AccessTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<AccessTokenResponse> Issue(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AccessTokenRequest? request) =>
        adminClient.Matches(request) ? Ok(tokens.Generate()) : Unauthorized();
}
