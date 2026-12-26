using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Adapters;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseCopyModule.Abstracts;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.CourseModule.Dtos;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.CourseCopyModule.Implements;

public sealed class CourseCopyService : ICourseCopyService
{
    private readonly LmsDbContext _db;
    private readonly ICourseService _courses;
    private readonly IFileStorage _storage;
    public CourseCopyService(LmsDbContext db, ICourseService courses, IFileStorage storage) { _db = db; _courses = courses; _storage = storage; }

    public async Task<CourseCopyResult> CopyAsync(int sourceCourseId, int lecturerId, CourseCopyRequest request, CancellationToken ct)
    {
        if (request.TargetCourseId == sourceCourseId) throw new AppException(400, "Chọn khóa học đích khác khóa học nguồn");
        await _courses.RequireOwnerAsync(sourceCourseId, lecturerId, ct);
        await _courses.RequireOwnerAsync(request.TargetCourseId, lecturerId, ct);
        var target = request.TargetCourseId;
        var topics = await _db.Topics.AsNoTracking().Where(t => t.CourseId == sourceCourseId).OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(ct);
        var startOrder = (await _db.Topics.Where(t => t.CourseId == target).MaxAsync(t => (int?)t.SortOrder, ct) ?? 0);
        var topicMap = new Dictionary<int, Topic>();
        foreach (var t in topics)
        {
            var copy = new Topic
            {
                CourseId = target, Name = t.Name, Summary = t.Summary, SortOrder = ++startOrder, IsHidden = t.IsHidden,
                AvailableFrom = t.AvailableFrom, AvailableUntil = t.AvailableUntil, RequiredScore = t.RequiredScore
            };
            topicMap[t.Id] = copy;
            _db.Topics.Add(copy);
        }
        var categories = await _db.QuestionCategories.AsNoTracking().Where(c => c.CourseId == sourceCourseId).ToListAsync(ct);
        var targetCategoryNames = await _db.QuestionCategories.Where(c => c.CourseId == target).ToDictionaryAsync(c => c.Name, ct);
        var categoryMap = new Dictionary<int, QuestionCategory>();
        foreach (var c in categories)
        {
            if (!targetCategoryNames.TryGetValue(c.Name, out var existing)) _db.QuestionCategories.Add(existing = new QuestionCategory { CourseId = target, Name = c.Name });
            categoryMap[c.Id] = existing;
        }

        // Học liệu: sao chép tệp sang tên lưu trữ mới để xóa ở khóa này không ảnh hưởng khóa kia.
        var materials = await _db.LearningMaterials.AsNoTracking().Where(m => m.CourseId == sourceCourseId && !m.IsDeleted).OrderBy(m => m.Id).ToListAsync(ct);
        var materialMap = new Dictionary<int, LearningMaterial>();
        var savedPaths = new List<string>();
        try
        {
            foreach (var m in materials)
            {
                string path;
                try
                {
                    await using var source = _storage.OpenRead(m.StoragePath);
                    path = (await _storage.SaveAndExtractAsync(source, m.OriginalFileName, ct)).StoragePath;
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or InvalidDataException) { continue; }
                savedPaths.Add(path);
                var copy = new LearningMaterial
                {
                    CourseId = target, Topic = topicMap[m.TopicId], Title = m.Title, OriginalFileName = m.OriginalFileName, StoragePath = path,
                    ExtractedText = m.ExtractedText, FileFormat = m.FileFormat, ContentType = m.ContentType, SizeBytes = m.SizeBytes,
                    UploadedById = lecturerId, UploadedAt = DateTime.UtcNow, ExtractionStatus = m.ExtractionStatus, ExtractionMessage = m.ExtractionMessage
                };
                materialMap[m.Id] = copy;
                _db.LearningMaterials.Add(copy);
            }
            var resources = await _db.CourseResources.AsNoTracking().Where(r => r.CourseId == sourceCourseId).ToListAsync(ct);
            foreach (var r in resources)
                _db.CourseResources.Add(new CourseResource { CourseId = target, Topic = topicMap[r.TopicId], Kind = r.Kind, Title = r.Title, Url = r.Url, Description = r.Description });

            var questions = await _db.Questions.AsNoTracking().Include(q => q.Options)
                .Where(q => q.CourseId == sourceCourseId && q.Status != QuestionStatus.Rejected).OrderBy(q => q.Id).ToListAsync(ct);
            var questionMap = new Dictionary<int, Question>();
            foreach (var q in questions)
            {
                var copy = new Question
                {
                    CourseId = target, Topic = topicMap[q.TopicId], Material = q.MaterialId is int mid ? materialMap.GetValueOrDefault(mid) : null,
                    Content = q.Content, Explanation = q.Explanation, Source = q.Source, Difficulty = q.Difficulty, Type = q.Type, Status = q.Status,
                    SourceChunkIndex = q.SourceChunkIndex, SourceStartCharacter = q.SourceStartCharacter, SourceEndCharacter = q.SourceEndCharacter,
                    Category = q.CategoryId is int cid ? categoryMap.GetValueOrDefault(cid) : null,
                    Options = q.Options.OrderBy(o => o.Id).Select(o => new AnswerOption { Content = o.Content, IsCorrect = o.IsCorrect }).ToList()
                };
                questionMap[q.Id] = copy;
                _db.Questions.Add(copy);
            }
            var quizzes = await _db.Quizzes.AsNoTracking().Include(q => q.QuizQuestions).Where(q => q.CourseId == sourceCourseId).OrderBy(q => q.Id).ToListAsync(ct);
            var quizMap = new Dictionary<int, Quiz>();
            foreach (var q in quizzes)
            {
                // Quiz luôn về Draft, bỏ giờ mở/đóng để giảng viên đặt lại cho lớp mới.
                var copy = new Quiz
                {
                    CourseId = target, Title = q.Title, Description = q.Description, Status = QuizStatus.Draft,
                    TimeLimitMinutes = q.TimeLimitMinutes, MaxAttempts = q.MaxAttempts, GradingMethod = q.GradingMethod, PassGrade = q.PassGrade,
                    ShuffleQuestions = q.ShuffleQuestions, ShuffleOptions = q.ShuffleOptions, ReviewShowDetails = q.ReviewShowDetails, ReviewShowAnswers = q.ReviewShowAnswers,
                    QuizQuestions = q.QuizQuestions.Where(qq => questionMap.ContainsKey(qq.QuestionId))
                        .Select(qq => new QuizQuestion { Question = questionMap[qq.QuestionId] }).ToList()
                };
                quizMap[q.Id] = copy;
                _db.Quizzes.Add(copy);
            }
            var assignments = await _db.Assignments.AsNoTracking().Where(a => a.CourseId == sourceCourseId).ToListAsync(ct);
            foreach (var a in assignments)
                _db.Assignments.Add(new Assignment
                {
                    CourseId = target, Topic = a.TopicId is int tid ? topicMap[tid] : null, Title = a.Title, Description = a.Description,
                    AllowFrom = a.AllowFrom, DueAt = a.DueAt, CutoffAt = a.CutoffAt, AllowFile = a.AllowFile, AllowText = a.AllowText,
                    MaxFiles = a.MaxFiles, MaxBytes = a.MaxBytes, MaxGrade = a.MaxGrade, CreatedAt = DateTime.UtcNow
                });
            await _db.SaveChangesAsync(ct);
            // Điều kiện mở chủ đề theo Quiz trỏ sang Quiz bản sao.
            foreach (var t in topics.Where(t => t.RequiredQuizId is int id && quizMap.ContainsKey(id)))
                topicMap[t.Id].RequiredQuizId = quizMap[t.RequiredQuizId!.Value].Id;
            foreach (var q in quizzes.Where(q => q.TopicId is int tid && topicMap.ContainsKey(tid)))
                quizMap[q.Id].TopicId = topicMap[q.TopicId!.Value].Id;
            await _db.SaveChangesAsync(ct);
            return new(topics.Count, materialMap.Count, resources.Count, questions.Count, quizzes.Count, assignments.Count);
        }
        catch
        {
            foreach (var path in savedPaths) _storage.Delete(path);
            throw;
        }
    }
}
