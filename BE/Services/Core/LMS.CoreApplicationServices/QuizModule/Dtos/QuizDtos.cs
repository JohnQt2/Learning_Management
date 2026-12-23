using LMS.CoreApplicationServices.QuestionModule.Dtos;

namespace LMS.CoreApplicationServices.QuizModule.Dtos;
public record QuizCreateRequest(int CourseId, string Title, string? Description = null, List<int>? QuestionIds = null);
/// <summary>ExpectedRevision: Revision giảng viên đã tải về; lệch với CSDL thì trả 409 để không ghi đè thay đổi ở tab khác.</summary>
public record QuizUpdateRequest(string Title, string? Description = null, List<int>? QuestionIds = null, int? ExpectedRevision = null);
public record QuizPublishRequest(List<int> QuestionIds, int? ExpectedRevision = null);
/// <summary>Cấu hình Quiz theo Moodle (FR24). Thời gian theo UTC; null = không giới hạn.</summary>
public record QuizSettingsDto(DateTime? OpenAt = null, DateTime? CloseAt = null, int? TimeLimitMinutes = null, int MaxAttempts = 1,
    string GradingMethod = "Highest", decimal? PassGrade = null, bool ShuffleQuestions = false, bool ShuffleOptions = false,
    bool ReviewShowDetails = true, bool ReviewShowAnswers = true);
public record QuizSettingsRequest(QuizSettingsDto Settings, int? ExpectedRevision = null);
public record QuizDto(int Id, int CourseId, string Title, string Status, DateTime? PublishedAt, string Description = "", int QuestionCount = 0,
    int Revision = 0, QuizSettingsDto? Settings = null);
public record QuizAuthoringDto(int Id, int CourseId, string Title, string Description, string Status, DateTime? PublishedAt,
    List<int> QuestionIds, List<QuestionDto> Questions, int Revision = 0, QuizSettingsDto? Settings = null);
public record TakeOptionDto(int Id, string Content);
public record TakeQuestionDto(int Id, string Content, List<TakeOptionDto> Options);
/// <summary>Thông tin làm bài cho sinh viên. RequiresStart = true: Quiz có giới hạn thời gian, câu hỏi chỉ trả về sau khi bấm Bắt đầu.</summary>
public record QuizTakeInfoDto(DateTime? OpenAt, DateTime? CloseAt, int? TimeLimitMinutes, int MaxAttempts, int AttemptsUsed,
    decimal? PassGrade, bool RequiresStart, int? AttemptId, int? AttemptNo, DateTime? DeadlineAt, DateTime ServerTime, string GradingMethod);
public record QuizTakeDto(int Id, string Title, List<TakeQuestionDto> Questions, string Description = "", QuizTakeInfoDto? Info = null);
public record SubmitItem(int QuestionId, int SelectedOptionId);
public record SubmitRequest(List<SubmitItem> Answers);
public record SubmitResponse(int AttemptId, decimal Score, int CorrectCount, int TotalQuestions, int AttemptNo = 1, bool? Passed = null);
