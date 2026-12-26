using System.Diagnostics;
using System.Text.Json;
using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Adapters;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.AiAssistModule.Abstracts;
using LMS.CoreApplicationServices.AiAssistModule.Dtos;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.QuizModule.Implements;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LMS.CoreApplicationServices.AiAssistModule.Implements;

public sealed class AiAssistService : IAiAssistService
{
    private const int MaxExplanationChars = 2000;
    private const int MaxSummaryChars = 5000;
    private const int MaxFeedbackChars = 3000;
    private readonly LmsDbContext _db;
    private readonly ICourseService _courses;
    private readonly IAiTextClient _ai;
    private readonly ISubmissionStorage? _submissions;
    private readonly int _maxSource;
    private readonly TimeProvider _clock;
    public AiAssistService(LmsDbContext db, ICourseService courses, IAiTextClient ai, ISubmissionStorage? submissions = null,
        IConfiguration? configuration = null, TimeProvider? clock = null)
    {
        _db = db; _courses = courses; _ai = ai; _submissions = submissions; _clock = clock ?? TimeProvider.System;
        _maxSource = Math.Clamp((configuration ?? new ConfigurationBuilder().Build()).GetValue("Ai:MaxSourceCharacters", 16000), 1000, 50000);
    }
    private DateTime Now => _clock.GetUtcNow().UtcDateTime;
    private bool Configured => _ai is not DisabledAiClient;

    /// <summary>Trạng thái bật/tắt của một tính năng AI trong khóa học; chưa cấu hình thì theo mặc định (chỉ sinh câu hỏi bật).</summary>
    public static async Task<bool> IsEnabledAsync(LmsDbContext db, int courseId, string feature, CancellationToken ct)
    {
        var row = await db.CourseAiSettings.AsNoTracking().SingleOrDefaultAsync(s => s.CourseId == courseId && s.Feature == feature, ct);
        return row?.Enabled ?? AiFeature.DefaultEnabled(feature);
    }
    private async Task RequireEnabledAsync(int courseId, string feature, string label, CancellationToken ct)
    {
        if (!Configured) throw new AppException(503, "AI chưa được cấu hình trên máy chủ");
        if (!await IsEnabledAsync(_db, courseId, feature, ct))
            throw new AppException(403, $"Giảng viên chưa bật tính năng {label} cho khóa học này");
    }

