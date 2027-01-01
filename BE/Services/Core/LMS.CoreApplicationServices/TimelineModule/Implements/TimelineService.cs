using LMS.Constants;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.AnnouncementModule.Implements;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.QuizModule.Implements;
using LMS.CoreApplicationServices.TimelineModule.Abstracts;
using LMS.CoreApplicationServices.TimelineModule.Dtos;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.TimelineModule.Implements;

public sealed class TimelineService : ITimelineService
{
    private const int HorizonDays = 30;
    private const int PastDays = 7;
    private readonly LmsDbContext _db;
    private readonly TimeProvider _clock;
    public TimelineService(LmsDbContext db, TimeProvider? clock = null) { _db = db; _clock = clock ?? TimeProvider.System; }

    public async Task<TimelineDto> MineAsync(int userId, string role, CancellationToken ct)
    {
        if (role is not (Roles.Student or Roles.Lecturer)) throw new AppException(403, "Timeline dành cho giảng viên và sinh viên");
        var now = _clock.GetUtcNow().UtcDateTime;
        var from = now.AddDays(-PastDays);
        var to = now.AddDays(HorizonDays);
        var courses = role == Roles.Student
            ? await _db.Enrollments.AsNoTracking().Where(e => e.StudentId == userId && e.Course.DeletedAt == null && !e.Course.IsHidden).Select(e => new { e.CourseId, e.Course.Code }).ToListAsync(ct)
            : await _db.Courses.AsNoTracking().Where(c => c.LecturerId == userId && c.DeletedAt == null).Select(c => new { CourseId = c.Id, c.Code }).ToListAsync(ct);
        var courseIds = courses.Select(c => c.CourseId).ToList();
        string Code(int id) => courses.First(c => c.CourseId == id).Code;
        var items = new List<TimelineItemDto>();

        var assignments = await _db.Assignments.AsNoTracking().Where(a => courseIds.Contains(a.CourseId) && a.DueAt >= from && a.DueAt <= to)
            .Select(a => new { a.Id, a.CourseId, a.TopicId, a.Title, a.DueAt, a.CutoffAt }).ToListAsync(ct);
        var assignmentIds = assignments.Select(a => a.Id).ToList();
        if (role == Roles.Student)
        {
            var submitted = await _db.AssignmentSubmissions.AsNoTracking().Where(s => s.StudentId == userId && assignmentIds.Contains(s.AssignmentId))
                .Select(s => s.AssignmentId).ToListAsync(ct);
            // Mục thuộc chủ đề ẩn hoặc đang khóa không lên lịch, giống trang khóa học (FR31).
            var lockedTopics = new HashSet<int>();
            var lockedQuizzes = new HashSet<int>();
            foreach (var courseId in courseIds)
            {
                lockedTopics.UnionWith((await TopicAccess.LockedForStudentAsync(_db, courseId, userId, now, ct)).Keys);
                lockedQuizzes.UnionWith((await TopicAccess.LockedQuizzesForStudentAsync(_db, courseId, userId, now, ct)).Keys);
            }
            foreach (var a in assignments.Where(a => a.TopicId is not int t || !lockedTopics.Contains(t)))
            {
                var due = QuizService.AsUtc(a.DueAt)!.Value;
                var done = submitted.Contains(a.Id);
                items.Add(new("Assignment", a.CourseId, Code(a.CourseId), a.Id, a.Title, due,
                    done ? "Đã nộp" : due < now ? "Quá hạn nộp" : "Hạn nộp bài tập", done, !done && due < now));
            }
            var quizzes = await _db.Quizzes.AsNoTracking().Where(q => courseIds.Contains(q.CourseId) && q.Status == QuizStatus.Published &&
                    ((q.CloseAt != null && q.CloseAt >= now && q.CloseAt <= to) || (q.OpenAt != null && q.OpenAt >= now && q.OpenAt <= to)))
                .Select(q => new { q.Id, q.CourseId, q.Title, q.OpenAt, q.CloseAt, q.MaxAttempts }).ToListAsync(ct);
            var quizIds = quizzes.Select(q => q.Id).ToList();
            var used = await _db.QuizAttempts.AsNoTracking().Where(a => a.StudentId == userId && quizIds.Contains(a.QuizId) && a.Status == AttemptStatus.Submitted)
                .GroupBy(a => a.QuizId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
            foreach (var q in quizzes.Where(q => !lockedQuizzes.Contains(q.Id)))
            {
                var done = (used.SingleOrDefault(u => u.Key == q.Id)?.Count ?? 0) >= q.MaxAttempts;
                if (QuizService.AsUtc(q.OpenAt) is DateTime open && open >= now)
                    items.Add(new("QuizOpen", q.CourseId, Code(q.CourseId), q.Id, q.Title, open, "Quiz mở", done, false));
                if (QuizService.AsUtc(q.CloseAt) is DateTime close && close >= now)
                    items.Add(new("QuizClose", q.CourseId, Code(q.CourseId), q.Id, q.Title, close, done ? "Đã làm xong" : "Quiz đóng", done, false));
            }
        }
        else
        {
            var waiting = await _db.AssignmentSubmissions.AsNoTracking().Where(s => courseIds.Contains(s.Assignment.CourseId) && s.Grade == null &&
                    _db.Enrollments.Any(e => e.CourseId == s.Assignment.CourseId && e.StudentId == s.StudentId))
                .GroupBy(s => new { s.AssignmentId, s.Assignment.CourseId, s.Assignment.Title, s.Assignment.DueAt })
                .Select(g => new { g.Key.AssignmentId, g.Key.CourseId, g.Key.Title, g.Key.DueAt, Count = g.Count() }).ToListAsync(ct);
            foreach (var w in waiting)
                items.Add(new("Grading", w.CourseId, Code(w.CourseId), w.AssignmentId, w.Title, QuizService.AsUtc(w.DueAt)!.Value,
                    $"{w.Count} bài chờ chấm", false, false));
            foreach (var a in assignments.Where(a => waiting.All(w => w.AssignmentId != a.Id)))
                items.Add(new("Assignment", a.CourseId, Code(a.CourseId), a.Id, a.Title, QuizService.AsUtc(a.DueAt)!.Value, "Hạn nộp bài tập", false, false));
        }

        var announcements = await _db.Announcements.AsNoTracking().Include(a => a.Course).Include(a => a.Author)
            .Where(a => courseIds.Contains(a.CourseId) && (a.IsPinned || a.CreatedAt >= now.AddDays(-14)))
            .OrderByDescending(a => a.CreatedAt).Take(10).ToListAsync(ct);
        return new(now, items.OrderBy(i => i.Done).ThenBy(i => i.When).ToList(),
            announcements.OrderByDescending(a => a.IsPinned).ThenByDescending(a => a.CreatedAt).Select(AnnouncementService.Map).ToList());
    }
}
