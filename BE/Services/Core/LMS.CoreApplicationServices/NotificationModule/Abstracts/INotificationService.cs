using LMS.CoreApplicationServices.NotificationModule.Dtos;

namespace LMS.CoreApplicationServices.NotificationModule.Abstracts;

/// <summary>UC17 mở rộng (FR27): thông báo trong hệ thống khi có thông báo, bài tập, Quiz, điểm hoặc trả lời diễn đàn mới.</summary>
public interface INotificationService
{
    Task<NotificationListDto> MineAsync(int userId, bool unreadOnly, CancellationToken ct);
    Task<int> MarkReadAsync(int userId, MarkReadRequest request, CancellationToken ct);
}
