using LMS.Constants;
using LMS.CoreApplicationServices.AdminCourseModule.Abstracts;
using LMS.CoreApplicationServices.AdminCourseModule.Dtos;
using LMS.CoreApplicationServices.CourseModule.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace LMS.Core.API.Controllers;

/// <summary>Quản lý khóa học toàn hệ thống (chỉ Admin).</summary>
[ApiController]
[Route("api/admin/courses")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminCoursesController : ControllerBase
{
    private readonly IAdminCourseService _service;
    public AdminCoursesController(IAdminCourseService service) => _service = service;
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search = null, [FromQuery] string? category = null,
        [FromQuery] string? state = "active", [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _service.ListAsync(search, category, state, page, pageSize, ct));
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] AdminCourseCreateRequest request, CancellationToken ct)
        => StatusCode(201, await _service.CreateAsync(CurrentUser.Id(User), request, ct));
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] AdminCourseUpdateRequest request, CancellationToken ct)
        => Ok(await _service.UpdateAsync(CurrentUser.Id(User), id, request, ct));
    [HttpPut("{id:int}/visibility")]
    public async Task<IActionResult> Visibility(int id, [FromBody] CourseVisibilityRequest request, CancellationToken ct)
        => Ok(await _service.SetVisibilityAsync(CurrentUser.Id(User), id, request, ct));
    [HttpPost("{id:int}/delete")]
    public async Task<IActionResult> Delete(int id, [FromBody] CourseDeleteRequest request, CancellationToken ct)
    {
        await _service.DeleteAsync(CurrentUser.Id(User), id, request, ct);
        return NoContent();
    }
    [HttpPost("{id:int}/restore")]
    public async Task<IActionResult> Restore(int id, CancellationToken ct)
        => Ok(await _service.RestoreAsync(CurrentUser.Id(User), id, ct));
    [HttpGet("{id:int}/students")]
    public async Task<IActionResult> Students(int id, CancellationToken ct) => Ok(await _service.StudentsAsync(id, ct));
    [HttpPost("{id:int}/enrollments")]
    public async Task<IActionResult> Enroll(int id, [FromBody] BulkEnrollRequest request, CancellationToken ct)
        => Ok(await _service.EnrollAsync(CurrentUser.Id(User), id, request, ct));
    [HttpDelete("{id:int}/enrollments/{studentId:int}")]
    public async Task<IActionResult> Unenroll(int id, int studentId, CancellationToken ct)
    {
        await _service.UnenrollAsync(CurrentUser.Id(User), id, studentId, ct);
        return NoContent();
    }
}
