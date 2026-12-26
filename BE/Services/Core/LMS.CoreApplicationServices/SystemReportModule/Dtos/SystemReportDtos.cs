namespace LMS.CoreApplicationServices.SystemReportModule.Dtos;

public record RoleCount(string Role, int Total, int Locked);
public record DailyLogins(string Date, int Success, int Failed);
public record AuditLogDto(int Id, DateTime At, int? ActorId, string ActorName, string Action, string TargetType, int? TargetId, string Detail);
/// <summary>Trang tổng quan hệ thống của admin. ActiveUsers7d: người đăng nhập hoặc vào khóa học trong 7 ngày gần nhất.</summary>
public record SystemOverviewDto(int TotalUsers, int LockedUsers, int MustChangePassword, List<RoleCount> Roles,
    int ActiveCourses, int HiddenCourses, int DeletedCourses, int Enrollments, int ActiveUsers7d, int ActiveStudents7d,
    int NeverLoggedIn, List<DailyLogins> Logins7d, List<AuditLogDto> RecentActions, DateTime GeneratedAt);
public record AuditLogPage(int Total, int Page, int PageSize, List<AuditLogDto> Items, List<string> Actions);
