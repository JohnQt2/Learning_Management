namespace LMS.CoreApplicationServices.QuestionModule.Dtos;
public record OptionInput(string Content, bool IsCorrect);
/// <summary>Type: Single (mặc định), Multi, TrueFalse (FR29). CategoryId: danh mục trong ngân hàng câu hỏi của khóa học.</summary>
public record QuestionCreateRequest(int CourseId, int TopicId, string Content, string? Explanation, List<OptionInput> Options, string? Difficulty = null,
    string? Type = null, int? CategoryId = null);
public record QuestionEditRequest(string Content, string? Explanation, List<OptionInput> Options, string? Difficulty = null,
    string? Type = null, int? CategoryId = null);
public record QuestionDto(int Id, int CourseId, int TopicId, int? MaterialId, string Content, string Explanation, string Status, string Source, List<OptionDisplay> Options,
    string? Difficulty = null, int? SourceChunkIndex = null, int? SourceStartCharacter = null, int? SourceEndCharacter = null,
    string Type = "Single", int? CategoryId = null, int? DuplicateOfId = null);
public record OptionDisplay(int Id, string Content, bool IsCorrect);
public record CategoryRequest(string Name);
public record CategoryDto(int Id, int CourseId, string Name, int QuestionCount);
public record CategoryAssignRequest(int? CategoryId);
/// <summary>Dùng lại câu hỏi từ khóa học khác của cùng giảng viên: sao chép thành câu Draft vào chủ đề đích.</summary>
public record QuestionImportRequest(int TopicId, List<int> QuestionIds);
