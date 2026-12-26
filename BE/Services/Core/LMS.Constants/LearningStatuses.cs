namespace LMS.Constants;

/// <summary>Trạng thái câu hỏi trong ngân hàng câu hỏi (cột Questions.Status, tối đa 20 ký tự).</summary>
public static class QuestionStatus
{
    public const string Draft = "Draft";
    public const string Approved = "Approved";
    /// <summary>Câu Draft bị giảng viên loại bỏ: ẩn khỏi danh sách chọn Quiz, không xóa khỏi CSDL.</summary>
    public const string Rejected = "Rejected";
}

/// <summary>Nguồn tạo câu hỏi (cột Questions.Source).</summary>
public static class QuestionSource
{
    public const string Manual = "Manual";
    public const string AI = "AI";
}

/// <summary>Trạng thái Quiz (cột Quizzes.Status, tối đa 20 ký tự).</summary>
public static class QuizStatus
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    /// <summary>Quiz đã phát hành nhưng không nhận bài nộp mới; vẫn tính vào tiến độ và thống kê.</summary>
    public const string Closed = "Closed";

    /// <summary>Quiz đã đến tay sinh viên (Published hoặc Closed).</summary>
    public static bool IsReleased(string status) => status is Published or Closed;
}

/// <summary>Trạng thái lần làm bài (cột QuizAttempts.Status).</summary>
public static class AttemptStatus
{
    public const string Submitted = "Submitted";
    /// <summary>Lượt làm Quiz có giới hạn thời gian đã bắt đầu nhưng chưa nộp; không tính vào điểm và thống kê.</summary>
    public const string InProgress = "InProgress";
}

/// <summary>Cách tính điểm Quiz khi sinh viên làm nhiều lượt (giống Moodle: Highest grade / Last attempt).</summary>
public static class GradingMethod
{
    public const string Highest = "Highest";
    public const string Last = "Last";
    public static bool IsValid(string? value) => value is Highest or Last;
}

/// <summary>Trạng thái bài nộp của bài tập (cột AssignmentSubmissions.Status).</summary>
public static class SubmissionStatus
{
    public const string Submitted = "Submitted";
    /// <summary>Nộp sau hạn nộp nhưng trước hạn khóa (cut-off).</summary>
    public const string Late = "Late";
}

/// <summary>Loại tài nguyên không phải tệp gắn vào chủ đề (cột CourseResources.Kind).</summary>
public static class ResourceKind
{
    public const string Url = "Url";
    public const string Video = "Video";
}

/// <summary>Loại cột trong sổ điểm khóa học (cột GradeItems.SourceType).</summary>
public static class GradeSource
{
    public const string Quiz = "Quiz";
    public const string Assignment = "Assignment";
    public static bool IsValid(string? value) => value is Quiz or Assignment;
}

/// <summary>Loại câu hỏi (cột Questions.Type, FR29).</summary>
public static class QuestionType
{
    /// <summary>Một đáp án đúng trong 4 phương án (loại mặc định, dữ liệu cũ).</summary>
    public const string Single = "Single";
    /// <summary>Nhiều đáp án đúng trong 4–6 phương án; chấm đúng khi chọn đúng toàn bộ.</summary>
    public const string Multi = "Multi";
    /// <summary>Đúng/Sai: 2 phương án, một đáp án đúng.</summary>
    public const string TrueFalse = "TrueFalse";
    public static bool IsValid(string? value) => value is Single or Multi or TrueFalse;
}

/// <summary>Tính năng AI bật/tắt theo khóa học (bảng CourseAiSettings, FR37).</summary>
public static class AiFeature
{
    public const string Questions = "Questions";
    public const string Summary = "Summary";
    public const string Explain = "Explain";
    public const string Feedback = "Feedback";
    public static readonly string[] All = { Questions, Summary, Explain, Feedback };
    /// <summary>Sinh câu hỏi đã có từ trước nên bật sẵn; các tính năng mới tắt mặc định (NFR15).</summary>
    public static bool DefaultEnabled(string feature) => feature == Questions;
}

/// <summary>Loại thông báo trong hệ thống (bảng Notifications, FR27).</summary>
public static class NotificationType
{
    public const string Announcement = "Announcement";
    public const string Assignment = "Assignment";
    public const string Graded = "Graded";
    public const string Quiz = "Quiz";
    public const string ForumReply = "ForumReply";
}
/// <summary>Loại thao tác ghi vào nhật ký hệ thống.</summary>
public static class AuditAction
{
    public const string LoginSuccess = "Login.Success";
    public const string LoginFailed = "Login.Failed";
    public const string PasswordChanged = "Password.Changed";
    public const string UserCreate = "User.Create";
    public const string UserImport = "User.Import";
    public const string UserUpdate = "User.Update";
    public const string UserLock = "User.Lock";
    public const string UserUnlock = "User.Unlock";
    public const string UserResetPassword = "User.ResetPassword";
    public const string CourseCreate = "Course.Create";
    public const string CourseUpdate = "Course.Update";
    public const string CourseAssignLecturer = "Course.AssignLecturer";
    public const string CourseHide = "Course.Hide";
    public const string CourseShow = "Course.Show";
    public const string CourseDelete = "Course.Delete";
    public const string CourseRestore = "Course.Restore";
    public const string EnrollmentAdd = "Enrollment.Add";
    public const string EnrollmentRemove = "Enrollment.Remove";
    public const string CategoryCreate = "Category.Create";
    public const string CategoryUpdate = "Category.Update";
    public const string CategoryDelete = "Category.Delete";
}
