using LMS.Constants;

namespace LMS.Core.Domain.Entities;

public sealed class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Email { get; set; }
    public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.Student;
    public bool IsLocked { get; set; }
    public int SecurityVersion { get; set; }
    // Bắt đổi mật khẩu ở lần đăng nhập kế tiếp (tài khoản do admin cấp hoặc vừa đặt lại mật khẩu).
    public bool MustChangePassword { get; set; }
    public DateTime? LastLoginAt { get; set; }
}
public sealed class Course
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string JoinCode { get; set; } = "";
    // Hiển thị như HUCE LMS: nhóm chuyên môn (danh mục) và học kỳ, VD "HK1 2026-2027".
    public string Category { get; set; } = "";
    public string Semester { get; set; } = "";
    // Ẩn: sinh viên không thấy và không vào được. DeletedAt: đã xóa (vào thùng rác), admin có thể khôi phục.
    public bool IsHidden { get; set; }
    public DateTime? DeletedAt { get; set; }
    public int LecturerId { get; set; }
    public User Lecturer { get; set; } = null!;
}
public sealed class Enrollment
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int StudentId { get; set; }
    public User Student { get; set; } = null!;
    public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;
}
public sealed class Topic
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public string Name { get; set; } = "";
    // FR19, FR31: tóm tắt, thứ tự, ẩn/hiện và giới hạn truy cập theo ngày giờ hoặc theo điểm Quiz.
    public string Summary { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsHidden { get; set; }
    public DateTime? AvailableFrom { get; set; }
    public DateTime? AvailableUntil { get; set; }
    public int? RequiredQuizId { get; set; }
    public decimal? RequiredScore { get; set; }
}
public sealed class LearningMaterial
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int TopicId { get; set; }
    public Topic Topic { get; set; } = null!;
    public string Title { get; set; } = "";
    public string OriginalFileName { get; set; } = "";
    public string StoragePath { get; set; } = "";
    public string ExtractedText { get; set; } = "";
    public string FileFormat { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long? SizeBytes { get; set; }
    public int? UploadedById { get; set; }
    public User? UploadedBy { get; set; }
    public DateTime? UploadedAt { get; set; }
    public string ExtractionStatus { get; set; } = "Legacy";
    public string ExtractionMessage { get; set; } = "";
    public bool IsDeleted { get; set; }
}
public sealed class Question
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int TopicId { get; set; }
    public Topic Topic { get; set; } = null!;
    public int? MaterialId { get; set; }
    public LearningMaterial? Material { get; set; }
    public string Content { get; set; } = "";
    public string Explanation { get; set; } = "";
    public string Source { get; set; } = QuestionSource.Manual;
    public string? Difficulty { get; set; }
    public int? SourceChunkIndex { get; set; }
    public int? SourceStartCharacter { get; set; }
    public int? SourceEndCharacter { get; set; }
    public string Status { get; set; } = QuestionStatus.Draft;
    /// <summary>Single (mặc định), Multi hoặc TrueFalse (FR29).</summary>
    public string Type { get; set; } = QuestionType.Single;
    public int? CategoryId { get; set; }
    public QuestionCategory? Category { get; set; }
    public List<AnswerOption> Options { get; set; } = new();
}
public sealed class AnswerOption
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
    public string Content { get; set; } = "";
    public bool IsCorrect { get; set; }
}
public sealed class Quiz
{
    public int Id { get; set; }
    public int Revision { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = QuizStatus.Draft;
    public DateTime? PublishedAt { get; set; }
    // Chủ đề chứa Quiz trên trang khóa học; null = mục "Chung".
    public int? TopicId { get; set; }
    // Cấu hình theo Moodle (FR24). Giá trị mặc định giữ đúng hành vi cũ: không giới hạn giờ, 1 lượt, xem đủ kết quả.
    public DateTime? OpenAt { get; set; }
    public DateTime? CloseAt { get; set; }
    public int? TimeLimitMinutes { get; set; }
    public int MaxAttempts { get; set; } = 1;
    public string GradingMethod { get; set; } = LMS.Constants.GradingMethod.Highest;
    public decimal? PassGrade { get; set; }
    public bool ShuffleQuestions { get; set; }
    public bool ShuffleOptions { get; set; }
    public bool ReviewShowDetails { get; set; } = true;
    public bool ReviewShowAnswers { get; set; } = true;
    public List<QuizQuestion> QuizQuestions { get; set; } = new();
}
public sealed class QuizQuestion
{
    public int QuizId { get; set; }
    public Quiz Quiz { get; set; } = null!;
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
}
public sealed class QuizAttempt
{
    public int Id { get; set; }
    public int QuizId { get; set; }
    public Quiz Quiz { get; set; } = null!;
    public int StudentId { get; set; }
    public User Student { get; set; } = null!;
    public string Status { get; set; } = AttemptStatus.Submitted;
    public decimal Score { get; set; }
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    /// <summary>Lượt làm thứ mấy của sinh viên với Quiz này (bắt đầu từ 1).</summary>
    public int AttemptNo { get; set; } = 1;
    public DateTime? StartedAt { get; set; }
    /// <summary>Hạn nộp của lượt làm theo giờ máy chủ (UTC); null khi Quiz không giới hạn thời gian.</summary>
    public DateTime? DeadlineAt { get; set; }
    public List<StudentAnswer> StudentAnswers { get; set; } = new();
}
public sealed class StudentAnswer
{
    public int Id { get; set; }
    public int AttemptId { get; set; }
    public QuizAttempt Attempt { get; set; } = null!;
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
    public int SelectedOptionId { get; set; }
    public AnswerOption SelectedOption { get; set; } = null!;
    public bool IsCorrect { get; set; }
    /// <summary>Câu nhiều đáp án: mọi phương án đã chọn, cách nhau bằng dấu phẩy; SelectedOptionId là phương án đầu.</summary>
    public string SelectedOptionIds { get; set; } = "";
    /// <summary>Giải thích AI cho câu làm sai (FR33), lưu lại để không gọi AI lặp.</summary>
    public string? AiExplanation { get; set; }
}
public sealed class MaterialRecommendation
{
    public int Id { get; set; }
    public int AttemptId { get; set; }
    public QuizAttempt Attempt { get; set; } = null!;
    public int MaterialId { get; set; }
    public LearningMaterial Material { get; set; } = null!;
    public int TopicId { get; set; }
}
public sealed class AIGenerationLog
{
    public int Id { get; set; }
    public int MaterialId { get; set; }
    public LearningMaterial Material { get; set; } = null!;
    public string Status { get; set; } = "Failed";
    public string ErrorMessage { get; set; } = "";
    public int? RequestedQuestionCount { get; set; }
    public int? GeneratedQuestionCount { get; set; }
    public int? ChunkCount { get; set; }
    public int? ProviderRequestCount { get; set; }
    public long? DurationMilliseconds { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Thông báo của giảng viên trong khóa học (Announcements của Moodle, FR20).</summary>
public sealed class Announcement
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public bool IsPinned { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
/// <summary>Tài nguyên dạng liên kết hoặc video gắn vào chủ đề (URL/Page của Moodle, FR19).</summary>
public sealed class CourseResource
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int TopicId { get; set; }
    public Topic Topic { get; set; } = null!;
    public string Kind { get; set; } = ResourceKind.Url;
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
/// <summary>Bài tập nộp tệp/văn bản (Assignment của Moodle, FR21).</summary>
public sealed class Assignment
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int? TopicId { get; set; }
    public Topic? Topic { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime? AllowFrom { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? CutoffAt { get; set; }
    public bool AllowFile { get; set; } = true;
    public bool AllowText { get; set; }
    public int MaxFiles { get; set; } = 1;
    public long MaxBytes { get; set; } = 5_000_000;
    public decimal MaxGrade { get; set; } = 10m;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<AssignmentSubmission> Submissions { get; set; } = new();
}
public sealed class AssignmentSubmission
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public Assignment Assignment { get; set; } = null!;
    public int StudentId { get; set; }
    public User Student { get; set; } = null!;
    public string Text { get; set; } = "";
    public string Status { get; set; } = SubmissionStatus.Submitted;
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public decimal? Grade { get; set; }
    public string Feedback { get; set; } = "";
    public DateTime? GradedAt { get; set; }
    public int? GradedById { get; set; }
    public User? GradedBy { get; set; }
    public List<SubmissionFile> Files { get; set; } = new();
}
public sealed class SubmissionFile
{
    public int Id { get; set; }
    public int SubmissionId { get; set; }
    public AssignmentSubmission Submission { get; set; } = null!;
    public string OriginalName { get; set; } = "";
    public string StoredName { get; set; } = "";
    public long SizeBytes { get; set; }
    public string ContentType { get; set; } = "";
}
/// <summary>Trọng số một cột điểm (Quiz hoặc bài tập) trong sổ điểm khóa học (FR26).</summary>
public sealed class GradeItem
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public string SourceType { get; set; } = GradeSource.Quiz;
    public int SourceId { get; set; }
    public decimal Weight { get; set; }
}

/// <summary>Danh mục câu hỏi trong ngân hàng câu hỏi của khóa học (FR29).</summary>
public sealed class QuestionCategory
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public string Name { get; set; } = "";
}
/// <summary>Thông báo trong hệ thống cho từng người dùng (FR27).</summary>
public sealed class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int? CourseId { get; set; }
    public string Type { get; set; } = "";
    public int? RefId { get; set; }
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}
/// <summary>Chủ đề thảo luận trong diễn đàn khóa học (FR28).</summary>
public sealed class ForumThread
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public string Title { get; set; } = "";
    public bool IsHidden { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastPostAt { get; set; } = DateTime.UtcNow;
    public List<ForumPost> Posts { get; set; } = new();
}
public sealed class ForumPost
{
    public int Id { get; set; }
    public int ThreadId { get; set; }
    public ForumThread Thread { get; set; } = null!;
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public string Body { get; set; } = "";
    public bool IsHidden { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
/// <summary>Bật/tắt từng tính năng AI theo khóa học (FR37).</summary>
public sealed class CourseAiSetting
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public string Feature { get; set; } = "";
    public bool Enabled { get; set; }
}
/// <summary>Tóm tắt học liệu do AI tạo (FR34).</summary>
public sealed class MaterialSummary
{
    public int Id { get; set; }
    public int MaterialId { get; set; }
    public LearningMaterial Material { get; set; } = null!;
    public string Summary { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
/// <summary>Nhật ký gọi AI cho các tính năng ngoài sinh câu hỏi (NFR15): không lưu nội dung gửi đi.</summary>
public sealed class AiUsageLog
{
    public int Id { get; set; }
    public int? CourseId { get; set; }
    public int UserId { get; set; }
    public string Feature { get; set; } = "";
    public string Status { get; set; } = "";
    public int ProviderRequestCount { get; set; }
    public long DurationMilliseconds { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
/// <summary>Lần truy cập gần nhất của một người vào khóa học (danh sách thành viên, khóa học truy cập gần đây).</summary>
public sealed class CourseAccess
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int UserId { get; set; }
    public DateTime LastAccessAt { get; set; }
}
/// <summary>Nhóm chuyên môn (danh mục khóa học) do admin quản lý; giảng viên chọn khi tạo khóa học.</summary>
public sealed class CourseCategory
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int SortOrder { get; set; }
}
/// <summary>Nhật ký hệ thống: đăng nhập và các thao tác quản trị. ActorId null = chưa xác định người (VD: đăng nhập sai).</summary>
public sealed class AuditLog
{
    public int Id { get; set; }
    public DateTime At { get; set; }
    public int? ActorId { get; set; }
    public string ActorName { get; set; } = "";
    public string Action { get; set; } = "";
    public string TargetType { get; set; } = "";
    public int? TargetId { get; set; }
    public string Detail { get; set; } = "";
}
