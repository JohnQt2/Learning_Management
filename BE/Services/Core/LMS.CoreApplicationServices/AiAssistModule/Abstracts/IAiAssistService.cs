using LMS.CoreApplicationServices.AiAssistModule.Dtos;

namespace LMS.CoreApplicationServices.AiAssistModule.Abstracts;

/// <summary>UC20, UC21, UC24 (FR33–FR35, FR37): AI giải thích câu sai, tóm tắt học liệu, gợi ý nhận xét bài tập;
/// bật/tắt từng tính năng theo khóa học; báo cáo lượt gọi AI cho quản trị viên.</summary>
public interface IAiAssistService
{
    Task<CourseAiSettingsDto> SettingsAsync(int courseId, int userId, string role, CancellationToken ct);
    Task<CourseAiSettingsDto> UpdateSettingsAsync(int courseId, int lecturerId, CourseAiSettingsRequest request, CancellationToken ct);
    Task<AiTextDto> ExplainAsync(int attemptId, int questionId, int studentId, CancellationToken ct);
    Task<MaterialSummaryDto> SummarizeAsync(int materialId, int lecturerId, CancellationToken ct);
    Task<MaterialSummaryDto> GetSummaryAsync(int materialId, int userId, string role, CancellationToken ct);
    Task<AiTextDto> FeedbackDraftAsync(int submissionId, int lecturerId, CancellationToken ct);
    Task<AiUsageDto> UsageAsync(int days, CancellationToken ct);
}
