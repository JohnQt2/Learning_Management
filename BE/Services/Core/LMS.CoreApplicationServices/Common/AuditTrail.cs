using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;

namespace LMS.CoreApplicationServices.Common;

/// <summary>Ghi một dòng nhật ký hệ thống. Chỉ thêm vào DbContext; nơi gọi tự lưu cùng thay đổi của mình.</summary>
public static class AuditTrail
{
    public static void Add(LmsDbContext db, int? actorId, string actorName, string action, string targetType = "", int? targetId = null,
        string detail = "", DateTime? at = null)
    {
        static string Cut(string? value, int max) => string.IsNullOrEmpty(value) ? "" : value.Length <= max ? value : value[..max];
        db.AuditLogs.Add(new AuditLog
        {
            At = at ?? DateTime.UtcNow, ActorId = actorId, ActorName = Cut(actorName, 100), Action = Cut(action, 60),
            TargetType = Cut(targetType, 40), TargetId = targetId, Detail = Cut(detail, 500)
        });
    }

    /// <summary>Tên hiển thị của người thực hiện ("username (Họ tên)") để nhật ký vẫn đọc được khi tài khoản đổi tên.</summary>
    public static string NameOf(User? user) => user is null ? "" : $"{user.Username} ({user.FullName})";
}
