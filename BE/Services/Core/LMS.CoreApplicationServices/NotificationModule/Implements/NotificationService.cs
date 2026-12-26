using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.NotificationModule.Abstracts;
using LMS.CoreApplicationServices.NotificationModule.Dtos;
using LMS.CoreApplicationServices.QuizModule.Implements;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.NotificationModule.Implements;

public sealed class NotificationService : INotificationService
{
    private const int PageSize = 30;
    private readonly LmsDbContext _db;
    private readonly TimeProvider _clock;
    public NotificationService(LmsDbContext db, TimeProvider? clock = null) { _db = db; _clock = clock ?? TimeProvider.System; }

    public async Task<NotificationListDto> MineAsync(int userId, bool unreadOnly, CancellationToken ct)
    {
        var query = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        var unread = await query.CountAsync(n => n.ReadAt == null, ct);
        if (unreadOnly) query = query.Where(n => n.ReadAt == null);
        var items = await query.OrderByDescending(n => n.Id).Take(PageSize).ToListAsync(ct);
        return new(unread, items.Select(n => new NotificationDto(n.Id, n.Type, n.CourseId, n.RefId, n.Message,
            QuizService.AsUtc(n.CreatedAt)!.Value, n.ReadAt != null)).ToList());
    }

    public async Task<int> MarkReadAsync(int userId, MarkReadRequest request, CancellationToken ct)
    {
        var ids = request.Ids ?? new List<int>();
        var query = _db.Notifications.Where(n => n.UserId == userId && n.ReadAt == null);
        if (ids.Count > 0) query = query.Where(n => ids.Contains(n.Id));
        var items = await query.ToListAsync(ct);
        var now = _clock.GetUtcNow().UtcDateTime;
        foreach (var n in items) n.ReadAt = now;
        await _db.SaveChangesAsync(ct);
        return items.Count;
    }
}
