using LMS.Constants;
using LMS.Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.Common;

/// <summary>Giới hạn truy cập chủ đề cho sinh viên (FR19, FR31): chủ đề ẩn, chưa mở, đã đóng hoặc chưa đạt điểm Quiz yêu cầu.
/// Học liệu, liên kết, bài tập và Quiz thuộc chủ đề bị khóa không hiện và không mở được.</summary>
public static class TopicAccess
{
    /// <summary>Trả về TopicId → lý do bị khóa. Chủ đề ẩn có lý do "Hidden" để nơi gọi bỏ hẳn khỏi danh sách.</summary>
    public static async Task<Dictionary<int, string>> LockedForStudentAsync(LmsDbContext db, int courseId, int studentId, DateTime now, CancellationToken ct)
    {
        var topics = await db.Topics.AsNoTracking().Where(t => t.CourseId == courseId &&
                (t.IsHidden || t.AvailableFrom != null || t.AvailableUntil != null || t.RequiredQuizId != null))
            .Select(t => new { t.Id, t.IsHidden, t.AvailableFrom, t.AvailableUntil, t.RequiredQuizId, t.RequiredScore }).ToListAsync(ct);
        var result = new Dictionary<int, string>();
        if (topics.Count == 0) return result;
        var quizIds = topics.Where(t => t.RequiredQuizId != null).Select(t => t.RequiredQuizId!.Value).Distinct().ToList();
        var best = quizIds.Count == 0 ? new Dictionary<int, decimal>() : (await db.QuizAttempts.AsNoTracking()
                .Where(a => quizIds.Contains(a.QuizId) && a.StudentId == studentId && a.Status == AttemptStatus.Submitted)
                .Select(a => new { a.QuizId, a.Score }).ToListAsync(ct))
            .GroupBy(a => a.QuizId).ToDictionary(g => g.Key, g => g.Max(a => a.Score));
        var quizTitles = quizIds.Count == 0 ? new Dictionary<int, string>() : await db.Quizzes.AsNoTracking()
            .Where(q => quizIds.Contains(q.Id)).ToDictionaryAsync(q => q.Id, q => q.Title, ct);
        foreach (var t in topics)
        {
            if (t.IsHidden) { result[t.Id] = Hidden; continue; }
            var from = AsUtc(t.AvailableFrom); var until = AsUtc(t.AvailableUntil);
            if (from is DateTime f && now < f) { result[t.Id] = $"Mở từ {VietnamTime.Format(f)}"; continue; }
            if (until is DateTime u && now > u) { result[t.Id] = $"Đã đóng lúc {VietnamTime.Format(u)}"; continue; }
            if (t.RequiredQuizId is int quizId)
            {
                var need = t.RequiredScore ?? 0;
                if (!best.TryGetValue(quizId, out var score) || score < need)
                    result[t.Id] = $"{ScoreRule} {need:0.##} điểm Quiz \"{quizTitles.GetValueOrDefault(quizId, $"#{quizId}")}\"";
            }
        }
        return result;
    }
    public const string Hidden = "Hidden";
    private const string ScoreRule = "Cần đạt";

    /// <summary>QuizId → lý do sinh viên chưa làm được vì chủ đề chứa Quiz bị khóa.
    /// Quiz là điều kiện mở của chính chủ đề đó vẫn làm được, nếu không chủ đề sẽ không bao giờ mở.</summary>
    public static async Task<Dictionary<int, string>> LockedQuizzesForStudentAsync(LmsDbContext db, int courseId, int studentId, DateTime now, CancellationToken ct)
    {
        var topics = await LockedForStudentAsync(db, courseId, studentId, now, ct);
        if (topics.Count == 0) return new();
        var topicIds = topics.Keys.ToList();
        var required = await db.Topics.AsNoTracking().Where(t => topicIds.Contains(t.Id) && t.RequiredQuizId != null)
            .ToDictionaryAsync(t => t.Id, t => t.RequiredQuizId!.Value, ct);
        var quizzes = await db.Quizzes.AsNoTracking().Where(q => q.CourseId == courseId && q.TopicId != null && topicIds.Contains(q.TopicId.Value))
            .Select(q => new { q.Id, TopicId = q.TopicId!.Value }).ToListAsync(ct);
        return quizzes.Where(q => !(topics[q.TopicId].StartsWith(ScoreRule, StringComparison.Ordinal) && required.GetValueOrDefault(q.TopicId) == q.Id))
            .ToDictionary(q => q.Id, q => topics[q.TopicId]);
    }
    /// <summary>Thông báo lỗi khi sinh viên mở một mục thuộc chủ đề bị khóa.</summary>
    public static string Message(string reason) => reason == Hidden ? "Chủ đề đang ẩn" : $"Chủ đề chưa mở: {reason}";
    private static DateTime? AsUtc(DateTime? value) => value is null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
}
