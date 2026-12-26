using LMS.CoreApplicationServices.ResourceModule.Dtos;

namespace LMS.CoreApplicationServices.ResourceModule.Abstracts;

/// <summary>UC10 mở rộng: tài nguyên URL và video YouTube gắn vào chủ đề, bên cạnh học liệu dạng tệp.</summary>
public interface ICourseResourceService
{
    Task<List<CourseResourceDto>> ListAsync(int courseId, int userId, string role, CancellationToken ct);
    Task<CourseResourceDto> CreateAsync(int courseId, int lecturerId, CourseResourceRequest request, CancellationToken ct);
    Task DeleteAsync(int resourceId, int lecturerId, CancellationToken ct);
}
