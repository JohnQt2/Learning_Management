using LMS.Constants;
using LMS.CoreApplicationServices.ForumModule.Abstracts;
using LMS.CoreApplicationServices.ForumModule.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LMS.Core.API.Controllers;

[ApiController]
[Authorize]
public sealed class ForumController : ControllerBase
{
    private readonly IForumService _forum;
    public ForumController(IForumService forum) => _forum = forum;

    [HttpGet("api/courses/{courseId:int}/forum")]
    public async Task<IActionResult> List(int courseId, CancellationToken ct)
        => Ok(await _forum.ListAsync(courseId, CurrentUser.Id(User), CurrentUser.Role(User), ct));
    [HttpPost("api/courses/{courseId:int}/forum")]
    public async Task<IActionResult> Create(int courseId, [FromBody] ThreadCreateRequest r, CancellationToken ct)
        => Ok(await _forum.CreateThreadAsync(courseId, CurrentUser.Id(User), CurrentUser.Role(User), r, ct));
    [HttpGet("api/forum/{threadId:int}")]
    public async Task<IActionResult> Get(int threadId, CancellationToken ct)
        => Ok(await _forum.GetAsync(threadId, CurrentUser.Id(User), CurrentUser.Role(User), ct));
    [HttpPost("api/forum/{threadId:int}/posts")]
    public async Task<IActionResult> Reply(int threadId, [FromBody] PostCreateRequest r, CancellationToken ct)
        => Ok(await _forum.ReplyAsync(threadId, CurrentUser.Id(User), CurrentUser.Role(User), r, ct));
    [HttpPut("api/forum/{threadId:int}/hidden")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> HideThread(int threadId, [FromBody] HideRequest r, CancellationToken ct)
        => Ok(await _forum.HideThreadAsync(threadId, CurrentUser.Id(User), r, ct));
    [HttpPut("api/forum-posts/{postId:int}/hidden")]
    [Authorize(Roles = Roles.Lecturer)]
    public async Task<IActionResult> HidePost(int postId, [FromBody] HideRequest r, CancellationToken ct)
        => Ok(await _forum.HidePostAsync(postId, CurrentUser.Id(User), r, ct));
}
