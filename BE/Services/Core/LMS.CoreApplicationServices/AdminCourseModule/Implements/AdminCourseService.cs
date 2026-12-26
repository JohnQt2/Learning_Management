using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.AdminCourseModule.Abstracts;
using LMS.CoreApplicationServices.AdminCourseModule.Dtos;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.CourseModule.Dtos;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.AdminCourseModule.Implements;

/// <summary>
/// Quản lý khóa học toàn hệ thống (như "Manage courses and categories" của Moodle): tạo khóa và gán giảng viên,
/// đổi giảng viên, ẩn/hiện, xóa vào thùng rác và khôi phục, ghi danh/gỡ ghi danh. Giảng viên vẫn tự tạo khóa học được.
/// Mọi thao tác ghi nhật ký hệ thống.
/// </summary>
public sealed class AdminCourseService : IAdminCourseService
{
    private readonly LmsDbContext _db;
    private readonly ICourseService _courses;
    private readonly TimeProvider _clock;
    public AdminCourseService(LmsDbContext db, ICourseService courses, TimeProvider? clock = null)
    {
        _db = db; _courses = courses; _clock = clock ?? TimeProvider.System;
    }

    private async Task<string> ActorAsync(int actorId, CancellationToken ct)
        => AuditTrail.NameOf(await _db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == actorId, ct));

    private IQueryable<AdminCourseDto> Project(IQueryable<Course> q) => q.Select(c => new AdminCourseDto(c.Id, c.Code, c.Title, c.Description,
        c.Category, c.Semester, c.LecturerId, c.Lecturer.FullName, c.Lecturer.Username, _db.Enrollments.Count(e => e.CourseId == c.Id),
        c.IsHidden, c.DeletedAt));

    private static AdminCourseDto Utc(AdminCourseDto x)
        => x.DeletedAt is DateTime d ? x with { DeletedAt = DateTime.SpecifyKind(d, DateTimeKind.Utc) } : x;
    private async Task<AdminCourseDto> GetAsync(int courseId, CancellationToken ct)
        => Utc(await Project(_db.Courses.AsNoTracking().Where(c => c.Id == courseId)).SingleOrDefaultAsync(ct)
            ?? throw new AppException(404, "Không tìm thấy khóa học"));

    private async Task<Course> ActiveAsync(int courseId, CancellationToken ct)
    {
        var course = await _db.Courses.SingleOrDefaultAsync(c => c.Id == courseId, ct) ?? throw new AppException(404, "Không tìm thấy khóa học");
        if (course.DeletedAt is not null) throw new AppException(409, "Khóa học đang ở thùng rác; khôi phục trước khi thao tác");
        return course;
    }

    private async Task<User> LecturerAsync(int lecturerId, CancellationToken ct)
    {
        var lecturer = await _db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == lecturerId, ct)
            ?? throw new AppException(400, "Không tìm thấy giảng viên");
        if (lecturer.Role != Roles.Lecturer) throw new AppException(400, "Người phụ trách phải là tài khoản Giảng viên");
        if (lecturer.IsLocked) throw new AppException(400, "Tài khoản giảng viên đang bị khóa");
        return lecturer;
    }

    public async Task<AdminCourseListDto> ListAsync(string? search, string? category, string? state, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 100000); pageSize = Math.Clamp(pageSize, 1, 100);
        var q = _db.Courses.AsNoTracking();
        q = (state ?? "active") switch
        {
            "active" => q.Where(c => c.DeletedAt == null),
            "visible" => q.Where(c => c.DeletedAt == null && !c.IsHidden),
            "hidden" => q.Where(c => c.DeletedAt == null && c.IsHidden),
            "deleted" => q.Where(c => c.DeletedAt != null),
            "all" => q,
            _ => throw new AppException(400, "Trạng thái phải là active, visible, hidden, deleted hoặc all")
        };
        var term = search?.Trim().ToLower() ?? "";
        if (term.Length > 150) throw new AppException(400, "Từ khóa tối đa 150 ký tự");
        if (term.Length > 0) q = q.Where(c => c.Code.ToLower().Contains(term) || c.Title.ToLower().Contains(term) ||
            c.Lecturer.FullName.ToLower().Contains(term) || c.Lecturer.Username.ToLower().Contains(term));
        if (!string.IsNullOrWhiteSpace(category)) q = q.Where(c => c.Category == category.Trim());
        var total = await q.CountAsync(ct);
        var items = await Project(q.OrderBy(c => c.Code)).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(total, page, pageSize, items.Select(Utc).ToList());
    }

    public async Task<AdminCourseDto> CreateAsync(int actorId, AdminCourseCreateRequest request, CancellationToken ct)
    {
        var lecturer = await LecturerAsync(request.LecturerId, ct);
        // Dùng lại kiểm tra mã, tên, nhóm chuyên môn và sinh mã tham gia của CourseService.
        var created = await _courses.CreateAsync(lecturer.Id,
            new CourseCreateRequest(request.Code, request.Title, request.Description, request.Category, request.Semester), ct);
        var course = await _db.Courses.SingleAsync(c => c.Id == created.Id, ct);
        course.IsHidden = request.IsHidden;
        AuditTrail.Add(_db, actorId, await ActorAsync(actorId, ct), AuditAction.CourseCreate, "Course", course.Id,
            $"{course.Code}, giảng viên {lecturer.Username}{(course.IsHidden ? ", đang ẩn" : "")}");
        await _db.SaveChangesAsync(ct);
        return await GetAsync(course.Id, ct);
    }

    public async Task<AdminCourseDto> UpdateAsync(int actorId, int courseId, AdminCourseUpdateRequest request, CancellationToken ct)
    {
        var course = await ActiveAsync(courseId, ct);
        var lecturer = request.LecturerId != course.LecturerId ? await LecturerAsync(request.LecturerId, ct) : null;
        await _courses.UpdateAsync(course.LecturerId, courseId,
            new CourseUpdateRequest(request.Title, request.Description, request.Category, request.Semester), ct);
        var actor = await ActorAsync(actorId, ct);
        AuditTrail.Add(_db, actorId, actor, AuditAction.CourseUpdate, "Course", courseId, $"{course.Code}: {request.Title?.Trim()}");
        if (lecturer is not null)
        {
            var previous = await _db.Users.AsNoTracking().Where(u => u.Id == course.LecturerId).Select(u => u.Username).SingleOrDefaultAsync(ct);
            course.LecturerId = lecturer.Id;
            AuditTrail.Add(_db, actorId, actor, AuditAction.CourseAssignLecturer, "Course", courseId, $"{course.Code}: {previous} → {lecturer.Username}");
        }
        await _db.SaveChangesAsync(ct);
        return await GetAsync(courseId, ct);
    }

    public async Task<AdminCourseDto> SetVisibilityAsync(int actorId, int courseId, CourseVisibilityRequest request, CancellationToken ct)
    {
        var course = await ActiveAsync(courseId, ct);
        if (course.IsHidden != request.IsHidden)
        {
            course.IsHidden = request.IsHidden;
            AuditTrail.Add(_db, actorId, await ActorAsync(actorId, ct), request.IsHidden ? AuditAction.CourseHide : AuditAction.CourseShow,
                "Course", courseId, course.Code);
            await _db.SaveChangesAsync(ct);
        }
        return await GetAsync(courseId, ct);
    }

    public async Task DeleteAsync(int actorId, int courseId, CourseDeleteRequest request, CancellationToken ct)
    {
        var course = await ActiveAsync(courseId, ct);
        if (!string.Equals(request.ConfirmCode?.Trim(), course.Code, StringComparison.OrdinalIgnoreCase))
            throw new AppException(400, $"Nhập đúng mã khóa học \"{course.Code}\" để xác nhận xóa");
        // Xóa mềm: khóa học vào thùng rác, mọi người (kể cả giảng viên) không thấy nữa; dữ liệu giữ nguyên để khôi phục.
        course.DeletedAt = _clock.GetUtcNow().UtcDateTime;
        AuditTrail.Add(_db, actorId, await ActorAsync(actorId, ct), AuditAction.CourseDelete, "Course", courseId, $"{course.Code} – {course.Title}");
        await _db.SaveChangesAsync(ct);
    }

    public async Task<AdminCourseDto> RestoreAsync(int actorId, int courseId, CancellationToken ct)
    {
        var course = await _db.Courses.SingleOrDefaultAsync(c => c.Id == courseId, ct) ?? throw new AppException(404, "Không tìm thấy khóa học");
        if (course.DeletedAt is null) throw new AppException(409, "Khóa học không ở thùng rác");
        course.DeletedAt = null;
        AuditTrail.Add(_db, actorId, await ActorAsync(actorId, ct), AuditAction.CourseRestore, "Course", courseId, course.Code);
        await _db.SaveChangesAsync(ct);
        return await GetAsync(courseId, ct);
    }

    // Ghi danh từ phía admin: dùng lại đúng nghiệp vụ của giảng viên chủ khóa (gọi với quyền chủ khóa hiện tại).
    public async Task<List<EnrollmentStudentDto>> StudentsAsync(int courseId, CancellationToken ct)
    {
        var course = await ActiveAsync(courseId, ct);
        return await _courses.StudentsAsync(course.LecturerId, courseId, ct);
    }

    public async Task<List<BulkEnrollRow>> EnrollAsync(int actorId, int courseId, BulkEnrollRequest request, CancellationToken ct)
    {
        var course = await ActiveAsync(courseId, ct);
        var rows = await _courses.BulkEnrollAsync(courseId, course.LecturerId, request, ct);
        var added = rows.Where(r => r.Status == "Enrolled").Select(r => r.Username).ToList();
        if (added.Count > 0)
        {
            AuditTrail.Add(_db, actorId, await ActorAsync(actorId, ct), AuditAction.EnrollmentAdd, "Course", courseId,
                $"{course.Code}: {added.Count} học viên ({string.Join(", ", added.Take(20))})");
            await _db.SaveChangesAsync(ct);
        }
        return rows;
    }

    public async Task UnenrollAsync(int actorId, int courseId, int studentId, CancellationToken ct)
    {
        var course = await ActiveAsync(courseId, ct);
        var username = await _db.Users.AsNoTracking().Where(u => u.Id == studentId).Select(u => u.Username).SingleOrDefaultAsync(ct);
        await _courses.RemoveStudentAsync(course.LecturerId, courseId, studentId, ct);
        AuditTrail.Add(_db, actorId, await ActorAsync(actorId, ct), AuditAction.EnrollmentRemove, "Course", courseId, $"{course.Code}: {username}");
        await _db.SaveChangesAsync(ct);
    }
}
