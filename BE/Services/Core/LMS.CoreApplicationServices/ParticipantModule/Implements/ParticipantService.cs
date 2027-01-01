using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.ParticipantModule.Abstracts;
using LMS.CoreApplicationServices.ParticipantModule.Dtos;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.ParticipantModule.Implements;

public sealed class ParticipantService : IParticipantService
{
    // Ghi lại tối đa mỗi phút một lần để mở trang liên tục không ghi CSDL liên tục.
    private static readonly TimeSpan AccessGranularity = TimeSpan.FromMinutes(1);
    private readonly LmsDbContext _db;
    private readonly ICourseService _courses;
    private readonly TimeProvider _clock;
    public ParticipantService(LmsDbContext db, ICourseService courses, TimeProvider? clock = null)
    {
        _db = db; _courses = courses; _clock = clock ?? TimeProvider.System;
    }

    private static DateTime? Utc(DateTime? value) => value is null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);

    public async Task RecordAccessAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        await _courses.RequireMemberAsync(courseId, userId, role, ct);
        if (role == Roles.Admin) return;
        var now = _clock.GetUtcNow().UtcDateTime;
        var row = await _db.CourseAccesses.SingleOrDefaultAsync(a => a.CourseId == courseId && a.UserId == userId, ct);
        if (row is null) _db.CourseAccesses.Add(new CourseAccess { CourseId = courseId, UserId = userId, LastAccessAt = now });
        else if (now - DateTime.SpecifyKind(row.LastAccessAt, DateTimeKind.Utc) >= AccessGranularity) row.LastAccessAt = now;
        else return;
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex))
        {
            // Hai tab mở cùng lúc: bản ghi đã được tab kia tạo, bỏ qua.
        }
    }

    public async Task<ParticipantListDto> ListAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        await _courses.RequireMemberAsync(courseId, userId, role, ct);
        var course = await _db.Courses.AsNoTracking().Include(c => c.Lecturer).SingleAsync(c => c.Id == courseId, ct);
        var full = role == Roles.Admin || (role == Roles.Lecturer && course.LecturerId == userId);
        var access = await _db.CourseAccesses.AsNoTracking().Where(a => a.CourseId == courseId)
            .ToDictionaryAsync(a => a.UserId, a => a.LastAccessAt, ct);
        var students = await _db.Enrollments.AsNoTracking().Where(e => e.CourseId == courseId)
            .Select(e => new { e.StudentId, e.EnrolledAt, e.Student.FullName, e.Student.Username, e.Student.Email, e.Student.IsLocked })
            .ToListAsync(ct);
        var list = new List<ParticipantDto>();
        ParticipantDto Row(int id, string name, string r, string username, string? email, DateTime? enrolled, bool locked) => full
            ? new(id, name, r, id == userId, username, email, Utc(enrolled), Utc(access.TryGetValue(id, out var at) ? at : null), locked)
            : new(id, name, r, id == userId);
        list.Add(Row(course.LecturerId, course.Lecturer.FullName, Roles.Lecturer, course.Lecturer.Username, course.Lecturer.Email, null, course.Lecturer.IsLocked));
        // Sinh viên không thấy tài khoản đã bị khóa của bạn học; giảng viên thấy đủ để xử lý.
        list.AddRange(students.Where(s => full || !s.IsLocked)
            .Select(s => Row(s.StudentId, s.FullName, Roles.Student, s.Username, s.Email, s.EnrolledAt, s.IsLocked)));
        return new(courseId, full, list.OrderBy(p => p.Role == Roles.Lecturer ? 0 : 1).ThenBy(p => p.FullName, StringComparer.CurrentCulture).ToList());
    }

    public async Task DeleteTopicAsync(int courseId, int topicId, int lecturerId, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(courseId, lecturerId, ct);
        var topic = await _db.Topics.SingleOrDefaultAsync(t => t.Id == topicId && t.CourseId == courseId, ct)
            ?? throw new AppException(404, "Không tìm thấy chủ đề trong khóa học");
        var used = await _db.LearningMaterials.AnyAsync(m => m.TopicId == topicId, ct)
            || await _db.Questions.AnyAsync(q => q.TopicId == topicId, ct)
            || await _db.CourseResources.AnyAsync(r => r.TopicId == topicId, ct)
            || await _db.Assignments.AnyAsync(a => a.TopicId == topicId, ct)
            || await _db.Quizzes.AnyAsync(q => q.TopicId == topicId, ct)
            || await _db.MaterialRecommendations.AnyAsync(r => r.TopicId == topicId, ct);
        if (used) throw new AppException(409, "Chủ đề còn học liệu, câu hỏi, bài tập, Quiz hoặc liên kết. Chuyển hoặc xóa chúng trước khi xóa chủ đề.");
        foreach (var t in await _db.Topics.Where(t => t.CourseId == courseId && t.SortOrder > topic.SortOrder).ToListAsync(ct)) t.SortOrder--;
        _db.Topics.Remove(topic);
        await _db.SaveChangesAsync(ct);
    }

    public async Task SetQuizTopicAsync(int quizId, int lecturerId, QuizTopicRequest request, CancellationToken ct)
    {
        var quiz = await _db.Quizzes.SingleOrDefaultAsync(q => q.Id == quizId, ct) ?? throw new AppException(404, "Không thấy Quiz");
        await _courses.RequireOwnerAsync(quiz.CourseId, lecturerId, ct);
        if (request.TopicId is int topicId && !await _db.Topics.AnyAsync(t => t.Id == topicId && t.CourseId == quiz.CourseId, ct))
            throw new AppException(400, "Chủ đề không thuộc khóa học của Quiz");
        if (request.TopicId is int target && await _db.Topics.AnyAsync(t => t.Id == target && t.RequiredQuizId == quizId, ct))
            throw new AppException(400, "Quiz này là điều kiện mở của chính chủ đề đó; bỏ điều kiện trước khi chuyển Quiz vào");
        quiz.TopicId = request.TopicId;
        await _db.SaveChangesAsync(ct);
    }
}
