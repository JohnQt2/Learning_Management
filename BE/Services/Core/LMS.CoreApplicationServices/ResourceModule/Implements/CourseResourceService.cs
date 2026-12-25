using System.Text.RegularExpressions;
using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.QuizModule.Implements;
using LMS.CoreApplicationServices.ResourceModule.Abstracts;
using LMS.CoreApplicationServices.ResourceModule.Dtos;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.ResourceModule.Implements;

public sealed class CourseResourceService : ICourseResourceService
{
    private static readonly Regex YoutubeId = new(@"\A[A-Za-z0-9_-]{11}\z", RegexOptions.Compiled);
    private readonly LmsDbContext _db;
    private readonly ICourseService _courses;
    public CourseResourceService(LmsDbContext db, ICourseService courses) { _db = db; _courses = courses; }

    /// <summary>Lấy mã video từ youtube.com/watch?v=, youtu.be/, youtube.com/embed/ hoặc /shorts/.</summary>
    public static string? YoutubeVideoId(Uri uri)
    {
        var host = uri.Host.ToLowerInvariant();
        string? id = null;
        if (host is "youtu.be") id = uri.AbsolutePath.Trim('/').Split('/')[0];
        else if (host is "youtube.com" or "www.youtube.com" or "m.youtube.com")
        {
            var parts = uri.AbsolutePath.Trim('/').Split('/');
            if (parts[0] == "watch")
                id = uri.Query.TrimStart('?').Split('&').Select(p => p.Split('=', 2)).FirstOrDefault(p => p.Length == 2 && p[0] == "v")?[1];
            else if (parts.Length >= 2 && parts[0] is "embed" or "shorts" or "live") id = parts[1];
        }
        return id is not null && YoutubeId.IsMatch(id) ? id : null;
    }
    private static CourseResourceDto Map(CourseResource r)
    {
        var videoId = r.Kind == ResourceKind.Video && Uri.TryCreate(r.Url, UriKind.Absolute, out var uri) ? YoutubeVideoId(uri) : null;
        return new(r.Id, r.CourseId, r.TopicId, r.Kind, r.Title, r.Url, r.Description,
            videoId is null ? null : $"https://www.youtube-nocookie.com/embed/{videoId}", QuizService.AsUtc(r.CreatedAt)!.Value);
    }
    public async Task<List<CourseResourceDto>> ListAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        await _courses.RequireMemberAsync(courseId, userId, role, ct);
        var blocked = role == Roles.Student
            ? (await TopicAccess.LockedForStudentAsync(_db, courseId, userId, DateTime.UtcNow, ct)).Keys.ToList() : new List<int>();
        var items = await _db.CourseResources.AsNoTracking().Where(r => r.CourseId == courseId && !blocked.Contains(r.TopicId)).OrderBy(r => r.TopicId).ThenBy(r => r.Id).ToListAsync(ct);
        return items.Select(Map).ToList();
    }
    public async Task<CourseResourceDto> CreateAsync(int courseId, int lecturerId, CourseResourceRequest request, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(courseId, lecturerId, ct);
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 200 || (request.Description?.Length ?? 0) > 2000)
            throw new AppException(400, "Tên tài nguyên từ 1 đến 200 ký tự; mô tả tối đa 2000 ký tự");
        var url = request.Url?.Trim() ?? "";
        if (url.Length > 2000 || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || string.IsNullOrEmpty(uri.Host))
            throw new AppException(400, "Liên kết phải là địa chỉ http hoặc https hợp lệ");
        if (!await _db.Topics.AnyAsync(t => t.Id == request.TopicId && t.CourseId == courseId, ct))
            throw new AppException(400, "Topic không thuộc Course");
        var resource = new CourseResource
        {
            CourseId = courseId, TopicId = request.TopicId, Title = request.Title.Trim(), Url = uri.AbsoluteUri,
            Description = request.Description?.Trim() ?? "", Kind = YoutubeVideoId(uri) is null ? ResourceKind.Url : ResourceKind.Video
        };
        _db.CourseResources.Add(resource);
        await _db.SaveChangesAsync(ct);
        return Map(resource);
    }
    public async Task DeleteAsync(int resourceId, int lecturerId, CancellationToken ct)
    {
        var r = await _db.CourseResources.SingleOrDefaultAsync(x => x.Id == resourceId, ct) ?? throw new AppException(404, "Không tìm thấy tài nguyên");
        await _courses.RequireOwnerAsync(r.CourseId, lecturerId, ct);
        _db.CourseResources.Remove(r);
        await _db.SaveChangesAsync(ct);
    }
}
