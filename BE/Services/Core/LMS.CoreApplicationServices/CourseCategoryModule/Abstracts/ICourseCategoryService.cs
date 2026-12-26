using LMS.CoreApplicationServices.CourseCategoryModule.Dtos;
namespace LMS.CoreApplicationServices.CourseCategoryModule.Abstracts;
public interface ICourseCategoryService
{
    Task<List<CourseCategoryDto>> ListAsync(CancellationToken ct);
    Task<CourseCategoryDto> CreateAsync(int actorId, CourseCategoryRequest request, CancellationToken ct);
    Task<CourseCategoryDto> UpdateAsync(int actorId, int id, CourseCategoryRequest request, CancellationToken ct);
    Task DeleteAsync(int actorId, int id, CancellationToken ct);
}
