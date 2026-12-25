using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.ForumModule.Abstracts;
using LMS.CoreApplicationServices.ForumModule.Dtos;
using LMS.CoreApplicationServices.QuizModule.Implements;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.ForumModule.Implements;

public sealed class ForumService : IForumService
{
    private readonly LmsDbContext _db;
    private readonly ICourseService _courses;
    private readonly TimeProvider _clock;
    public ForumService(LmsDbContext db, ICourseService courses, TimeProvider? clock = null)
    { _db = db; _courses = courses; _clock = clock ?? TimeProvider.System; }
    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private static ForumPostDto MapPost(ForumPost p, bool canSeeHidden) => new(p.Id, p.AuthorId, p.Author?.FullName ?? "", p.Author?.Role ?? "",
        p.IsHidden && !canSeeHidden ? "" : p.Body, p.IsHidden, QuizService.AsUtc(p.CreatedAt)!.Value);
    private static ForumThreadDto MapThread(ForumThread t, int replies) => new(t.Id, t.CourseId, t.Title, t.AuthorId, t.Author?.FullName ?? "",
        t.IsHidden, QuizService.AsUtc(t.CreatedAt)!.Value, QuizService.AsUtc(t.LastPostAt)!.Value, replies);
    private static void ValidateText(string? value, int max, string label)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > max) throw new AppException(400, $"{label} từ 1 đến {max} ký tự");
    }
    private async Task<bool> IsOwnerAsync(int courseId, int userId, string role, CancellationToken ct)
        => role == Roles.Lecturer && await _db.Courses.AnyAsync(c => c.Id == courseId && c.LecturerId == userId, ct);

    public async Task<List<ForumThreadDto>> ListAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        await _courses.RequireMemberAsync(courseId, userId, role, ct);
        var seeHidden = role != Roles.Student;
        var threads = await _db.ForumThreads.AsNoTracking().Include(t => t.Author).Where(t => t.CourseId == courseId && (seeHidden || !t.IsHidden))
            .OrderByDescending(t => t.LastPostAt).ThenByDescending(t => t.Id).ToListAsync(ct);
        var ids = threads.Select(t => t.Id).ToList();
        var counts = await _db.ForumPosts.AsNoTracking().Where(p => ids.Contains(p.ThreadId)).GroupBy(p => p.ThreadId)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        return threads.Select(t => MapThread(t, Math.Max(0, (counts.SingleOrDefault(c => c.Key == t.Id)?.Count ?? 1) - 1))).ToList();
    }

    public async Task<ForumThreadDetailDto> GetAsync(int threadId, int userId, string role, CancellationToken ct)
    {
        var thread = await _db.ForumThreads.AsNoTracking().Include(t => t.Author).SingleOrDefaultAsync(t => t.Id == threadId, ct)
            ?? throw new AppException(404, "Không tìm thấy chủ đề thảo luận");
        await _courses.RequireMemberAsync(thread.CourseId, userId, role, ct);
        var seeHidden = role != Roles.Student;
        if (thread.IsHidden && !seeHidden) throw new AppException(404, "Không tìm thấy chủ đề thảo luận");
        var posts = await _db.ForumPosts.AsNoTracking().Include(p => p.Author).Where(p => p.ThreadId == threadId).OrderBy(p => p.Id).ToListAsync(ct);
        return new(MapThread(thread, Math.Max(0, posts.Count - 1)), posts.Select(p => MapPost(p, seeHidden)).ToList());
    }

    public async Task<ForumThreadDetailDto> CreateThreadAsync(int courseId, int userId, string role, ThreadCreateRequest request, CancellationToken ct)
    {
        await _courses.RequireMemberAsync(courseId, userId, role, ct);
        if (role == Roles.Admin) throw new AppException(403, "Diễn đàn dành cho giảng viên và sinh viên của khóa học");
        ValidateText(request.Title, 200, "Tiêu đề");
        ValidateText(request.Body, 10000, "Nội dung");
        var now = Now;
        var thread = new ForumThread { CourseId = courseId, AuthorId = userId, Title = request.Title.Trim(), CreatedAt = now, LastPostAt = now };
        thread.Posts.Add(new ForumPost { AuthorId = userId, Body = request.Body.Trim(), CreatedAt = now });
        _db.ForumThreads.Add(thread);
        await _db.SaveChangesAsync(ct);
        return await GetAsync(thread.Id, userId, role, ct);
    }

    public async Task<ForumPostDto> ReplyAsync(int threadId, int userId, string role, PostCreateRequest request, CancellationToken ct)
    {
        var thread = await _db.ForumThreads.SingleOrDefaultAsync(t => t.Id == threadId, ct) ?? throw new AppException(404, "Không tìm thấy chủ đề thảo luận");
        await _courses.RequireMemberAsync(thread.CourseId, userId, role, ct);
        if (role == Roles.Admin) throw new AppException(403, "Diễn đàn dành cho giảng viên và sinh viên của khóa học");
        if (thread.IsHidden) throw new AppException(409, "Chủ đề đã bị ẩn, không trả lời được");
        ValidateText(request.Body, 10000, "Nội dung");
        var now = Now;
        var post = new ForumPost { ThreadId = threadId, AuthorId = userId, Body = request.Body.Trim(), CreatedAt = now };
        _db.ForumPosts.Add(post);
        thread.LastPostAt = now;
        if (thread.AuthorId != userId)
            Notifier.ForUser(_db, thread.AuthorId, thread.CourseId, NotificationType.ForumReply, thread.Id, $"Có trả lời mới trong \"{thread.Title}\"", now);
        await _db.SaveChangesAsync(ct);
        await _db.Entry(post).Reference(p => p.Author).LoadAsync(ct);
        return MapPost(post, true);
    }

    public async Task<ForumThreadDto> HideThreadAsync(int threadId, int lecturerId, HideRequest request, CancellationToken ct)
    {
        var thread = await _db.ForumThreads.Include(t => t.Author).SingleOrDefaultAsync(t => t.Id == threadId, ct)
            ?? throw new AppException(404, "Không tìm thấy chủ đề thảo luận");
        if (!await IsOwnerAsync(thread.CourseId, lecturerId, Roles.Lecturer, ct)) throw new AppException(403, "Chỉ giảng viên của khóa học được ẩn chủ đề");
        thread.IsHidden = request.IsHidden;
        await _db.SaveChangesAsync(ct);
        return MapThread(thread, await _db.ForumPosts.CountAsync(p => p.ThreadId == threadId, ct) - 1);
    }

    public async Task<ForumPostDto> HidePostAsync(int postId, int lecturerId, HideRequest request, CancellationToken ct)
    {
        var post = await _db.ForumPosts.Include(p => p.Thread).Include(p => p.Author).SingleOrDefaultAsync(p => p.Id == postId, ct)
            ?? throw new AppException(404, "Không tìm thấy bài viết");
        if (!await IsOwnerAsync(post.Thread.CourseId, lecturerId, Roles.Lecturer, ct)) throw new AppException(403, "Chỉ giảng viên của khóa học được ẩn bài viết");
        post.IsHidden = request.IsHidden;
        await _db.SaveChangesAsync(ct);
        return MapPost(post, true);
    }
}
