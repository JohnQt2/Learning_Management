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
