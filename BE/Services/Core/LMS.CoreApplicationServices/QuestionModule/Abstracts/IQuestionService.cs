using LMS.CoreApplicationServices.QuestionModule.Dtos;

namespace LMS.CoreApplicationServices.QuestionModule.Abstracts;

/// <summary>UC06: ngân hàng câu hỏi — soạn, sửa Draft, duyệt.</summary>
public interface IQuestionService
{
    Task<List<QuestionDto>> ListAsync(int courseId, int lecturerId, CancellationToken ct);
    Task<QuestionDto> CreateAsync(int lecturerId, QuestionCreateRequest request, CancellationToken ct);
    Task<QuestionDto> EditAsync(int id, int lecturerId, QuestionEditRequest request, CancellationToken ct);
    Task<QuestionDto> ApproveAsync(int id, int lecturerId, CancellationToken ct);
    Task<QuestionDto> RejectAsync(int id, int lecturerId, CancellationToken ct);
    Task<QuestionDto> DuplicateAsync(int id, int lecturerId, CancellationToken ct);
    Task<QuestionDto> AssignCategoryAsync(int id, int lecturerId, CategoryAssignRequest request, CancellationToken ct);
    Task<List<QuestionDto>> ImportAsync(int courseId, int lecturerId, QuestionImportRequest request, CancellationToken ct);
    Task<List<CategoryDto>> CategoriesAsync(int courseId, int lecturerId, CancellationToken ct);
    Task<CategoryDto> CreateCategoryAsync(int courseId, int lecturerId, CategoryRequest request, CancellationToken ct);
    Task DeleteCategoryAsync(int categoryId, int lecturerId, CancellationToken ct);
}
