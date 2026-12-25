using LMS.CoreApplicationServices.NotificationModule.Abstracts;
using LMS.CoreApplicationServices.NotificationModule.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LMS.Core.API.Controllers;

[ApiController]
[Authorize]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationService _notifications;
    public NotificationsController(INotificationService notifications) => _notifications = notifications;

    [HttpGet("api/me/notifications")]
    public async Task<IActionResult> Mine([FromQuery] bool unreadOnly = false, CancellationToken ct = default)
        => Ok(await _notifications.MineAsync(CurrentUser.Id(User), unreadOnly, ct));
    [HttpPost("api/me/notifications/read")]
    public async Task<IActionResult> Read([FromBody] MarkReadRequest r, CancellationToken ct)
        => Ok(new { updated = await _notifications.MarkReadAsync(CurrentUser.Id(User), r, ct) });
}
