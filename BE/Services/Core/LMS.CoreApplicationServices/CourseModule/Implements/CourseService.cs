using System.Security.Cryptography;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.CourseModule.Dtos;
using Microsoft.EntityFrameworkCore;
using LMS.Constants;

namespace LMS.CoreApplicationServices.CourseModule.Implements;
public sealed class CourseService : ICourseService
{
    private readonly LmsDbContext _db;
    public CourseService(LmsDbContext db) => _db = db;
    private static CourseDto Map(Course c, bool maySeeCode, int count = 0, string lecturerName = "", DateTime? lastAccess = null)
        => new(c.Id, c.Code, c.Title, c.Description, maySeeCode ? c.JoinCode : null, c.LecturerId, count, c.Category, c.Semester, lecturerName,
            UtcOrNull(lastAccess), c.IsHidden);
    /// <summary>Khi admin đã khai báo danh mục, nhóm chuyên môn phải chọn trong danh mục (để trống vẫn được).</summary>
    private async Task ValidateCategoryAsync(string? category, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(category) || !await _db.CourseCategories.AnyAsync(ct)) return;
        var name = category.Trim();
        if (!await _db.CourseCategories.AnyAsync(c => c.Name == name, ct))
            throw new AppException(400, "Chọn nhóm chuyên môn trong danh sách do quản trị viên khai báo");
    }
    private static DateTime? UtcOrNull(DateTime? value) => value is null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
    private static (string? Value, bool Ok) Clean(string? value, int max)
    {
        if (value is null) return (null, true);
        var v = value.Trim();
        return (v, v.Length <= max);
    }

    public async Task<List<CourseDto>> ListAsync(int userId, string role, CancellationToken ct)
    {
        IQueryable<Course> courses = _db.Courses.AsNoTracking().Where(c => c.DeletedAt == null);
        if (role == Roles.Lecturer) courses = courses.Where(x => x.LecturerId == userId);
        else if (role == Roles.Student) courses = courses.Where(x => !x.IsHidden && _db.Enrollments.Any(e => e.CourseId == x.Id && e.StudentId == userId));
        else if (role != Roles.Admin) throw new AppException(403, "Không có quyền truy cập");
        var rows = await courses.OrderByDescending(c => c.Id).Select(c => new
        {
            Course = c,
            Count = _db.Enrollments.Count(e => e.CourseId == c.Id),
            LecturerName = c.Lecturer.FullName,
            LastAccess = _db.CourseAccesses.Where(a => a.CourseId == c.Id && a.UserId == userId).Select(a => (DateTime?)a.LastAccessAt).FirstOrDefault()
        }).ToListAsync(ct);
        return rows.Select(r => Map(r.Course, role == Roles.Lecturer && r.Course.LecturerId == userId, r.Count, r.LecturerName, r.LastAccess)).ToList();
    }
    public async Task<CourseDto> GetAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        await RequireMemberAsync(courseId, userId, role, ct);
        var course = await _db.Courses.AsNoTracking().Include(c => c.Lecturer).SingleAsync(c => c.Id == courseId, ct);
        var lastAccess = await _db.CourseAccesses.Where(a => a.CourseId == courseId && a.UserId == userId)
            .Select(a => (DateTime?)a.LastAccessAt).FirstOrDefaultAsync(ct);
        return Map(course, role == Roles.Lecturer && course.LecturerId == userId,
            await _db.Enrollments.CountAsync(e => e.CourseId == courseId, ct), course.Lecturer.FullName, lastAccess);
    }
    public async Task<CourseDto> CreateAsync(int lecturerId, CourseCreateRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Title) ||
            request.Code.Trim().Length > 40 || request.Title.Trim().Length > 150 || (request.Description?.Length ?? 0) > 2000)
            throw new AppException(400, "Mã/tên/mô tả khóa học không hợp lệ");
        var category = Clean(request.Category, 150); var semester = Clean(request.Semester, 40);
        if (!category.Ok || !semester.Ok) throw new AppException(400, "Nhóm chuyên môn tối đa 150 ký tự, học kỳ tối đa 40 ký tự");
        await ValidateCategoryAsync(category.Value, ct);
        var code = request.Code.Trim().ToUpperInvariant();
        if (await _db.Courses.AnyAsync(x => x.Code.ToUpper() == code, ct)) throw new AppException(409, "CourseCode đã tồn tại");
        var joinCode = "";
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        for (var retry = 0; retry < 8; retry++)
        {
            joinCode = new string(Enumerable.Range(0, 8).Select(_ => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)]).ToArray());
            if (!await _db.Courses.AnyAsync(c => c.JoinCode == joinCode, ct)) break;
        }
        if (await _db.Courses.AnyAsync(c => c.JoinCode == joinCode, ct)) throw new AppException(409, "Không tạo được JoinCode duy nhất");
        var course = new Course { LecturerId = lecturerId, Code = code, Title = request.Title.Trim(), Description = request.Description?.Trim() ?? "", JoinCode = joinCode,
            Category = category.Value ?? "", Semester = semester.Value ?? "" };
        _db.Courses.Add(course);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex))
        {
            _db.Entry(course).State = EntityState.Detached;
            throw new AppException(409, "CourseCode hoặc JoinCode đã tồn tại; hãy thử lại");
        }
        return Map(course, true);
    }
    public async Task<CourseDto> UpdateAsync(int lecturerId, int courseId, CourseUpdateRequest request, CancellationToken ct)
    {
        var c = await RequireOwnerAsync(courseId, lecturerId, ct);
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 150 || (request.Description?.Length ?? 0) > 2000)
            throw new AppException(400, "Tên/mô tả khóa học không hợp lệ");
        var category = Clean(request.Category, 150); var semester = Clean(request.Semester, 40);
        if (!category.Ok || !semester.Ok) throw new AppException(400, "Nhóm chuyên môn tối đa 150 ký tự, học kỳ tối đa 40 ký tự");
        if (category.Value is not null && category.Value != c.Category) await ValidateCategoryAsync(category.Value, ct);
        c.Title = request.Title.Trim(); c.Description = request.Description?.Trim() ?? "";
        if (category.Value is not null) c.Category = category.Value;
        if (semester.Value is not null) c.Semester = semester.Value;
        await _db.SaveChangesAsync(ct);
        return Map(c, true, await _db.Enrollments.CountAsync(e => e.CourseId == courseId, ct));
    }
    public async Task<List<EnrollmentStudentDto>> StudentsAsync(int lecturerId, int courseId, CancellationToken ct)
    {
        await RequireOwnerAsync(courseId, lecturerId, ct);
        var published = await _db.Quizzes.CountAsync(q => q.CourseId == courseId && (q.Status == QuizStatus.Published || q.Status == QuizStatus.Closed), ct);
        var enrollments = await _db.Enrollments.AsNoTracking().Where(x => x.CourseId == courseId)
            .OrderBy(x => x.Student.Username)
            .Select(x => new { x.StudentId, x.Student.Username, x.Student.FullName, x.EnrolledAt, x.Student.Email, x.Student.IsLocked })
            .ToListAsync(ct);
        var attempts = await _db.QuizAttempts.AsNoTracking().Where(a => a.Quiz.CourseId == courseId &&
                (a.Quiz.Status == QuizStatus.Published || a.Quiz.Status == QuizStatus.Closed) && a.Status == AttemptStatus.Submitted)
            .Select(a => new { a.StudentId, a.QuizId, a.Score }).ToListAsync(ct);
        var byStudent = attempts.ToLookup(a => a.StudentId);
        return enrollments.Select(e =>
        {
            var scores = byStudent[e.StudentId].ToList();
            var completed = scores.Select(a => a.QuizId).Distinct().Count();
            return new EnrollmentStudentDto(e.StudentId, e.Username, e.FullName, e.EnrolledAt, e.Email, e.IsLocked,
                published, completed, published == 0 ? 0 : Math.Round(100.0 * completed / published, 1),
                scores.Count == 0 ? null : Math.Round(scores.Average(a => a.Score), 2),
                completed == 0 ? "NotStarted" : completed >= published ? "Completed" : "InProgress");
        }).ToList();
    }
    public async Task RemoveStudentAsync(int lecturerId, int courseId, int studentId, CancellationToken ct)
    {
        await RequireOwnerAsync(courseId, lecturerId, ct);
        var enrollment = await _db.Enrollments.SingleOrDefaultAsync(e => e.CourseId == courseId && e.StudentId == studentId, ct)
            ?? throw new AppException(404, "Sinh viên không có trong khóa học");
        // Chỉ xóa ghi danh; bài nộp và điểm cũ vẫn giữ để đối chiếu. Thống kê và gợi ý chỉ tính sinh viên đang ghi danh.
        _db.Enrollments.Remove(enrollment);
        await _db.SaveChangesAsync(ct);
    }
    public async Task<EnrollmentDto> EnrollAsync(int studentId, int courseId, EnrollmentRequest request, CancellationToken ct)
    {
        var course = await _db.Courses.FindAsync(new object[] { courseId }, ct);
        if (course == null || course.DeletedAt is not null || !string.Equals(course.JoinCode, request.JoinCode?.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new AppException(404, "JoinCode không hợp lệ");
        if (course.IsHidden) throw new AppException(403, "Khóa học đang tạm ẩn, chưa nhận ghi danh");
        if (await _db.Enrollments.AnyAsync(e => e.CourseId == courseId && e.StudentId == studentId, ct))
            throw new AppException(409, "Sinh viên đã tham gia khóa học");
        var enrollment = new Enrollment { CourseId = courseId, StudentId = studentId };
        _db.Enrollments.Add(enrollment);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex))
        {
            _db.Entry(enrollment).State = EntityState.Detached;
            throw new AppException(409, "Sinh viên đã tham gia khóa học");
        }
        return new(courseId, studentId, enrollment.EnrolledAt);
    }
    public async Task<EnrollmentDto> EnrollByCodeAsync(int studentId, EnrollmentRequest request, CancellationToken ct)
    {
        var code = request.JoinCode?.Trim().ToUpperInvariant() ?? "";
        if (code.Length is < 1 or > 12) throw new AppException(400, "Cần nhập JoinCode hợp lệ");
        var courseId = await _db.Courses.Where(c => c.JoinCode.ToUpper() == code).Select(c => (int?)c.Id).SingleOrDefaultAsync(ct)
            ?? throw new AppException(404, "JoinCode không hợp lệ");
        return await EnrollAsync(studentId, courseId, request, ct);
    }
    public async Task<Course> RequireOwnerAsync(int courseId, int lecturerId, CancellationToken ct)
    {
        var course = await _db.Courses.FindAsync(new object[] { courseId }, ct);
        if (course is null || course.DeletedAt is not null) throw new AppException(404, "Không tìm thấy Course");
        if (course.LecturerId != lecturerId) throw new AppException(403, "Không phải chủ khóa học");
        return course;
    }
    public async Task RequireMemberAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        var state = await _db.Courses.AsNoTracking().Where(c => c.Id == courseId && c.DeletedAt == null)
            .Select(c => new { c.IsHidden }).SingleOrDefaultAsync(ct) ?? throw new AppException(404, "Không tìm thấy Course");
        if (role == Roles.Admin) return;
        if (role == Roles.Lecturer) { await RequireOwnerAsync(courseId, userId, ct); return; }
        if (role == Roles.Student && await _db.Enrollments.AnyAsync(x => x.CourseId == courseId && x.StudentId == userId, ct))
        {
            if (state.IsHidden) throw new AppException(403, "Khóa học đang tạm ẩn");
            return;
        }
        throw new AppException(403, "Chưa ghi danh hoặc không đủ quyền");
    }
    private static TopicDto Map(Topic t, string? lockReason = null) => new(t.Id, t.CourseId, t.Name, t.Summary, t.SortOrder, t.IsHidden,
        Utc(t.AvailableFrom), Utc(t.AvailableUntil), t.RequiredQuizId, t.RequiredScore, lockReason is not null, lockReason);
    private static DateTime? Utc(DateTime? value) => value is null ? null
        : value.Value.Kind == DateTimeKind.Local ? value.Value.ToUniversalTime() : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
    public async Task<List<TopicDto>> ListTopicsAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        await RequireMemberAsync(courseId, userId, role, ct);
        var topics = await _db.Topics.AsNoTracking().Where(t => t.CourseId == courseId).OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(ct);
        if (role != Roles.Student) return topics.Select(t => Map(t)).ToList();
        // Sinh viên không thấy chủ đề ẩn; chủ đề chưa mở/đã đóng/chưa đạt điều kiện hiện tên và lý do khóa.
        var locked = await TopicAccess.LockedForStudentAsync(_db, courseId, userId, DateTime.UtcNow, ct);
        return topics.Where(t => locked.GetValueOrDefault(t.Id) != TopicAccess.Hidden)
            .Select(t => Map(t, locked.GetValueOrDefault(t.Id))).ToList();
    }
    public async Task<TopicDto> UpdateTopicSettingsAsync(int courseId, int topicId, int lecturerId, TopicSettingsRequest request, CancellationToken ct)
    {
        await RequireOwnerAsync(courseId, lecturerId, ct);
        var topic = await _db.Topics.SingleOrDefaultAsync(t => t.Id == topicId && t.CourseId == courseId, ct)
            ?? throw new AppException(404, "Không tìm thấy Topic trong khóa học");
        if ((request.Summary?.Length ?? 0) > 2000) throw new AppException(400, "Tóm tắt chủ đề tối đa 2000 ký tự");
        var from = Utc(request.AvailableFrom); var until = Utc(request.AvailableUntil);
        if (from is not null && until is not null && until <= from) throw new AppException(400, "Giờ đóng chủ đề phải sau giờ mở");
        if (request.RequiredQuizId is int quizId)
        {
            if (!await _db.Quizzes.AnyAsync(q => q.Id == quizId && q.CourseId == courseId, ct))
                throw new AppException(400, "Quiz điều kiện phải thuộc cùng khóa học");
            if (await _db.Quizzes.AnyAsync(q => q.Id == quizId && q.TopicId == topicId, ct))
                throw new AppException(400, "Quiz điều kiện đang nằm trong chính chủ đề này; chọn Quiz của chủ đề khác hoặc chuyển Quiz ra ngoài");
            if (request.RequiredScore is not decimal score || score < 0 || score > LearningRules.MaxScore)
                throw new AppException(400, "Điểm Quiz yêu cầu từ 0 đến 10");
        }
        topic.Summary = request.Summary?.Trim() ?? "";
        topic.IsHidden = request.IsHidden;
        topic.AvailableFrom = from; topic.AvailableUntil = until;
        topic.RequiredQuizId = request.RequiredQuizId;
        topic.RequiredScore = request.RequiredQuizId is null ? null : Math.Round(request.RequiredScore!.Value, 2, MidpointRounding.AwayFromZero);
        await _db.SaveChangesAsync(ct);
        return Map(topic);
    }
    public async Task<List<TopicDto>> ReorderTopicsAsync(int courseId, int lecturerId, TopicOrderRequest request, CancellationToken ct)
    {
        await RequireOwnerAsync(courseId, lecturerId, ct);
        var topics = await _db.Topics.Where(t => t.CourseId == courseId).ToListAsync(ct);
        var ids = request.TopicIds ?? new List<int>();
        if (ids.Count != topics.Count || ids.Distinct().Count() != ids.Count || ids.Any(id => topics.All(t => t.Id != id)))
            throw new AppException(400, "Danh sách thứ tự phải gồm đủ mọi chủ đề của khóa học, mỗi chủ đề một lần");
        for (var i = 0; i < ids.Count; i++) topics.Single(t => t.Id == ids[i]).SortOrder = i + 1;
        await _db.SaveChangesAsync(ct);
        return topics.OrderBy(t => t.SortOrder).Select(t => Map(t)).ToList();
    }
    public async Task<List<BulkEnrollRow>> BulkEnrollAsync(int courseId, int lecturerId, BulkEnrollRequest request, CancellationToken ct)
    {
        await RequireOwnerAsync(courseId, lecturerId, ct);
        var identifiers = (request.Identifiers ?? new List<string>()).Select(x => x?.Trim() ?? "").Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (identifiers.Count == 0 || identifiers.Count > 500) throw new AppException(400, "Nhập từ 1 đến 500 username hoặc email, mỗi dòng một người");
        var lowered = identifiers.Select(x => x.ToLowerInvariant()).ToList();
        var users = await _db.Users.Where(u => lowered.Contains(u.Username) || (u.Email != null && lowered.Contains(u.Email.ToLower()))).ToListAsync(ct);
        var enrolled = await _db.Enrollments.Where(e => e.CourseId == courseId).Select(e => e.StudentId).ToListAsync(ct);
        var result = new List<BulkEnrollRow>();
        var now = DateTime.UtcNow;
        foreach (var id in identifiers)
        {
            var key = id.ToLowerInvariant();
            var user = users.FirstOrDefault(u => u.Username == key) ?? users.FirstOrDefault(u => u.Email != null && u.Email.ToLower() == key);
            if (user is null) { result.Add(new(id, "NotFound")); continue; }
            if (user.Role != Roles.Student) { result.Add(new(id, "NotStudent", user.Username, user.FullName)); continue; }
            if (user.IsLocked) { result.Add(new(id, "Locked", user.Username, user.FullName)); continue; }
            if (enrolled.Contains(user.Id)) { result.Add(new(id, "AlreadyEnrolled", user.Username, user.FullName)); continue; }
            _db.Enrollments.Add(new Enrollment { CourseId = courseId, StudentId = user.Id, EnrolledAt = now });
            enrolled.Add(user.Id);
            result.Add(new(id, "Enrolled", user.Username, user.FullName));
        }
        await _db.SaveChangesAsync(ct);
        return result;
    }
    public async Task<TopicDto> CreateTopicAsync(int courseId, int lecturerId, TopicRequest request, CancellationToken ct)
    {
        await RequireOwnerAsync(courseId, lecturerId, ct);
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 150)
            throw new AppException(400, "Tên Topic phải từ 1 đến 150 ký tự");
        var nextOrder = (await _db.Topics.Where(t => t.CourseId == courseId).MaxAsync(t => (int?)t.SortOrder, ct) ?? 0) + 1;
        var topic = new Topic { CourseId = courseId, Name = request.Name.Trim(), SortOrder = nextOrder };
        _db.Topics.Add(topic); await _db.SaveChangesAsync(ct);
        return Map(topic);
    }
    public async Task<TopicDto> UpdateTopicAsync(int courseId, int topicId, int lecturerId, TopicRequest request, CancellationToken ct)
    {
        await RequireOwnerAsync(courseId, lecturerId, ct);
        var topic = await _db.Topics.SingleOrDefaultAsync(t => t.Id == topicId && t.CourseId == courseId, ct)
            ?? throw new AppException(404, "Không tìm thấy Topic trong khóa học");
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 150)
            throw new AppException(400, "Tên Topic phải từ 1 đến 150 ký tự");
        topic.Name = request.Name.Trim();
        await _db.SaveChangesAsync(ct);
        return Map(topic);
    }
}
