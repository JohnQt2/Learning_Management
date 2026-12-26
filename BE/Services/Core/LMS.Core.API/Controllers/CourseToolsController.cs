using LMS.Constants;
using LMS.CoreApplicationServices.CourseCopyModule.Abstracts;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.CourseModule.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LMS.Core.API.Controllers;

/// <summary>Cấu hình chủ đề (FR19, FR31), ghi danh theo danh sách (FR32), sao chép khóa học (FR38).</summary>
[ApiController]
[Authorize(Roles = Roles.Lecturer)]
public sealed class CourseToolsController : ControllerBase
{
    private readonly ICourseService _courses;
    private readonly ICourseCopyService _copy;
    public CourseToolsController(ICourseService courses, ICourseCopyService copy) { _courses = courses; _copy = copy; }

    [HttpPut("api/courses/{courseId:int}/topics/{topicId:int}/settings")]
    public async Task<IActionResult> TopicSettings(int courseId, int topicId, [FromBody] TopicSettingsRequest r, CancellationToken ct)
        => Ok(await _courses.UpdateTopicSettingsAsync(courseId, topicId, CurrentUser.Id(User), r, ct));
    [HttpPut("api/courses/{courseId:int}/topics/order")]
    public async Task<IActionResult> TopicOrder(int courseId, [FromBody] TopicOrderRequest r, CancellationToken ct)
        => Ok(await _courses.ReorderTopicsAsync(courseId, CurrentUser.Id(User), r, ct));
    [HttpPost("api/courses/{courseId:int}/students/bulk")]
    public async Task<IActionResult> BulkEnroll(int courseId, [FromBody] BulkEnrollRequest r, CancellationToken ct)
        => Ok(await _courses.BulkEnrollAsync(courseId, CurrentUser.Id(User), r, ct));
    [HttpPost("api/courses/{courseId:int}/copy")]
    public async Task<IActionResult> Copy(int courseId, [FromBody] CourseCopyRequest r, CancellationToken ct)
        => Ok(await _copy.CopyAsync(courseId, CurrentUser.Id(User), r, ct));
}
