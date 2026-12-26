using LMS.CoreApplicationServices.AdminCourseModule.Dtos;
using LMS.CoreApplicationServices.CourseModule.Dtos;
namespace LMS.CoreApplicationServices.AdminCourseModule.Abstracts;
public interface IAdminCourseService
{
    Task<AdminCourseListDto> ListAsync(string? search, string? category, string? state, int page, int pageSize, CancellationToken ct);
    Task<AdminCourseDto> CreateAsync(int actorId, AdminCourseCreateRequest request, CancellationToken ct);
    Task<AdminCourseDto> UpdateAsync(int actorId, int courseId, AdminCourseUpdateRequest request, CancellationToken ct);
    Task<AdminCourseDto> SetVisibilityAsync(int actorId, int courseId, CourseVisibilityRequest request, CancellationToken ct);
    Task DeleteAsync(int actorId, int courseId, CourseDeleteRequest request, CancellationToken ct);
    Task<AdminCourseDto> RestoreAsync(int actorId, int courseId, CancellationToken ct);
    Task<List<EnrollmentStudentDto>> StudentsAsync(int courseId, CancellationToken ct);
    Task<List<BulkEnrollRow>> EnrollAsync(int actorId, int courseId, BulkEnrollRequest request, CancellationToken ct);
    Task UnenrollAsync(int actorId, int courseId, int studentId, CancellationToken ct);
}
