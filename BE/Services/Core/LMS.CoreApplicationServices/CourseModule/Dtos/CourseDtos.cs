namespace LMS.CoreApplicationServices.CourseModule.Dtos;
public record CourseCreateRequest(string Code, string Title, string? Description, string? Category = null, string? Semester = null);
/// <summary>Category/Semester null = giữ nguyên giá trị cũ.</summary>
public record CourseUpdateRequest(string Title, string? Description, string? Category = null, string? Semester = null);
public record EnrollmentStudentDto(int StudentId, string Username, string FullName, DateTime EnrolledAt,
    string? Email = null, bool IsLocked = false, int PublishedQuizCount = 0, int CompletedQuizCount = 0,
    double QuizCompletionPercent = 0, decimal? AverageScore = null, string LearningStatus = "NotStarted");
public record CourseDto(int Id, string Code, string Title, string Description, string? JoinCode, int LecturerId, int EnrollmentCount = 0,
    string Category = "", string Semester = "", string LecturerName = "", DateTime? LastAccessAt = null, bool IsHidden = false);
public record EnrollmentRequest(string JoinCode);
public record EnrollmentDto(int CourseId, int StudentId, DateTime EnrolledAt);
public record TopicRequest(string Name);
public record TopicDto(int Id, int CourseId, string Name, string Summary = "", int SortOrder = 0, bool IsHidden = false,
    DateTime? AvailableFrom = null, DateTime? AvailableUntil = null, int? RequiredQuizId = null, decimal? RequiredScore = null,
    bool Locked = false, string? LockReason = null);
/// <summary>Cấu hình chủ đề (FR19, FR31). Thời gian theo UTC; RequiredQuizId + RequiredScore: chỉ mở khi đạt điểm Quiz đó.</summary>
public record TopicSettingsRequest(string? Summary, bool IsHidden, DateTime? AvailableFrom, DateTime? AvailableUntil,
    int? RequiredQuizId, decimal? RequiredScore);
public record TopicOrderRequest(List<int> TopicIds);
/// <summary>Ghi danh theo danh sách (FR32): mỗi dòng là username hoặc email của sinh viên.</summary>
public record BulkEnrollRequest(List<string> Identifiers);
public record BulkEnrollRow(string Identifier, string Status, string? Username = null, string? FullName = null);
public record CourseCopyRequest(int TargetCourseId);
public record CourseCopyResult(int Topics, int Materials, int Resources, int Questions, int Quizzes, int Assignments);
