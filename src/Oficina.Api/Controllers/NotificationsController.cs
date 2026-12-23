using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Oficina.Api.Authentication;
using Oficina.Application.Notifications;
using System.Diagnostics.CodeAnalysis;

namespace Oficina.Api.Controllers;

[ApiController]
[Route("api/v1/notifications")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[ExcludeFromCodeCoverage]
public sealed class NotificationsController(INotificationEmailSender notificationEmailSender) : ControllerBase
{
    private readonly INotificationEmailSender _notificationEmailSender = notificationEmailSender;

    [HttpPost("email", Name = "SendEmailNotification")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendEmail(
        SendEmailNotificationRequest request,
        CancellationToken cancellationToken)
    {
        await _notificationEmailSender.SendEmailAsync(request, cancellationToken);
        return NoContent();
    }
}
