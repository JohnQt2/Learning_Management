using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.AnnouncementModule.Abstracts;
using LMS.CoreApplicationServices.AnnouncementModule.Dtos;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.QuizModule.Implements;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.AnnouncementModule.Implements;

public sealed class AnnouncementService : IAnnouncementService
{
    private readonly LmsDbContext _db;
    private readonly ICourseService _courses;
    private readonly TimeProvider _clock;
    public AnnouncementService(LmsDbContext db, ICourseService courses, TimeProvider? clock = null)
    { _db = db; _courses = courses; _clock = clock ?? TimeProvider.System; }

    public static AnnouncementDto Map(Announcement a) => new(a.Id, a.CourseId, a.Course?.Code ?? "", a.Title, a.Body, a.IsPinned,
        QuizService.AsUtc(a.CreatedAt)!.Value, a.Author?.FullName ?? "");
    private static void Validate(AnnouncementRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.Title) || r.Title.Trim().Length > 200)
            throw new AppException(400, "Tiêu đề thông báo từ 1 đến 200 ký tự");
        if (string.IsNullOrWhiteSpace(r.Body) || r.Body.Length > 10000)
            throw new AppException(400, "Nội dung thông báo từ 1 đến 10000 ký tự");
    }
    public async Task<List<AnnouncementDto>> ListAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        await _courses.RequireMemberAsync(courseId, userId, role, ct);
        var items = await _db.Announcements.AsNoTracking().Include(a => a.Author).Include(a => a.Course)
            .Where(a => a.CourseId == courseId).ToListAsync(ct);
        return items.OrderByDescending(a => a.IsPinned).ThenByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).Select(Map).ToList();
    }
    public async Task<AnnouncementDto> CreateAsync(int courseId, int lecturerId, AnnouncementRequest request, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(courseId, lecturerId, ct);
        Validate(request);
        var a = new Announcement { CourseId = courseId, AuthorId = lecturerId, Title = request.Title.Trim(), Body = request.Body.Trim(),
            IsPinned = request.IsPinned, CreatedAt = _clock.GetUtcNow().UtcDateTime };
        _db.Announcements.Add(a);
        await _db.SaveChangesAsync(ct);
        await Notifier.ForCourseStudentsAsync(_db, courseId, NotificationType.Announcement, a.Id, $"Thông báo mới: {a.Title}", a.CreatedAt, ct);
        await _db.SaveChangesAsync(ct);
        await _db.Entry(a).Reference(x => x.Author).LoadAsync(ct);
        await _db.Entry(a).Reference(x => x.Course).LoadAsync(ct);
        return Map(a);
    }
    private async Task<Announcement> OwnedAsync(int id, int lecturerId, CancellationToken ct)
    {
        var a = await _db.Announcements.Include(x => x.Author).Include(x => x.Course).SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new AppException(404, "Không tìm thấy thông báo");
        await _courses.RequireOwnerAsync(a.CourseId, lecturerId, ct);
        return a;
    }
    public async Task<AnnouncementDto> UpdateAsync(int announcementId, int lecturerId, AnnouncementRequest request, CancellationToken ct)
    {
        var a = await OwnedAsync(announcementId, lecturerId, ct);
        Validate(request);
        a.Title = request.Title.Trim(); a.Body = request.Body.Trim(); a.IsPinned = request.IsPinned;
        await _db.SaveChangesAsync(ct);
        return Map(a);
    }
    public async Task DeleteAsync(int announcementId, int lecturerId, CancellationToken ct)
    {
        var a = await OwnedAsync(announcementId, lecturerId, ct);
        _db.Announcements.Remove(a);
        await _db.SaveChangesAsync(ct);
    }
}
