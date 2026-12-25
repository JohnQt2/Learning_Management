using LMS.Constants;
using LMS.CoreApplicationServices.AiAssistModule.Abstracts;
using LMS.CoreApplicationServices.AiAssistModule.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LMS.Core.API.Controllers;

[ApiController]
[Authorize]
public sealed class AiAssistController : ControllerBase
{
    private readonly IAiAssistService _ai;
    public AiAssistController(IAiAssistService ai) => _ai = ai;

    [HttpGet("api/courses/{courseId:int}/ai-settings")]
    public async Task<IActionResult> Settings(int courseId, CancellationToken ct)
        => Ok(await _ai.SettingsAsync(courseId, CurrentUser.Id(User), CurrentUser.Role(User), ct));
    [HttpPut("api/courses/{courseId:int}/ai-settings")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> UpdateSettings(int courseId, [FromBody] CourseAiSettingsRequest r, CancellationToken ct)
        => Ok(await _ai.UpdateSettingsAsync(courseId, CurrentUser.Id(User), r, ct));
    [HttpPost("api/attempts/{attemptId:int}/questions/{questionId:int}/explain")]
    [Authorize(Roles = Roles.Student)]
    [EnableRateLimiting("ai")]
    public async Task<IActionResult> Explain(int attemptId, int questionId, CancellationToken ct)
        => Ok(await _ai.ExplainAsync(attemptId, questionId, CurrentUser.Id(User), ct));
    [HttpPost("api/materials/{materialId:int}/summary")]
    [Authorize(Roles = Roles.Lecturer)]
    [EnableRateLimiting("ai")]
    public async Task<IActionResult> Summarize(int materialId, CancellationToken ct)
        => Ok(await _ai.SummarizeAsync(materialId, CurrentUser.Id(User), ct));
    [HttpGet("api/materials/{materialId:int}/summary")]
    public async Task<IActionResult> Summary(int materialId, CancellationToken ct)
        => Ok(await _ai.GetSummaryAsync(materialId, CurrentUser.Id(User), CurrentUser.Role(User), ct));
    [HttpPost("api/submissions/{submissionId:int}/ai-feedback")]
    [Authorize(Roles = Roles.Lecturer)]
    [EnableRateLimiting("ai")]
    public async Task<IActionResult> Feedback(int submissionId, CancellationToken ct)
        => Ok(await _ai.FeedbackDraftAsync(submissionId, CurrentUser.Id(User), ct));
    [HttpGet("api/admin/ai-usage")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Usage([FromQuery] int days = 30, CancellationToken ct = default)
        => Ok(await _ai.UsageAsync(days, ct));
}
