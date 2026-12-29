using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.Common;

/// <summary>Tạo thông báo trong hệ thống (FR27). Chỉ thêm vào DbContext; nơi gọi lưu cùng giao dịch của nghiệp vụ.</summary>
public static class Notifier
{
    /// <summary>Không báo khi sinh viên chưa thấy được nội dung: khóa học ẩn/đã xóa, chủ đề ẩn hoặc chưa đến giờ mở.</summary>
    public static async Task ForCourseStudentsAsync(LmsDbContext db, int courseId, string type, int? refId, string message, DateTime now, CancellationToken ct, int? topicId = null)
    {
        if (!await db.Courses.AnyAsync(c => c.Id == courseId && !c.IsHidden && c.DeletedAt == null, ct)) return;
        if (topicId is int topic && await db.Topics.AnyAsync(t => t.Id == topic && (t.IsHidden || (t.AvailableFrom != null && t.AvailableFrom > now)), ct)) return;
        var students = await db.Enrollments.AsNoTracking().Where(e => e.CourseId == courseId).Select(e => e.StudentId).ToListAsync(ct);
        foreach (var id in students) ForUser(db, id, courseId, type, refId, message, now);
    }
    public static void ForUser(LmsDbContext db, int userId, int? courseId, string type, int? refId, string message, DateTime now)
        => db.Notifications.Add(new Notification
        {
            UserId = userId, CourseId = courseId, Type = type, RefId = refId, CreatedAt = now,
            Message = message.Length > 500 ? message[..497] + "..." : message
        });
}
