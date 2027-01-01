using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.GradebookModule.Abstracts;
using LMS.CoreApplicationServices.GradebookModule.Dtos;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.GradebookModule.Implements;

public sealed class GradebookService : IGradebookService
{
    private readonly LmsDbContext _db;
    private readonly ICourseService _courses;
    public GradebookService(LmsDbContext db, ICourseService courses) { _db = db; _courses = courses; }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public async Task<GradebookDto> GetAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        await _courses.RequireMemberAsync(courseId, userId, role, ct);
        if (role == Roles.Admin) throw new AppException(403, "Sổ điểm dành cho giảng viên và sinh viên của khóa học");
        return await BuildAsync(courseId, role == Roles.Student ? userId : null, ct);
    }

    private async Task<GradebookDto> BuildAsync(int courseId, int? onlyStudentId, CancellationToken ct)
    {
        var course = await _db.Courses.AsNoTracking().SingleAsync(c => c.Id == courseId, ct);
        var quizzes = await _db.Quizzes.AsNoTracking().Where(q => q.CourseId == courseId && (q.Status == QuizStatus.Published || q.Status == QuizStatus.Closed))
            .OrderBy(q => q.PublishedAt).ThenBy(q => q.Id).Select(q => new { q.Id, q.Title, q.GradingMethod }).ToListAsync(ct);
        var assignments = await _db.Assignments.AsNoTracking().Where(a => a.CourseId == courseId).OrderBy(a => a.DueAt).ThenBy(a => a.Id)
            .Select(a => new { a.Id, a.Title, a.MaxGrade }).ToListAsync(ct);
        var weights = await _db.GradeItems.AsNoTracking().Where(g => g.CourseId == courseId).ToListAsync(ct);
        var keys = quizzes.Select(q => (GradeSource.Quiz, q.Id)).Concat(assignments.Select(a => (GradeSource.Assignment, a.Id))).ToList();
        // Trọng số tùy chỉnh chỉ dùng khi phủ đúng mọi cột hiện có; khi có cột mới thì quay về chia đều để tổng luôn là 100%.
        var custom = weights.Count == keys.Count && keys.All(k => weights.Any(w => w.SourceType == k.Item1 && w.SourceId == k.Item2));
        // Chia đều hai chữ số thập phân; cột cuối nhận phần lẻ để tổng đúng 100% (VD 33,33 + 33,33 + 33,34).
        var share = keys.Count == 0 ? 0 : Math.Floor(10000m / keys.Count) / 100m;
        decimal WeightOf(string type, int id) => custom
            ? weights.Single(w => w.SourceType == type && w.SourceId == id).Weight
            : keys[^1] == (type, id) ? 100m - share * (keys.Count - 1) : share;
        var columns = quizzes.Select(q => new GradeColumnDto(GradeSource.Quiz, q.Id, q.Title, WeightOf(GradeSource.Quiz, q.Id), LearningRules.MaxScore))
            .Concat(assignments.Select(a => new GradeColumnDto(GradeSource.Assignment, a.Id, a.Title, WeightOf(GradeSource.Assignment, a.Id), a.MaxGrade)))
            .ToList();

        var students = await _db.Enrollments.AsNoTracking().Where(e => e.CourseId == courseId && (onlyStudentId == null || e.StudentId == onlyStudentId))
            .Select(e => new { e.StudentId, e.Student.FullName, e.Student.Username }).OrderBy(s => s.FullName).ThenBy(s => s.StudentId).ToListAsync(ct);
        var quizIds = quizzes.Select(q => q.Id).ToList();
        var attempts = await _db.QuizAttempts.AsNoTracking().Where(a => quizIds.Contains(a.QuizId) && a.Status == AttemptStatus.Submitted &&
                (onlyStudentId == null || a.StudentId == onlyStudentId))
            .Select(a => new { a.QuizId, a.StudentId, a.Score, a.AttemptNo }).ToListAsync(ct);
        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var grades = await _db.AssignmentSubmissions.AsNoTracking().Where(s => assignmentIds.Contains(s.AssignmentId) && s.Grade != null &&
                (onlyStudentId == null || s.StudentId == onlyStudentId))
            .Select(s => new { s.AssignmentId, s.StudentId, s.Grade }).ToListAsync(ct);

        var weightSum = columns.Sum(c => c.Weight);
        var rows = students.Select(st =>
        {
            var scores = new List<decimal?>();
            foreach (var q in quizzes)
            {
                var mine = attempts.Where(a => a.QuizId == q.Id && a.StudentId == st.StudentId).ToList();
                scores.Add(mine.Count == 0 ? null : q.GradingMethod == GradingMethod.Last
                    ? mine.OrderBy(a => a.AttemptNo).Last().Score : mine.Max(a => a.Score));
            }
            foreach (var a in assignments)
            {
                var grade = grades.SingleOrDefault(g => g.AssignmentId == a.Id && g.StudentId == st.StudentId)?.Grade;
                scores.Add(grade is decimal g ? Round(g * LearningRules.MaxScore / a.MaxGrade) : null);
            }
            var total = weightSum == 0 ? 0 : Round(columns.Select((c, i) => c.Weight * (scores[i] ?? 0)).Sum() / weightSum);
            return new GradeRowDto(st.StudentId, st.FullName, st.Username, scores, total);
        }).ToList();
        return new(courseId, course.Code, course.Title, columns, rows, custom);
    }

    public async Task<GradebookDto> SetWeightsAsync(int courseId, int lecturerId, GradeWeightsRequest request, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(courseId, lecturerId, ct);
        var current = await BuildAsync(courseId, -1, ct);
        var items = request.Items ?? new List<GradeWeightItem>();
        if (items.Any(i => i is null || !GradeSource.IsValid(i.SourceType) || i.Weight < 0 || i.Weight > 100) ||
            items.Count != current.Columns.Count ||
            current.Columns.Any(c => items.Count(i => i.SourceType == c.SourceType && i.SourceId == c.SourceId) != 1))
            throw new AppException(400, "Cần nhập trọng số 0–100 cho đúng mỗi cột điểm một lần");
        if (Math.Abs(items.Sum(i => i.Weight) - 100m) > 0.01m)
            throw new AppException(400, "Tổng trọng số phải bằng 100%");
        _db.GradeItems.RemoveRange(_db.GradeItems.Where(g => g.CourseId == courseId));
        _db.GradeItems.AddRange(items.Select(i => new GradeItem { CourseId = courseId, SourceType = i.SourceType, SourceId = i.SourceId, Weight = Round(i.Weight) }));
        await _db.SaveChangesAsync(ct);
        return await BuildAsync(courseId, null, ct);
    }

    public async Task<(byte[] Content, string FileName)> ExportAsync(int courseId, int lecturerId, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(courseId, lecturerId, ct);
        var book = await BuildAsync(courseId, null, ct);
        var header = new List<string> { "Tài khoản", "Họ tên" };
        header.AddRange(book.Columns.Select(c => $"{(c.SourceType == GradeSource.Quiz ? "Quiz" : "Bài tập")}: {c.Title} ({c.Weight}%)"));
        header.Add("Tổng (thang 10)");
        var rows = book.Rows.Select(r =>
        {
            var cells = new List<object?> { r.Username, r.StudentName };
            cells.AddRange(r.Scores.Select(s => (object?)s));
            cells.Add(r.Total);
            return (IReadOnlyList<object?>)cells;
        });
        var bytes = SimpleXlsxWriter.Write("So diem", header, rows);
        var code = new string(book.CourseCode.Where(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_').ToArray());
        return (bytes, $"so_diem_{(code.Length == 0 ? courseId.ToString() : code)}.xlsx");
    }
}
