using LMS.CoreApplicationServices.QuestionModule.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LMS.Constants;
using LMS.CoreApplicationServices.QuestionModule.Abstracts;

namespace LMS.Core.API.Controllers;
[ApiController]
[Authorize(Roles = Roles.Lecturer)]
public sealed class QuestionsController : ControllerBase
{
    private readonly IQuestionService _questions;
    public QuestionsController(IQuestionService questions) => _questions = questions;
    [HttpGet("api/courses/{courseId:int}/questions")]
    public async Task<IActionResult> List(int courseId, CancellationToken ct)
        => Ok(await _questions.ListAsync(courseId, CurrentUser.Id(User), ct));
    [HttpPost("api/questions")]
    public async Task<IActionResult> Create([FromBody] QuestionCreateRequest r, CancellationToken ct)
    {
        var question = await _questions.CreateAsync(CurrentUser.Id(User), r, ct);
        return Created($"/api/courses/{question.CourseId}/questions", question);
    }
    [HttpPut("api/questions/{id:int}")]
    public async Task<IActionResult> Edit(int id, [FromBody] QuestionEditRequest r, CancellationToken ct)
        => Ok(await _questions.EditAsync(id, CurrentUser.Id(User), r, ct));
    [HttpPost("api/questions/{id:int}/approve")]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
        => Ok(await _questions.ApproveAsync(id, CurrentUser.Id(User), ct));
    [HttpPost("api/questions/{id:int}/reject")]
    public async Task<IActionResult> Reject(int id, CancellationToken ct)
        => Ok(await _questions.RejectAsync(id, CurrentUser.Id(User), ct));
    [HttpPost("api/questions/{id:int}/duplicate")]
    public async Task<IActionResult> Duplicate(int id, CancellationToken ct)
        => Ok(await _questions.DuplicateAsync(id, CurrentUser.Id(User), ct));
    [HttpPut("api/questions/{id:int}/category")]
    public async Task<IActionResult> Category(int id, [FromBody] CategoryAssignRequest r, CancellationToken ct)
        => Ok(await _questions.AssignCategoryAsync(id, CurrentUser.Id(User), r, ct));
    [HttpPost("api/courses/{courseId:int}/questions/import")]
    public async Task<IActionResult> Import(int courseId, [FromBody] QuestionImportRequest r, CancellationToken ct)
        => Ok(await _questions.ImportAsync(courseId, CurrentUser.Id(User), r, ct));
    [HttpGet("api/courses/{courseId:int}/question-categories")]
    public async Task<IActionResult> Categories(int courseId, CancellationToken ct)
        => Ok(await _questions.CategoriesAsync(courseId, CurrentUser.Id(User), ct));
    [HttpPost("api/courses/{courseId:int}/question-categories")]
    public async Task<IActionResult> CreateCategory(int courseId, [FromBody] CategoryRequest r, CancellationToken ct)
        => Ok(await _questions.CreateCategoryAsync(courseId, CurrentUser.Id(User), r, ct));
    [HttpDelete("api/question-categories/{id:int}")]
    public async Task<IActionResult> DeleteCategory(int id, CancellationToken ct)
    {
        await _questions.DeleteCategoryAsync(id, CurrentUser.Id(User), ct);
        return NoContent();
    }
}
