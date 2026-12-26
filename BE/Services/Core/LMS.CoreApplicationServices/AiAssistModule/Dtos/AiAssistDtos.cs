namespace LMS.CoreApplicationServices.AiAssistModule.Dtos;
/// <summary>AiConfigured = máy chủ có cấu hình AI (Gemini hoặc Mock). Features: Questions, Summary, Explain, Feedback.</summary>
public record CourseAiSettingsDto(int CourseId, bool AiConfigured, Dictionary<string, bool> Features);
public record CourseAiSettingsRequest(Dictionary<string, bool> Features);
public record AiTextDto(string Text, bool Cached = false, string Label = "Nội dung do AI tạo, có thể chưa chính xác");
public record MaterialSummaryDto(int MaterialId, string Summary, DateTime CreatedAt, bool PartialSource, string Label = "Tóm tắt do AI tạo");
public record AiUsageRowDto(string Feature, int Total, int Success, int Failed, int ProviderRequests);
public record AiUsageDto(DateTime From, DateTime To, bool AiConfigured, List<AiUsageRowDto> Features);
