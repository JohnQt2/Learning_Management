using LMS.Constants;
using LMS.CoreApplicationServices.CourseCategoryModule.Abstracts;
using LMS.CoreApplicationServices.CourseCategoryModule.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace LMS.Core.API.Controllers;

/// <summary>Danh mục nhóm chuyên môn: mọi người đăng nhập xem được (để chọn khi tạo khóa), chỉ Admin sửa.</summary>
[ApiController]
[Route("api/course-categories")]
[Authorize]
public sealed class CourseCategoriesController : ControllerBase
{
    private readonly ICourseCategoryService _service;
    public CourseCategoriesController(ICourseCategoryService service) => _service = service;
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await _service.ListAsync(ct));
    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create([FromBody] CourseCategoryRequest request, CancellationToken ct)
        => StatusCode(201, await _service.CreateAsync(CurrentUser.Id(User), request, ct));
    [HttpPut("{id:int}"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Update(int id, [FromBody] CourseCategoryRequest request, CancellationToken ct)
        => Ok(await _service.UpdateAsync(CurrentUser.Id(User), id, request, ct));
    [HttpDelete("{id:int}"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _service.DeleteAsync(CurrentUser.Id(User), id, ct);
        return NoContent();
    }
}
