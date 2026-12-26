using LMS.Constants;
using LMS.CoreApplicationServices.AssignmentModule.Abstracts;
using LMS.CoreApplicationServices.AssignmentModule.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LMS.Core.API.Controllers;

[ApiController]
[Authorize]
public sealed class AssignmentsController : ControllerBase
{
    // 5 tệp × 20 MB và phần form; giới hạn riêng cho API nộp bài, các API khác giữ giới hạn chung.
    private const long SubmitRequestLimit = 105_000_000;
    private readonly IAssignmentService _service;
    public AssignmentsController(IAssignmentService service) => _service = service;

    [HttpGet("api/courses/{courseId:int}/assignments")]
    public async Task<IActionResult> List(int courseId, CancellationToken ct)
        => Ok(await _service.ListAsync(courseId, CurrentUser.Id(User), CurrentUser.Role(User), ct));
    [HttpGet("api/assignments/{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => Ok(await _service.GetAsync(id, CurrentUser.Id(User), CurrentUser.Role(User), ct));
    [HttpPost("api/assignments")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> Create([FromBody] AssignmentRequest r, CancellationToken ct)
    {
        var created = await _service.CreateAsync(CurrentUser.Id(User), r, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }
    [HttpPut("api/assignments/{id:int}")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> Update(int id, [FromBody] AssignmentRequest r, CancellationToken ct)
        => Ok(await _service.UpdateAsync(id, CurrentUser.Id(User), r, ct));
    [HttpDelete("api/assignments/{id:int}")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _service.DeleteAsync(id, CurrentUser.Id(User), ct);
        return NoContent();
    }
    [HttpPost("api/assignments/{id:int}/submission")]
    [Authorize(Roles = Roles.Student)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SubmitRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = SubmitRequestLimit)]
    public async Task<IActionResult> Submit(int id, [FromForm] string? text, [FromForm] List<IFormFile>? files, CancellationToken ct)
    {
        var uploads = (files ?? new List<IFormFile>()).Where(f => f is not null).ToList();
        var streams = new List<Stream>();
        try
        {
            var items = new List<UploadedFile>();
            foreach (var f in uploads)
            {
                var stream = f.OpenReadStream();
                streams.Add(stream);
                items.Add(new UploadedFile(stream, f.FileName, f.Length));
            }
            return Ok(await _service.SubmitAsync(id, CurrentUser.Id(User), text, items, ct));
        }
        finally
        {
            foreach (var s in streams) await s.DisposeAsync();
        }
    }
    [HttpDelete("api/assignments/{id:int}/submission")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> RemoveSubmission(int id, CancellationToken ct)
    {
        await _service.RemoveSubmissionAsync(id, CurrentUser.Id(User), ct);
        return NoContent();
    }
    [HttpGet("api/assignments/{id:int}/submissions")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> Grading(int id, CancellationToken ct)
        => Ok(await _service.GradingTableAsync(id, CurrentUser.Id(User), ct));
    [HttpPut("api/submissions/{id:int}/grade")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> Grade(int id, [FromBody] GradeRequest r, CancellationToken ct)
        => Ok(await _service.GradeAsync(id, CurrentUser.Id(User), r, ct));
    [HttpGet("api/submission-files/{id:int}/download")]
    public async Task<IActionResult> DownloadFile(int id, CancellationToken ct)
    {
        var file = await _service.DownloadFileAsync(id, CurrentUser.Id(User), CurrentUser.Role(User), ct);
        return File(file.Stream, file.ContentType, file.Name);
    }
    [HttpGet("api/assignments/{id:int}/submissions/zip")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> DownloadAll(int id, CancellationToken ct)
    {
        var file = await _service.DownloadAllAsync(id, CurrentUser.Id(User), ct);
        return File(file.Stream, file.ContentType, file.Name);
    }
}
