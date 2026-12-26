namespace LMS.CoreApplicationServices.AdminCourseModule.Dtos;

/// <summary>Một khóa học trong trang quản trị. DeletedAt khác null = đang ở thùng rác.</summary>
public record AdminCourseDto(int Id, string Code, string Title, string Description, string Category, string Semester,
    int LecturerId, string LecturerName, string LecturerUsername, int EnrollmentCount, bool IsHidden, DateTime? DeletedAt);
public record AdminCourseListDto(int Total, int Page, int PageSize, List<AdminCourseDto> Items);
/// <summary>Admin tạo khóa học và gán giảng viên phụ trách.</summary>
public record AdminCourseCreateRequest(string Code, string Title, int LecturerId, string? Description = null, string? Category = null,
    string? Semester = null, bool IsHidden = false);
public record AdminCourseUpdateRequest(string Title, int LecturerId, string? Description = null, string? Category = null, string? Semester = null);
public record CourseVisibilityRequest(bool IsHidden);
/// <summary>Xóa khóa học cần nhập lại đúng mã khóa học để xác nhận.</summary>
public record CourseDeleteRequest(string ConfirmCode);