    public async Task<CourseAiSettingsDto> SettingsAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        await _courses.RequireMemberAsync(courseId, userId, role, ct);
        var rows = await _db.CourseAiSettings.AsNoTracking().Where(s => s.CourseId == courseId).ToListAsync(ct);
        return new(courseId, Configured, AiFeature.All.ToDictionary(f => f,
            f => rows.SingleOrDefault(r => r.Feature == f)?.Enabled ?? AiFeature.DefaultEnabled(f)));
    }

    public async Task<CourseAiSettingsDto> UpdateSettingsAsync(int courseId, int lecturerId, CourseAiSettingsRequest request, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(courseId, lecturerId, ct);
        var features = request.Features ?? new Dictionary<string, bool>();
        if (features.Count == 0 || features.Keys.Any(k => !AiFeature.All.Contains(k)))
            throw new AppException(400, "Tính năng AI chỉ nhận Questions, Summary, Explain, Feedback");
        var rows = await _db.CourseAiSettings.Where(s => s.CourseId == courseId).ToListAsync(ct);
        foreach (var (feature, enabled) in features)
        {
            var row = rows.SingleOrDefault(r => r.Feature == feature);
            if (row is null) _db.CourseAiSettings.Add(new CourseAiSetting { CourseId = courseId, Feature = feature, Enabled = enabled });
            else row.Enabled = enabled;
        }
        await _db.SaveChangesAsync(ct);
        return await SettingsAsync(courseId, lecturerId, Roles.Lecturer, ct);
    }

    private async Task<string> CallAsync(int? courseId, int userId, string feature, string instructions, object payload, int maxChars, CancellationToken ct)
    {
        var budget = new AiRequestBudget(2);
        var timer = Stopwatch.StartNew();
        var log = new AiUsageLog { CourseId = courseId, UserId = userId, Feature = feature, CreatedAt = Now };
        try
        {
            var text = await _ai.GenerateTextAsync(instructions, JsonSerializer.Serialize(payload), maxChars, budget, ct);
            if (string.IsNullOrWhiteSpace(text)) throw new AiClientException(422, "AI không trả nội dung");
            log.Status = "Success";
            return text.Trim();
        }
        catch (AiClientException ex)
        {
            log.Status = "Failed";
            throw new AppException(ex.StatusCode, ex.Message);
        }
        finally
        {
            log.ProviderRequestCount = budget.Used;
            log.DurationMilliseconds = timer.ElapsedMilliseconds;
            if (string.IsNullOrEmpty(log.Status)) log.Status = "Failed";
            _db.AiUsageLogs.Add(log);
            try { await _db.SaveChangesAsync(CancellationToken.None); }
            catch (DbUpdateException) { _db.Entry(log).State = EntityState.Detached; }
        }
    }
    private static string Clip(string text, int max)
    {
        if (text.Length <= max) return text;
        var count = max;
        if (char.IsHighSurrogate(text[count - 1])) count--;
        return text[..count];
    }

    public async Task<AiTextDto> ExplainAsync(int attemptId, int questionId, int studentId, CancellationToken ct)
    {
        var attempt = await _db.QuizAttempts.Include(a => a.Quiz).SingleOrDefaultAsync(a => a.Id == attemptId, ct)
            ?? throw new AppException(404, "Không tìm thấy bài làm");
        if (attempt.StudentId != studentId) throw new AppException(403, "Chỉ xem giải thích cho bài làm của chính mình");
        if (attempt.Status != AttemptStatus.Submitted) throw new AppException(409, "Bài làm chưa nộp");
        if (!attempt.Quiz.ReviewShowDetails || !attempt.Quiz.ReviewShowAnswers)
            throw new AppException(403, "Giảng viên chưa cho xem đáp án của bài kiểm tra này nên AI không giải thích");
        var answer = await _db.StudentAnswers.Include(a => a.Question).ThenInclude(q => q.Options).Include(a => a.Question).ThenInclude(q => q.Material)
            .SingleOrDefaultAsync(a => a.AttemptId == attemptId && a.QuestionId == questionId, ct) ?? throw new AppException(404, "Không có câu trả lời cho câu hỏi này");
        if (answer.IsCorrect) throw new AppException(409, "Câu này đã làm đúng");
        if (!string.IsNullOrWhiteSpace(answer.AiExplanation)) return new(answer.AiExplanation!, true);
        await RequireEnabledAsync(attempt.Quiz.CourseId, AiFeature.Explain, "AI giải thích câu sai", ct);
        var q = answer.Question;
        var chosen = answer.SelectedOptionIds.Length > 0
            ? answer.SelectedOptionIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet()
            : new HashSet<int> { answer.SelectedOptionId };
        string excerpt = "";
        if (q.Material is { IsDeleted: false } material && q.SourceStartCharacter is int start && q.SourceEndCharacter is int end &&
            start >= 0 && end <= material.ExtractedText.Length && end > start)
            excerpt = Clip(material.ExtractedText[start..end], 4000);
        // Không gửi họ tên, MSSV hay email: chỉ câu hỏi, phương án, lựa chọn và đoạn học liệu (NFR15).
        var payload = new
        {
            question = q.Content,
            options = q.Options.OrderBy(o => o.Id).Select(o => new { content = o.Content, isCorrect = o.IsCorrect, chosenByStudent = chosen.Contains(o.Id) }),
            lecturerExplanation = q.Explanation,
            sourceExcerpt = excerpt
        };
        var text = await CallAsync(attempt.Quiz.CourseId, studentId, AiFeature.Explain,
            "Bạn là trợ giảng. Hãy giải thích bằng tiếng Việt, tối đa 150 từ, vì sao lựa chọn của sinh viên (chosenByStudent=true) chưa đúng " +
            "và vì sao đáp án đúng (isCorrect=true) đúng. Chỉ dựa trên câu hỏi, giải thích của giảng viên và đoạn tài liệu sourceExcerpt; " +
            "nếu không đủ dữ kiện, nói rõ sinh viên nên xem lại phần nào.", payload, MaxExplanationChars, ct);
        answer.AiExplanation = text;
        await _db.SaveChangesAsync(ct);
        return new(text);
    }

    public async Task<MaterialSummaryDto> SummarizeAsync(int materialId, int lecturerId, CancellationToken ct)
    {
        var material = await _db.LearningMaterials.SingleOrDefaultAsync(m => m.Id == materialId && !m.IsDeleted, ct)
            ?? throw new AppException(404, "Không tìm thấy học liệu");
        await _courses.RequireOwnerAsync(material.CourseId, lecturerId, ct);
        await RequireEnabledAsync(material.CourseId, AiFeature.Summary, "AI tóm tắt học liệu", ct);
        if (string.IsNullOrWhiteSpace(material.ExtractedText)) throw new AppException(400, "Học liệu chưa có văn bản trích xuất để tóm tắt");
        var partial = material.ExtractedText.Length > _maxSource;
        var payload = new { title = material.Title, sourceText = Clip(material.ExtractedText, _maxSource) };
        var text = await CallAsync(material.CourseId, lecturerId, AiFeature.Summary,
            "Hãy tóm tắt học liệu cho sinh viên bằng tiếng Việt, tối đa 200 từ: 4–6 ý chính, mỗi ý một dòng bắt đầu bằng \"- \", " +
            "cuối cùng một dòng \"Cần ghi nhớ: ...\". Chỉ dùng nội dung trong sourceText.", payload, MaxSummaryChars, ct);
        var row = await _db.MaterialSummaries.SingleOrDefaultAsync(s => s.MaterialId == materialId, ct);
        if (row is null) _db.MaterialSummaries.Add(row = new MaterialSummary { MaterialId = materialId });
        row.Summary = Clip(text, 6000);
        row.CreatedAt = Now;
        await _db.SaveChangesAsync(ct);
        return new(materialId, row.Summary, QuizService.AsUtc(row.CreatedAt)!.Value, partial);
    }

    public async Task<MaterialSummaryDto> GetSummaryAsync(int materialId, int userId, string role, CancellationToken ct)
    {
        var material = await _db.LearningMaterials.AsNoTracking().SingleOrDefaultAsync(m => m.Id == materialId && !m.IsDeleted, ct)
            ?? throw new AppException(404, "Không tìm thấy học liệu");
        await _courses.RequireMemberAsync(material.CourseId, userId, role, ct);
        if (role == Roles.Student)
        {
            if (!await IsEnabledAsync(_db, material.CourseId, AiFeature.Summary, ct)) throw new AppException(404, "Chưa có tóm tắt");
            if ((await TopicAccess.LockedForStudentAsync(_db, material.CourseId, userId, Now, ct)).ContainsKey(material.TopicId))
                throw new AppException(403, "Chủ đề chưa mở");
        }
        var row = await _db.MaterialSummaries.AsNoTracking().SingleOrDefaultAsync(s => s.MaterialId == materialId, ct)
            ?? throw new AppException(404, "Chưa có tóm tắt");
        return new(materialId, row.Summary, QuizService.AsUtc(row.CreatedAt)!.Value, material.ExtractedText.Length > _maxSource);
    }

    public async Task<AiTextDto> FeedbackDraftAsync(int submissionId, int lecturerId, CancellationToken ct)
    {
        var s = await _db.AssignmentSubmissions.AsNoTracking().Include(x => x.Assignment).Include(x => x.Files)
            .SingleOrDefaultAsync(x => x.Id == submissionId, ct) ?? throw new AppException(404, "Không tìm thấy bài nộp");
        await _courses.RequireOwnerAsync(s.Assignment.CourseId, lecturerId, ct);
        await RequireEnabledAsync(s.Assignment.CourseId, AiFeature.Feedback, "AI gợi ý nhận xét", ct);
        var text = s.Text;
        // Lấy thêm chữ từ tệp TXT, MD, PDF, DOCX, PPTX của bài nộp; ảnh và ZIP không đọc được.
        if (_submissions is not null)
            foreach (var f in s.Files.OrderBy(f => f.Id))
            {
                var ext = Path.GetExtension(f.OriginalName).ToLowerInvariant();
                if (ext is not (".txt" or ".md" or ".pdf" or ".docx" or ".pptx") || text.Length >= _maxSource) continue;
                try
                {
                    await using var stream = _submissions.OpenRead(f.StoredName);
                    var extracted = await new MaterialTextExtractor().ExtractAsync(stream, ext, ct);
                    if (!string.IsNullOrWhiteSpace(extracted.Text)) text += $"\n\n[Tệp {f.OriginalName}]\n" + extracted.Text;
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or FileNotFoundException) { }
            }
        if (string.IsNullOrWhiteSpace(text)) throw new AppException(400, "Bài nộp không có chữ để AI đọc (ảnh hoặc ZIP chưa hỗ trợ)");
        // Chỉ gửi đề bài và nội dung bài làm, không gửi tên sinh viên (NFR15). AI không cho điểm.
        var payload = new { assignment = s.Assignment.Title, requirement = Clip(s.Assignment.Description, 3000), submission = Clip(text, _maxSource) };
        var draft = await CallAsync(s.Assignment.CourseId, lecturerId, AiFeature.Feedback,
            "Bạn hỗ trợ giảng viên viết nhận xét bài tập. Viết bản nháp nhận xét tiếng Việt, tối đa 150 từ: 2 điểm làm tốt, 2 điểm cần cải thiện, " +
            "1 gợi ý cụ thể, giọng văn tôn trọng. Không cho điểm, không đoán thông tin không có trong bài.", payload, MaxFeedbackChars, ct);
        return new(draft, false, "Bản nháp do AI gợi ý; giảng viên sửa trước khi lưu");
    }

    public async Task<AiUsageDto> UsageAsync(int days, CancellationToken ct)
    {
        days = Math.Clamp(days, 1, 365);
        var to = Now; var from = to.AddDays(-days);
        var generation = await _db.AIGenerationLogs.AsNoTracking().Where(l => l.CreatedAt >= from)
            .Select(l => new { l.Status, Calls = l.ProviderRequestCount ?? 0 }).ToListAsync(ct);
        var others = await _db.AiUsageLogs.AsNoTracking().Where(l => l.CreatedAt >= from)
            .Select(l => new { l.Feature, l.Status, l.ProviderRequestCount }).ToListAsync(ct);
        var rows = new List<AiUsageRowDto>
        {
            new(AiFeature.Questions, generation.Count, generation.Count(g => g.Status == "Success"), generation.Count(g => g.Status != "Success"), generation.Sum(g => g.Calls))
        };
        foreach (var feature in AiFeature.All.Where(f => f != AiFeature.Questions))
        {
            var mine = others.Where(o => o.Feature == feature).ToList();
            rows.Add(new(feature, mine.Count, mine.Count(m => m.Status == "Success"), mine.Count(m => m.Status != "Success"), mine.Sum(m => m.ProviderRequestCount)));
        }
        return new(from, to, Configured, rows);
    }
}
