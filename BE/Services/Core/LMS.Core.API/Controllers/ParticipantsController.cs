using LMS.Constants;
using LMS.CoreApplicationServices.ParticipantModule.Abstracts;
using LMS.CoreApplicationServices.ParticipantModule.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LMS.Core.API.Controllers;

/// <summary>Trang khóa học kiểu HUCE LMS: ghi lần truy cập, danh sách thành viên, xóa chủ đề rỗng, gắn Quiz vào chủ đề.</summary>
[ApiController]
[Authorize]
public sealed class ParticipantsController : ControllerBase
{
    private readonly IParticipantService _service;
    public ParticipantsController(IParticipantService service) { _service = service; }

    [HttpPost("api/courses/{courseId:int}/access")]
    public async Task<IActionResult> Access(int courseId, CancellationToken ct)
    {
        await _service.RecordAccessAsync(courseId, CurrentUser.Id(User), CurrentUser.Role(User), ct);
        return NoContent();
    }

    [HttpGet("api/courses/{courseId:int}/participants")]
    public async Task<ActionResult<ParticipantListDto>> Participants(int courseId, CancellationToken ct)
        => Ok(await _service.ListAsync(courseId, CurrentUser.Id(User), CurrentUser.Role(User), ct));

    [HttpDelete("api/courses/{courseId:int}/topics/{topicId:int}")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> DeleteTopic(int courseId, int topicId, CancellationToken ct)
    {
        await _service.DeleteTopicAsync(courseId, topicId, CurrentUser.Id(User), ct);
        return NoContent();
    }

    [HttpPut("api/quizzes/{quizId:int}/topic")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> QuizTopic(int quizId, [FromBody] QuizTopicRequest request, CancellationToken ct)
    {
        await _service.SetQuizTopicAsync(quizId, CurrentUser.Id(User), request, ct);
        return NoContent();
    }
}
