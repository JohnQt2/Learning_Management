using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.QuestionModule.Dtos;
using LMS.CoreApplicationServices.QuestionModule.Implements;
using LMS.CoreApplicationServices.QuizModule.Dtos;
using Microsoft.EntityFrameworkCore;
using LMS.Constants;
using LMS.CoreApplicationServices.QuizModule.Abstracts;
using LMS.CoreApplicationServices.ResultModule.Implements;

namespace LMS.CoreApplicationServices.QuizModule.Implements;
public sealed class QuizService : IQuizService
{
    private readonly LmsDbContext _db;
    private readonly ICourseService _courses;
    private readonly TimeProvider _clock;
    public QuizService(LmsDbContext db, ICourseService courses, TimeProvider? clock = null)
    { _db = db; _courses = courses; _clock = clock ?? TimeProvider.System; }
    private DateTime Now => _clock.GetUtcNow().UtcDateTime;
    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(LearningRules.QuizSubmitGraceSeconds);

    public static QuizSettingsDto Settings(Quiz x) => new(AsUtc(x.OpenAt), AsUtc(x.CloseAt), x.TimeLimitMinutes, x.MaxAttempts, x.GradingMethod,
        x.PassGrade, x.ShuffleQuestions, x.ShuffleOptions, x.ReviewShowDetails, x.ReviewShowAnswers);
    private static QuizDto Map(Quiz x) => new(x.Id, x.CourseId, x.Title, x.Status, x.PublishedAt, x.Description, x.QuizQuestions.Count, x.Revision, Settings(x), x.TopicId);
    /// <summary>SQLite trả DateTime Kind=Unspecified; mọi mốc thời gian được lưu theo UTC.</summary>
    public static DateTime? AsUtc(DateTime? value) => value is null ? null
        : value.Value.Kind == DateTimeKind.Local ? value.Value.ToUniversalTime() : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
    private static void ValidateDetails(string title, string? description)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 150 || (description?.Length ?? 0) > 2000)
            throw new AppException(400, "Tên Quiz cần từ 1 đến 150 ký tự; mô tả tối đa 2000 ký tự");
    }
    private static void ApplySettings(Quiz quiz, QuizSettingsDto? s)
    {
        if (s is null) throw new AppException(400, "Thiếu cấu hình Quiz");
        var open = AsUtc(s.OpenAt);
        var close = AsUtc(s.CloseAt);
        if (open is not null && close is not null && close <= open)
            throw new AppException(400, "Giờ đóng phải sau giờ mở");
        if (s.TimeLimitMinutes is int limit && (limit < 1 || limit > LearningRules.MaxQuizTimeLimitMinutes))
            throw new AppException(400, $"Giới hạn thời gian từ 1 đến {LearningRules.MaxQuizTimeLimitMinutes} phút");
        if (s.MaxAttempts < 1 || s.MaxAttempts > LearningRules.MaxQuizAttempts)
            throw new AppException(400, $"Số lượt làm từ 1 đến {LearningRules.MaxQuizAttempts}");
        if (!GradingMethod.IsValid(s.GradingMethod))
            throw new AppException(400, "Cách tính điểm chỉ nhận Highest hoặc Last");
        if (s.PassGrade is decimal pass && (pass < 0 || pass > LearningRules.MaxScore))
            throw new AppException(400, "Điểm đạt từ 0 đến 10");
        quiz.OpenAt = open;
        quiz.CloseAt = close;
        quiz.TimeLimitMinutes = s.TimeLimitMinutes;
        quiz.MaxAttempts = s.MaxAttempts;
        quiz.GradingMethod = s.GradingMethod;
        quiz.PassGrade = s.PassGrade is decimal p ? Math.Round(p, 2, MidpointRounding.AwayFromZero) : null;
        quiz.ShuffleQuestions = s.ShuffleQuestions;
        quiz.ShuffleOptions = s.ShuffleOptions;
        quiz.ReviewShowDetails = s.ReviewShowDetails;
        quiz.ReviewShowAnswers = s.ReviewShowAnswers;
    }
    private async Task<List<int>> ValidateQuestionIdsAsync(int courseId, List<int>? questionIds, bool requireAny, CancellationToken ct)
    {
        if (questionIds is null || questionIds.Count > 200 || (requireAny && questionIds.Count == 0) ||
            questionIds.Any(id => id <= 0) || questionIds.Distinct().Count() != questionIds.Count)
            throw new AppException(400, "Chọn tối đa 200 câu hỏi không trùng; Quiz phát hành cần ít nhất 1 câu");
        if (questionIds.Count == 0) return questionIds;
        var questions = await _db.Questions.AsNoTracking().Include(q => q.Options).Where(q => questionIds.Contains(q.Id)).ToListAsync(ct);
        if (questions.Count != questionIds.Count || questions.Any(q => q.CourseId != courseId || q.Status != QuestionStatus.Approved))
            throw new AppException(400, "Chỉ chọn câu hỏi Approved thuộc cùng Course");
        foreach (var q in questions)
            QuestionService.ValidateOptions(q.Content, q.Explanation, q.Options.Select(o => new OptionInput(o.Content, o.IsCorrect)).ToList(), q.Type);
        return questionIds;
    }
    public async Task<List<QuizDto>> ListAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        await _courses.RequireMemberAsync(courseId, userId, role, ct);
        var query = _db.Quizzes.AsNoTracking().Include(q => q.QuizQuestions).Where(x => x.CourseId == courseId);
        // Sinh viên thấy cả Quiz đã đóng để xem lại kết quả, nhưng không làm bài mới được.
        if (role == Roles.Student)
        {
            // Quiz thuộc chủ đề ẩn hoặc đang khóa không hiện, giống học liệu và bài tập (FR31).
            var locked = (await TopicAccess.LockedQuizzesForStudentAsync(_db, courseId, userId, Now, ct)).Keys.ToList();
            query = query.Where(x => (x.Status == QuizStatus.Published || x.Status == QuizStatus.Closed) && !locked.Contains(x.Id));
        }
        var quizzes = await query.OrderByDescending(x => x.Id).ToListAsync(ct);
        return quizzes.Select(Map).ToList();
    }
    public async Task<QuizAuthoringDto> AuthoringAsync(int quizId, int lecturerId, CancellationToken ct)
    {
        var quiz = await _db.Quizzes.AsNoTracking().Include(q => q.QuizQuestions).ThenInclude(qq => qq.Question).ThenInclude(q => q.Options)
            .SingleOrDefaultAsync(q => q.Id == quizId, ct) ?? throw new AppException(404, "Không thấy Quiz");
        await _courses.RequireOwnerAsync(quiz.CourseId, lecturerId, ct);
        var selected = quiz.QuizQuestions.OrderBy(q => q.QuestionId).ToList();
        return new(quiz.Id, quiz.CourseId, quiz.Title, quiz.Description, quiz.Status, quiz.PublishedAt,
            selected.Select(q => q.QuestionId).ToList(), selected.Select(q => QuestionService.Map(q.Question)).ToList(), quiz.Revision, Settings(quiz));
    }
    public async Task<QuizDto> CreateAsync(int lecturerId, QuizCreateRequest request, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(request.CourseId, lecturerId, ct);
        ValidateDetails(request.Title, request.Description);
        var ids = await ValidateQuestionIdsAsync(request.CourseId, request.QuestionIds ?? new(), false, ct);
        if (request.TopicId is int topicId && !await _db.Topics.AnyAsync(t => t.Id == topicId && t.CourseId == request.CourseId, ct))
            throw new AppException(400, "Chủ đề không thuộc khóa học");
        var quiz = new Quiz { CourseId = request.CourseId, Title = request.Title.Trim(), Description = request.Description?.Trim() ?? "", TopicId = request.TopicId,
            QuizQuestions = ids.Select(id => new QuizQuestion { QuestionId = id }).ToList() };
        _db.Quizzes.Add(quiz);
        await _db.SaveChangesAsync(ct);
        return Map(quiz);
    }
    public async Task<QuizDto> UpdateAsync(int quizId, int lecturerId, QuizUpdateRequest request, CancellationToken ct)
    {
        var quiz = await _db.Quizzes.Include(q => q.QuizQuestions).SingleOrDefaultAsync(q => q.Id == quizId, ct)
            ?? throw new AppException(404, "Không thấy Quiz");
        await _courses.RequireOwnerAsync(quiz.CourseId, lecturerId, ct);
        if (quiz.Status != QuizStatus.Draft) throw new AppException(409, "Chỉ sửa Quiz Draft");
        RequireRevision(quiz, request.ExpectedRevision);
        ValidateDetails(request.Title, request.Description);
        var ids = await ValidateQuestionIdsAsync(quiz.CourseId, request.QuestionIds ?? quiz.QuizQuestions.Select(q => q.QuestionId).ToList(), false, ct);
        quiz.Title = request.Title.Trim();
        quiz.Description = request.Description?.Trim() ?? "";
        ReplaceQuestions(quiz, ids);
        quiz.Revision++;
        // A selection-only edit otherwise emits no parent UPDATE and skips its concurrency token.
        _db.Entry(quiz).Property(x => x.Status).IsModified = true;
        await _db.SaveChangesAsync(ct);
        return Map(quiz);
    }
    /// <summary>Giống Moodle, giảng viên được đổi thời gian, số lượt và tùy chọn xem lại cả khi Quiz đã phát hành;
    /// không đổi được câu hỏi. Lượt đang làm giữ nguyên hạn nộp đã tính lúc bắt đầu.</summary>
    public async Task<QuizDto> UpdateSettingsAsync(int quizId, int lecturerId, QuizSettingsRequest request, CancellationToken ct)
    {
        var quiz = await _db.Quizzes.Include(q => q.QuizQuestions).SingleOrDefaultAsync(q => q.Id == quizId, ct)
            ?? throw new AppException(404, "Không thấy Quiz");
        await _courses.RequireOwnerAsync(quiz.CourseId, lecturerId, ct);
        if (quiz.Status == QuizStatus.Closed) throw new AppException(409, "Quiz đã đóng, không đổi cấu hình");
        RequireRevision(quiz, request.ExpectedRevision);
        if (quiz.Status == QuizStatus.Published && request.Settings is not null)
        {
            var used = await _db.QuizAttempts.Where(a => a.QuizId == quiz.Id && a.Status == AttemptStatus.Submitted)
                .GroupBy(a => a.StudentId).Select(g => g.Count()).ToListAsync(ct);
            if (used.Count > 0 && request.Settings.MaxAttempts < used.Max())
                throw new AppException(409, "Đã có sinh viên làm nhiều lượt hơn số lượt mới; hãy chọn số lượt lớn hơn");
        }
        ApplySettings(quiz, request.Settings);
        quiz.Revision++;
        _db.Entry(quiz).Property(x => x.Status).IsModified = true;
        await _db.SaveChangesAsync(ct);
        return Map(quiz);
    }
    private static void RequireRevision(Quiz quiz, int? expectedRevision)
    {
        // Client gửi Revision đã tải về; khác giá trị hiện tại nghĩa là tab/cửa sổ khác đã lưu sau đó.
        if (expectedRevision is int expected && expected != quiz.Revision)
            throw new AppException(409, "Quiz vừa được thay đổi ở cửa sổ khác; hãy tải lại trước khi lưu");
    }
    public async Task<QuizDto> CloseAsync(int quizId, int lecturerId, CancellationToken ct)
    {
        var quiz = await _db.Quizzes.Include(q => q.QuizQuestions).SingleOrDefaultAsync(q => q.Id == quizId, ct)
            ?? throw new AppException(404, "Không thấy Quiz");
        await _courses.RequireOwnerAsync(quiz.CourseId, lecturerId, ct);
        if (quiz.Status != QuizStatus.Published) throw new AppException(409, "Chỉ đóng được Quiz đang phát hành");
        // Đóng chỉ chặn bài nộp mới; điểm, câu trả lời và thống kê đã có vẫn giữ nguyên.
        quiz.Status = QuizStatus.Closed;
        quiz.Revision++;
        await _db.SaveChangesAsync(ct);
        return Map(quiz);
    }
    private void ReplaceQuestions(Quiz quiz, List<int> ids)
    {
        _db.QuizQuestions.RemoveRange(quiz.QuizQuestions.Where(q => !ids.Contains(q.QuestionId)));
        var existingIds = quiz.QuizQuestions.Select(q => q.QuestionId).ToHashSet();
        foreach (var id in ids.Where(id => !existingIds.Contains(id)))
            quiz.QuizQuestions.Add(new QuizQuestion { QuizId = quiz.Id, QuestionId = id });
    }
    public async Task<QuizDto> PublishAsync(int quizId, int lecturerId, QuizPublishRequest request, CancellationToken ct)
    {
        var quiz = await _db.Quizzes.Include(q => q.QuizQuestions).SingleOrDefaultAsync(q => q.Id == quizId, ct)
            ?? throw new AppException(404, "Không thấy Quiz");
        await _courses.RequireOwnerAsync(quiz.CourseId, lecturerId, ct);
        if (quiz.Status != QuizStatus.Draft) throw new AppException(409, "Quiz đã được publish");
        RequireRevision(quiz, request.ExpectedRevision);
        var ids = await ValidateQuestionIdsAsync(quiz.CourseId, request.QuestionIds, true, ct);
        ReplaceQuestions(quiz, ids);
        quiz.Status = QuizStatus.Published;
        quiz.Revision++;
        quiz.PublishedAt = Now;
        await _db.SaveChangesAsync(ct);
        await Notifier.ForCourseStudentsAsync(_db, quiz.CourseId, NotificationType.Quiz, quiz.Id, $"Bài kiểm tra mới: {quiz.Title}", Now, ct, quiz.TopicId);
        await _db.SaveChangesAsync(ct);
        return Map(quiz);
    }
    private async Task<Quiz> PublishedQuizAsync(int quizId, int studentId, CancellationToken ct)
    {
        var quiz = await _db.Quizzes.AsNoTracking().Include(q => q.QuizQuestions).ThenInclude(qq => qq.Question).ThenInclude(q => q.Options)
            .SingleOrDefaultAsync(q => q.Id == quizId, ct);
        if (quiz is null || !QuizStatus.IsReleased(quiz.Status)) throw new AppException(404, "Quiz không khả dụng");
        if (quiz.Status == QuizStatus.Closed) throw new AppException(409, "Quiz đã đóng, không nhận bài làm mới");
        await _courses.RequireMemberAsync(quiz.CourseId, studentId, Roles.Student, ct);
        if (quiz.QuizQuestions.Count == 0) throw new AppException(409, "Quiz chưa có câu hỏi hợp lệ");
        return quiz;
    }
    private void RequireOpenWindow(Quiz quiz, TimeSpan closeGrace)
    {
        var now = Now;
        if (AsUtc(quiz.OpenAt) is DateTime open && now < open)
            throw new AppException(409, $"Quiz chưa mở; mở lúc {VietnamTime.Format(open)}");
        if (AsUtc(quiz.CloseAt) is DateTime close && now > close + closeGrace)
            throw new AppException(409, "Đã quá giờ đóng Quiz");
    }
    /// <summary>Chặn lượt làm mới khi chủ đề chứa Quiz bị khóa. Lượt đang làm dở vẫn được làm tiếp và nộp;
    /// grace giữ quyền nộp cho sinh viên đang làm đúng lúc chủ đề đóng.</summary>
    private async Task RequireTopicOpenAsync(Quiz quiz, int studentId, TimeSpan grace, CancellationToken ct)
    {
        if (quiz.TopicId is null) return;
        if (!(await TopicAccess.LockedQuizzesForStudentAsync(_db, quiz.CourseId, studentId, Now, ct)).TryGetValue(quiz.Id, out var reason)) return;
        if (grace > TimeSpan.Zero && reason != TopicAccess.Hidden &&
            !(await TopicAccess.LockedQuizzesForStudentAsync(_db, quiz.CourseId, studentId, Now - grace, ct)).ContainsKey(quiz.Id)) return;
        throw new AppException(403, TopicAccess.Message(reason));
    }
    private static string AttemptsExhaustedMessage(Quiz quiz)
        => quiz.MaxAttempts <= 1 ? "Sinh viên đã nộp Quiz này" : $"Đã dùng hết {quiz.MaxAttempts} lượt làm bài";
    /// <summary>Thứ tự trộn cố định theo (Quiz, sinh viên, lượt) để tải lại trang không làm đổi thứ tự câu.</summary>
    private static List<TakeQuestionDto> BuildQuestions(Quiz quiz, int studentId, int attemptNo)
    {
        var random = new Random(unchecked(quiz.Id * 1_000_003 + studentId * 7_919 + attemptNo * 31));
        var questions = quiz.QuizQuestions.OrderBy(qq => qq.QuestionId).Select(qq => qq.Question).ToList();
        if (quiz.ShuffleQuestions) Shuffle(questions, random);
        return questions.Select(q =>
        {
            var options = q.Options.OrderBy(o => o.Id).Select(o => new TakeOptionDto(o.Id, o.Content)).ToList();
            if (quiz.ShuffleOptions) Shuffle(options, random);
            return new TakeQuestionDto(q.Id, q.Content, options, q.Type);
        }).ToList();
    }
    private static void Shuffle<T>(List<T> items, Random random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
    private async Task<List<QuizAttempt>> AttemptsAsync(int quizId, int studentId, bool tracked, CancellationToken ct)
    {
        var query = _db.QuizAttempts.Where(a => a.QuizId == quizId && a.StudentId == studentId);
        if (!tracked) query = query.AsNoTracking();
        return await query.OrderBy(a => a.AttemptNo).ToListAsync(ct);
    }
    private QuizTakeInfoDto Info(Quiz quiz, int used, QuizAttempt? active) => new(AsUtc(quiz.OpenAt), AsUtc(quiz.CloseAt), quiz.TimeLimitMinutes,
        quiz.MaxAttempts, used, quiz.PassGrade, quiz.TimeLimitMinutes is not null, active?.Id, active?.AttemptNo, AsUtc(active?.DeadlineAt), Now, quiz.GradingMethod);
    private bool Expired(QuizAttempt attempt) => AsUtc(attempt.DeadlineAt) is DateTime deadline && Now > deadline + Grace;

    public async Task<QuizTakeDto> TakeAsync(int quizId, int studentId, CancellationToken ct)
    {
        var quiz = await PublishedQuizAsync(quizId, studentId, ct);
        RequireOpenWindow(quiz, TimeSpan.Zero);
        var attempts = await AttemptsAsync(quizId, studentId, false, ct);
        var used = attempts.Count(a => a.Status == AttemptStatus.Submitted);
        var active = attempts.FirstOrDefault(a => a.Status == AttemptStatus.InProgress && !Expired(a));
        if (active is null) await RequireTopicOpenAsync(quiz, studentId, TimeSpan.Zero, ct);
        var info = Info(quiz, used, active);
        // Quiz có giới hạn thời gian: chỉ trả câu hỏi sau khi sinh viên bấm Bắt đầu (đồng hồ chạy theo giờ máy chủ).
        // IsCorrect and Explanation are intentionally absent from this contract.
        var questions = quiz.TimeLimitMinutes is null ? BuildQuestions(quiz, studentId, used + 1)
            : active is not null ? BuildQuestions(quiz, studentId, active.AttemptNo) : new List<TakeQuestionDto>();
        return new(quiz.Id, quiz.Title, questions, quiz.Description, info);
    }

    public async Task<QuizTakeDto> StartAsync(int quizId, int studentId, CancellationToken ct)
    {
        var quiz = await PublishedQuizAsync(quizId, studentId, ct);
        RequireOpenWindow(quiz, TimeSpan.Zero);
        var attempts = await AttemptsAsync(quizId, studentId, true, ct);
        var active = attempts.FirstOrDefault(a => a.Status == AttemptStatus.InProgress);
        if (active is not null && !Expired(active))
            return new(quiz.Id, quiz.Title, BuildQuestions(quiz, studentId, active.AttemptNo), quiz.Description,
                Info(quiz, attempts.Count(a => a.Status == AttemptStatus.Submitted), active));
        if (active is not null) FinalizeExpired(active);
        await RequireTopicOpenAsync(quiz, studentId, TimeSpan.Zero, ct);
        var used = attempts.Count(a => a.Status == AttemptStatus.Submitted);
        if (used >= quiz.MaxAttempts)
        {
            await _db.SaveChangesAsync(ct);
            throw new AppException(409, AttemptsExhaustedMessage(quiz));
        }
        var now = Now;
        DateTime? deadline = quiz.TimeLimitMinutes is int minutes ? now.AddMinutes(minutes) : null;
        if (AsUtc(quiz.CloseAt) is DateTime close && (deadline is null || close < deadline)) deadline = close;
        var attempt = new QuizAttempt
        {
            QuizId = quizId, StudentId = studentId, Status = AttemptStatus.InProgress, Score = 0,
            AttemptNo = attempts.Count == 0 ? 1 : attempts.Max(a => a.AttemptNo) + 1, StartedAt = now, SubmittedAt = now, DeadlineAt = deadline
        };
        _db.QuizAttempts.Add(attempt);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex) || ex is DbUpdateConcurrencyException)
        {
            _db.Entry(attempt).State = EntityState.Detached;
            throw new AppException(409, "Lượt làm bài vừa được tạo ở cửa sổ khác; hãy tải lại trang");
        }
        return new(quiz.Id, quiz.Title, BuildQuestions(quiz, studentId, attempt.AttemptNo), quiz.Description, Info(quiz, used, attempt));
    }

    /// <summary>Lượt làm quá hạn mà không nộp được chốt 0 điểm, giống Moodle "Attempts must be submitted before time expires".</summary>
    private void FinalizeExpired(QuizAttempt attempt)
    {
        attempt.Status = AttemptStatus.Submitted;
        attempt.Score = 0;
        attempt.SubmittedAt = AsUtc(attempt.DeadlineAt) ?? Now;
    }

    public async Task<SubmitResponse> SubmitAsync(int quizId, int studentId, SubmitRequest request, CancellationToken ct)
    {
        var quiz = await PublishedQuizAsync(quizId, studentId, ct);
        var attempts = await AttemptsAsync(quizId, studentId, true, ct);
        var active = attempts.FirstOrDefault(a => a.Status == AttemptStatus.InProgress);
        if (active is null)
        {
            if (quiz.TimeLimitMinutes is not null) throw new AppException(409, "Quiz có giới hạn thời gian: hãy bấm Bắt đầu làm bài trước");
            RequireOpenWindow(quiz, Grace);
            await RequireTopicOpenAsync(quiz, studentId, Grace, ct);
        }
        else if (Expired(active))
        {
            FinalizeExpired(active);
            await _db.SaveChangesAsync(ct);
            throw new AppException(409, "Đã hết thời gian làm bài; lượt làm được chốt 0 điểm vì nộp quá hạn");
        }
        var used = attempts.Count(a => a.Status == AttemptStatus.Submitted);
        if (used >= quiz.MaxAttempts) throw new AppException(409, AttemptsExhaustedMessage(quiz));
        var questions = quiz.QuizQuestions.ToDictionary(q => q.QuestionId, q => q.Question);
        var answers = request.Answers ?? new List<SubmitItem>();
        // Quiz không giới hạn thời gian giữ quy tắc cũ: trả lời đủ mỗi câu đúng một lần.
        // Quiz có giới hạn thời gian cho phép nộp thiếu khi hết giờ; câu bỏ trống tính sai.
        var partialAllowed = active is not null;
        if (answers.Any(a => a is null) || answers.Select(a => a.QuestionId).Distinct().Count() != answers.Count ||
            answers.Any(a => !questions.ContainsKey(a.QuestionId)) || (!partialAllowed && answers.Count != questions.Count))
            throw new AppException(400, "Phải trả lời mỗi câu hỏi đúng một lần");
        var mapped = new List<StudentAnswer>();
        foreach (var answer in answers)
        {
            var question = questions[answer.QuestionId];
            if (!QuestionService.IsValidStored(question))
                throw new AppException(409, "Quiz có câu hỏi không hợp lệ; liên hệ giảng viên");
            // Câu nhiều đáp án: đúng khi tập phương án chọn trùng khớp tập đáp án đúng (chấm tất cả hoặc không, như mặc định Moodle).
            var selected = question.Type == QuestionType.Multi && answer.SelectedOptionIds is { Count: > 0 } many
                ? many.Distinct().ToList() : new List<int> { answer.SelectedOptionId };
            if (question.Type != QuestionType.Multi && answer.SelectedOptionIds is { Count: > 1 })
                throw new AppException(400, "Câu một đáp án chỉ được chọn một phương án");
            if (selected.Any(id => question.Options.All(o => o.Id != id)))
                throw new AppException(400, "Lựa chọn không thuộc Question");
            var correctIds = question.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToHashSet();
            var isCorrect = correctIds.SetEquals(selected);
            mapped.Add(new StudentAnswer
            {
                QuestionId = question.Id, SelectedOptionId = selected[0], IsCorrect = isCorrect,
                SelectedOptionIds = question.Type == QuestionType.Multi ? string.Join(',', selected.OrderBy(x => x)) : ""
            });
        }
        var correct = mapped.Count(a => a.IsCorrect);
        var total = questions.Count;
        var score = Math.Round((decimal)correct * LearningRules.MaxScore / total, 2, MidpointRounding.AwayFromZero);
        var now = Now;
        var attempt = active ?? new QuizAttempt
        {
            QuizId = quizId, StudentId = studentId, StartedAt = now,
            AttemptNo = attempts.Count == 0 ? 1 : attempts.Max(a => a.AttemptNo) + 1
        };
        attempt.Status = AttemptStatus.Submitted;
        attempt.Score = score;
        attempt.SubmittedAt = now;
        foreach (var item in mapped) attempt.StudentAnswers.Add(item);
        var correctByQuestion = mapped.ToDictionary(a => a.QuestionId, a => a.IsCorrect);
        var weakIds = questions.Values.GroupBy(q => q.TopicId)
            .Where(g => RecommendationPolicy.IsWeak(g.Count(q => correctByQuestion.GetValueOrDefault(q.Id)), g.Count())).Select(g => g.Key).ToList();
        var candidates = await _db.LearningMaterials.AsNoTracking()
            .Where(m => !m.IsDeleted && m.CourseId == quiz.CourseId && weakIds.Contains(m.TopicId)).OrderBy(m => m.Id)
            .Select(m => new { m.Id, m.TopicId }).ToListAsync(ct);
        var recommendations = candidates.GroupBy(m => m.TopicId).SelectMany(g => g.Take(RecommendationPolicy.MaxMaterialsPerTopic))
            .Select(m => new MaterialRecommendation { Attempt = attempt, MaterialId = m.Id, TopicId = m.TopicId }).ToList();
        // EF commits the entire graph in one transaction. The unique (QuizId, StudentId, AttemptNo) index and the
        // Status concurrency token are the final race guards against a double submit.
        if (active is null) _db.QuizAttempts.Add(attempt);
        _db.MaterialRecommendations.AddRange(recommendations);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex) || ex is DbUpdateConcurrencyException)
        {
            foreach (var entity in recommendations.Cast<object>().Concat(mapped).Append(attempt).ToList())
                _db.Entry(entity).State = EntityState.Detached;
            throw new AppException(409, "Sinh viên đã nộp Quiz này");
        }
        return new(attempt.Id, score, correct, total, attempt.AttemptNo, quiz.PassGrade is decimal pass ? score >= pass : null);
    }

    public async Task<QuizStatisticsDto> StatisticsAsync(int quizId, int lecturerId, CancellationToken ct)
    {
        var quiz = await _db.Quizzes.AsNoTracking().Include(q => q.QuizQuestions).ThenInclude(qq => qq.Question).ThenInclude(q => q.Options)
            .Include(q => q.QuizQuestions).ThenInclude(qq => qq.Question).ThenInclude(q => q.Topic)
            .SingleOrDefaultAsync(q => q.Id == quizId, ct) ?? throw new AppException(404, "Không thấy Quiz");
        await _courses.RequireOwnerAsync(quiz.CourseId, lecturerId, ct);
        var attempts = await _db.QuizAttempts.AsNoTracking().Include(a => a.StudentAnswers)
            .Where(a => a.QuizId == quizId && a.Status == AttemptStatus.Submitted).ToListAsync(ct);
        var distribution = new int[10];
        foreach (var a in attempts) distribution[Math.Clamp((int)Math.Floor(a.Score), 0, 9)]++;
        var scores = attempts.Select(a => a.Score).OrderBy(x => x).ToList();
        decimal? median = scores.Count == 0 ? null : scores.Count % 2 == 1 ? scores[scores.Count / 2]
            : Math.Round((scores[scores.Count / 2 - 1] + scores[scores.Count / 2]) / 2, 2);
        // Độ phân biệt: so tỷ lệ đúng của 27% lượt điểm cao nhất với 27% lượt điểm thấp nhất; cần ít nhất 4 lượt.
        var groupSize = attempts.Count >= 4 ? Math.Max(1, (int)Math.Round(attempts.Count * 0.27)) : 0;
        var ranked = attempts.OrderByDescending(a => a.Score).ThenBy(a => a.Id).ToList();
        var top = ranked.Take(groupSize).ToList();
        var bottom = ranked.Skip(ranked.Count - groupSize).ToList();
        static bool Correct(QuizAttempt a, int questionId) => a.StudentAnswers.Any(x => x.QuestionId == questionId && x.IsCorrect);
        static IEnumerable<int> Chosen(StudentAnswer x) => x.SelectedOptionIds.Length > 0
            ? x.SelectedOptionIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse) : new[] { x.SelectedOptionId };
        var questions = quiz.QuizQuestions.OrderBy(qq => qq.QuestionId).Select(qq => qq.Question).Select(q =>
        {
            var answers = attempts.SelectMany(a => a.StudentAnswers.Where(x => x.QuestionId == q.Id)).ToList();
            var correct = answers.Count(x => x.IsCorrect);
            double? discrimination = groupSize == 0 ? null
                : Math.Round((top.Count(a => Correct(a, q.Id)) - bottom.Count(a => Correct(a, q.Id))) / (double)groupSize, 2);
            var chosen = answers.SelectMany(Chosen).GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
            return new QuestionStatDto(q.Id, q.Content, q.Type, q.Topic?.Name ?? "", attempts.Count, answers.Count, correct,
                attempts.Count == 0 ? 0 : Math.Round(100.0 * correct / attempts.Count, 1), discrimination,
                q.Options.OrderBy(o => o.Id).Select(o => new OptionStatDto(o.Id, o.Content, o.IsCorrect, chosen.GetValueOrDefault(o.Id))).ToList());
        }).ToList();
        return new(quiz.Id, quiz.Title, attempts.Count, attempts.Select(a => a.StudentId).Distinct().Count(),
            scores.Count == 0 ? null : Math.Round(scores.Average(), 2), median, distribution.ToList(), questions);
    }
}
