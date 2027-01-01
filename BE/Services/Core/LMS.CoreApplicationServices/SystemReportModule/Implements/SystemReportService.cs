using LMS.Constants;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.SystemReportModule.Abstracts;
using LMS.CoreApplicationServices.SystemReportModule.Dtos;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.SystemReportModule.Implements;

/// <summary>Tổng quan hệ thống và nhật ký cho admin (tương ứng "Site administration → Reports" của Moodle).</summary>
public sealed class SystemReportService : ISystemReportService
{
    private readonly LmsDbContext _db;
    private readonly TimeProvider _clock;
    public SystemReportService(LmsDbContext db, TimeProvider? clock = null) { _db = db; _clock = clock ?? TimeProvider.System; }

    private static DateTime Utc(DateTime v) => DateTime.SpecifyKind(v, DateTimeKind.Utc);
    private static AuditLogDto Dto(LMS.Core.Domain.Entities.AuditLog a)
        => new(a.Id, Utc(a.At), a.ActorId, a.ActorName, a.Action, a.TargetType, a.TargetId, a.Detail);

    public async Task<SystemOverviewDto> OverviewAsync(CancellationToken ct)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var since = now.AddDays(-7);
        var users = await _db.Users.AsNoTracking().Select(u => new { u.Id, u.Role, u.IsLocked, u.MustChangePassword, u.LastLoginAt }).ToListAsync(ct);
        var roles = new[] { Roles.Admin, Roles.Lecturer, Roles.Student }
            .Select(r => new RoleCount(r, users.Count(u => u.Role == r), users.Count(u => u.Role == r && u.IsLocked))).ToList();
        var courses = await _db.Courses.AsNoTracking().Select(c => new { c.IsHidden, c.DeletedAt }).ToListAsync(ct);
        var accessed = await _db.CourseAccesses.AsNoTracking().Where(a => a.LastAccessAt >= since).Select(a => a.UserId).Distinct().ToListAsync(ct);
        var active = users.Where(u => u.LastLoginAt >= since).Select(u => u.Id).Union(accessed).ToHashSet();
        var studentIds = users.Where(u => u.Role == Roles.Student).Select(u => u.Id).ToHashSet();
        // Cột biểu đồ theo ngày Việt Nam: đăng nhập lúc 6 giờ sáng không bị tính sang hôm trước.
        var firstDay = VietnamTime.FromUtc(now).Date.AddDays(-6);
        var start = VietnamTime.DayStartUtc(firstDay);
        var logins = await _db.AuditLogs.AsNoTracking()
            .Where(a => a.At >= start && (a.Action == AuditAction.LoginSuccess || a.Action == AuditAction.LoginFailed))
            .Select(a => new { a.At, a.Action }).ToListAsync(ct);
        var days = Enumerable.Range(0, 7).Select(i => firstDay.AddDays(i)).Select(d => new DailyLogins(d.ToString("yyyy-MM-dd"),
            logins.Count(l => VietnamTime.FromUtc(l.At).Date == d && l.Action == AuditAction.LoginSuccess),
            logins.Count(l => VietnamTime.FromUtc(l.At).Date == d && l.Action == AuditAction.LoginFailed))).ToList();
        var recent = await _db.AuditLogs.AsNoTracking().OrderByDescending(a => a.At).ThenByDescending(a => a.Id).Take(8).ToListAsync(ct);
        return new(users.Count, users.Count(u => u.IsLocked), users.Count(u => u.MustChangePassword), roles,
            courses.Count(c => c.DeletedAt == null && !c.IsHidden), courses.Count(c => c.DeletedAt == null && c.IsHidden),
            courses.Count(c => c.DeletedAt != null), await _db.Enrollments.CountAsync(e => e.Course.DeletedAt == null, ct),
            active.Count, active.Count(studentIds.Contains), users.Count(u => u.LastLoginAt == null && u.Role != Roles.Admin),
            days, recent.Select(Dto).ToList(), now);
    }

    public async Task<AuditLogPage> AuditAsync(string? actor, string? action, DateTime? from, DateTime? to, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 100000); pageSize = Math.Clamp(pageSize, 1, 200);
        if (from is not null && to is not null && from > to) throw new AppException(400, "Ngày bắt đầu phải trước ngày kết thúc");
        var q = _db.AuditLogs.AsNoTracking();
        var who = actor?.Trim().ToLower() ?? "";
        if (who.Length > 100) throw new AppException(400, "Tên người thực hiện tối đa 100 ký tự");
        if (who.Length > 0) q = q.Where(a => a.ActorName.ToLower().Contains(who) || a.Detail.ToLower().Contains(who));
        var act = action?.Trim() ?? "";
        if (act.Length > 0) q = act.Contains('.') ? q.Where(a => a.Action == act) : q.Where(a => a.Action.StartsWith(act + "."));
        if (from is DateTime f) { var start = VietnamTime.DayStartUtc(f); q = q.Where(a => a.At >= start); }
        if (to is DateTime t) { var end = VietnamTime.DayStartUtc(t.Date.AddDays(1)); q = q.Where(a => a.At < end); }
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.At).ThenByDescending(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var actions = typeof(AuditAction).GetFields().Select(x => (string)x.GetRawConstantValue()!).ToList();
        return new(total, page, pageSize, items.Select(Dto).ToList(), actions);
    }
}
