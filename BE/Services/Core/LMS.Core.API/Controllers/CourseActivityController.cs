using LMS.Constants;
using LMS.CoreApplicationServices.AnnouncementModule.Abstracts;
using LMS.CoreApplicationServices.AnnouncementModule.Dtos;
using LMS.CoreApplicationServices.GradebookModule.Abstracts;
using LMS.CoreApplicationServices.GradebookModule.Dtos;
using LMS.CoreApplicationServices.ResourceModule.Abstracts;
using LMS.CoreApplicationServices.ResourceModule.Dtos;
using LMS.CoreApplicationServices.TimelineModule.Abstracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LMS.Core.API.Controllers;

/// <summary>Thông báo, tài nguyên liên kết, sổ điểm và Timeline: các chức năng bổ sung theo Moodle (FR19, FR20, FR26, FR27).</summary>
[ApiController]
[Authorize]
public sealed class CourseActivityController : ControllerBase
{
    private readonly IAnnouncementService _announcements;
    private readonly ICourseResourceService _resources;
    private readonly IGradebookService _gradebook;
    private readonly ITimelineService _timeline;
    public CourseActivityController(IAnnouncementService announcements, ICourseResourceService resources, IGradebookService gradebook, ITimelineService timeline)
    { _announcements = announcements; _resources = resources; _gradebook = gradebook; _timeline = timeline; }

    [HttpGet("api/courses/{courseId:int}/announcements")]
    public async Task<IActionResult> Announcements(int courseId, CancellationToken ct)
        => Ok(await _announcements.ListAsync(courseId, CurrentUser.Id(User), CurrentUser.Role(User), ct));
    [HttpPost("api/courses/{courseId:int}/announcements")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> CreateAnnouncement(int courseId, [FromBody] AnnouncementRequest r, CancellationToken ct)
        => Ok(await _announcements.CreateAsync(courseId, CurrentUser.Id(User), r, ct));
    [HttpPut("api/announcements/{id:int}")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> UpdateAnnouncement(int id, [FromBody] AnnouncementRequest r, CancellationToken ct)
        => Ok(await _announcements.UpdateAsync(id, CurrentUser.Id(User), r, ct));
    [HttpDelete("api/announcements/{id:int}")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> DeleteAnnouncement(int id, CancellationToken ct)
    {
        await _announcements.DeleteAsync(id, CurrentUser.Id(User), ct);
        return NoContent();
    }

    [HttpGet("api/courses/{courseId:int}/resources")]
    public async Task<IActionResult> Resources(int courseId, CancellationToken ct)
        => Ok(await _resources.ListAsync(courseId, CurrentUser.Id(User), CurrentUser.Role(User), ct));
    [HttpPost("api/courses/{courseId:int}/resources")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> CreateResource(int courseId, [FromBody] CourseResourceRequest r, CancellationToken ct)
        => Ok(await _resources.CreateAsync(courseId, CurrentUser.Id(User), r, ct));
    [HttpDelete("api/resources/{id:int}")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> DeleteResource(int id, CancellationToken ct)
    {
        await _resources.DeleteAsync(id, CurrentUser.Id(User), ct);
        return NoContent();
    }

    [HttpGet("api/courses/{courseId:int}/gradebook")]
    public async Task<IActionResult> Gradebook(int courseId, CancellationToken ct)
        => Ok(await _gradebook.GetAsync(courseId, CurrentUser.Id(User), CurrentUser.Role(User), ct));
    [HttpPut("api/courses/{courseId:int}/gradebook/weights")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> GradeWeights(int courseId, [FromBody] GradeWeightsRequest r, CancellationToken ct)
        => Ok(await _gradebook.SetWeightsAsync(courseId, CurrentUser.Id(User), r, ct));
    [HttpGet("api/courses/{courseId:int}/gradebook/export")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> ExportGradebook(int courseId, CancellationToken ct)
    {
        var (content, name) = await _gradebook.ExportAsync(courseId, CurrentUser.Id(User), ct);
        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
    }

    [HttpGet("api/me/timeline")]
    public async Task<IActionResult> Timeline(CancellationToken ct)
        => Ok(await _timeline.MineAsync(CurrentUser.Id(User), CurrentUser.Role(User), ct));
}
