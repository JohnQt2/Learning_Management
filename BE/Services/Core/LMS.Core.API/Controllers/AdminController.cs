using LMS.CoreApplicationServices.AdminModule.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LMS.Constants;
using LMS.CoreApplicationServices.AdminModule.Abstracts;
namespace LMS.Core.API.Controllers;
[ApiController]
[Route("api/admin/users")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminController : ControllerBase
{
    private readonly IAdminService _service;
    public AdminController(IAdminService service) => _service = service;
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null, [FromQuery] string? role = null, [FromQuery] bool? isLocked = null, CancellationToken ct = default)
        => Ok(await _service.ListAsync(page, pageSize, search, role, isLocked, ct));
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => Ok(await _service.GetAsync(id, ct));
    [HttpPost("lecturers")]
    public async Task<IActionResult> CreateLecturer([FromBody] CreateLecturerRequest request, CancellationToken ct)
    {
        var user = await _service.CreateLecturerAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = user.Id }, user);
    }
    [HttpPost]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request, CancellationToken ct)
    {
        var created = await _service.CreateUserAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.User.Id }, created);
    }
    [HttpPost("import")]
    public async Task<IActionResult> Import([FromBody] ImportUsersRequest request, CancellationToken ct)
        => Ok(await _service.ImportUsersAsync(request, ct));
    [HttpPatch("{id:int}/lock")]
    public async Task<IActionResult> Lock(int id, [FromBody] LockRequest r, CancellationToken ct)
        => Ok(await _service.LockAsync(id, CurrentUser.Id(User), r, ct));
    [HttpPost("{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, CancellationToken ct)
        => Ok(await _service.ResetPasswordAsync(id, CurrentUser.Id(User), ct));
}
