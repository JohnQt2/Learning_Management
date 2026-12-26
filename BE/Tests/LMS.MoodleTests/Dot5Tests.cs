// Kiểm thử đợt 5: chủ đề và giới hạn truy cập, thông báo trong hệ thống, diễn đàn, câu hỏi nhiều loại và danh mục,
// thống kê từng câu, tài khoản do admin cấp, ghi danh theo danh sách, AI (Mock), sao chép khóa học, hiệu năng sổ điểm.
using System.Diagnostics;
using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Adapters;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.AdminModule.Dtos;
using LMS.CoreApplicationServices.AdminModule.Implements;
using LMS.CoreApplicationServices.AiAssistModule.Dtos;
using LMS.CoreApplicationServices.AiAssistModule.Implements;
using LMS.CoreApplicationServices.AIModule.Dtos;
using LMS.CoreApplicationServices.AIModule.Implements;
using LMS.CoreApplicationServices.AnnouncementModule.Dtos;
using LMS.CoreApplicationServices.AnnouncementModule.Implements;
using LMS.CoreApplicationServices.AssignmentModule.Dtos;
using LMS.CoreApplicationServices.AssignmentModule.Implements;
using LMS.CoreApplicationServices.AuthenticationModule.Dtos;
using LMS.CoreApplicationServices.AuthenticationModule.Implements;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseCopyModule.Implements;
using LMS.CoreApplicationServices.CourseModule.Dtos;
using LMS.CoreApplicationServices.CourseModule.Implements;
using LMS.CoreApplicationServices.ForumModule.Dtos;
using LMS.CoreApplicationServices.ForumModule.Implements;
using LMS.CoreApplicationServices.GradebookModule.Implements;
using LMS.CoreApplicationServices.MaterialModule.Implements;
using LMS.CoreApplicationServices.NotificationModule.Dtos;
using LMS.CoreApplicationServices.NotificationModule.Implements;
using LMS.CoreApplicationServices.QuestionModule.Dtos;
using LMS.CoreApplicationServices.QuestionModule.Implements;
using LMS.CoreApplicationServices.QuizModule.Dtos;
using LMS.CoreApplicationServices.QuizModule.Implements;
using LMS.CoreApplicationServices.ResultModule.Implements;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

static class Dot5Tests
{
    public static async Task<int> RunAsync()
    {
        var passed = 0;
        void Check(bool condition, string label)
        {
            if (!condition) throw new Exception("FAIL: " + label);
            passed++;
            Console.WriteLine("PASS: " + label);
        }
        async Task Reject(Func<Task> action, int status, string label)
        {
            try { await action(); throw new Exception("FAIL: " + label + " was accepted"); }
            catch (AppException e) when (e.StatusCode == status) { passed++; Console.WriteLine("PASS: " + label); }
        }
        List<OptionInput> Four(string p) => [new(p + " A", true), new(p + " B", false), new(p + " C", false), new(p + " D", false)];

        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<LmsDbContext>().UseSqlite(connection).Options;
        await using var db = new LmsDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var password = "Dot5!" + Guid.NewGuid().ToString("N");
        await DemoSeeder.SeedAsync(db, password);
        var auth = new AuthService(db, new PasswordHasher<User>());
        var lecturer = await auth.LoginAsync(new LoginRequest("lecturer", password), default);
        var student = await auth.LoginAsync(new LoginRequest("student", password), default);
        var admin = await auth.LoginAsync(new LoginRequest("admin", password), default);
        var storageDir = Path.Combine(Path.GetTempPath(), "lms-dot5-" + Guid.NewGuid().ToString("N"));
        try
        {
            // ---------- Tài khoản do admin cấp + ghi danh theo danh sách
            var adminService = new AdminService(db, new PasswordHasher<User>());
            var created = await adminService.CreateUserAsync(new CreateUserRequest("sv001", "Nguyễn Văn A", Roles.Student, null, "sv001@huce.edu.vn"), default);
            Check(created.User.Role == Roles.Student && created.TemporaryPassword?.Length == 12, "Admin tạo tài khoản sinh viên, sinh mật khẩu tạm");
            var login = await auth.LoginAsync(new LoginRequest("sv001", created.TemporaryPassword!), default);
            Check(login.Id == created.User.Id, "Sinh viên đăng nhập bằng mật khẩu tạm");
            await Reject(() => adminService.CreateUserAsync(new CreateUserRequest("x", "A", Roles.Student), default), 400, "Username quá ngắn bị từ chối");
            await Reject(() => adminService.CreateUserAsync(new CreateUserRequest("adminx", "Admin X", Roles.Admin), default), 400, "Không tạo tài khoản Admin qua API");
            var rows = await adminService.ImportUsersAsync(new ImportUsersRequest([
                new("sv002", "Trần Thị B", Roles.Student, null, "sv002@huce.edu.vn"),
                new("sv001", "Trùng", Roles.Student),
                new("gv002", "Lê Văn C", Roles.Lecturer, "Matkhau@2026"),
                new("??", "Sai", Roles.Student)]), default);
            Check(rows.Count == 4 && rows[0].Status == "Created" && rows[0].TemporaryPassword is not null && rows[1].Status == "Exists" &&
                  rows[2].Status == "Created" && rows[2].TemporaryPassword is null && rows[3].Status == "Invalid", "Nhập danh sách tài khoản: tạo, trùng, sai");

            var courses = new CourseService(db);
            var course = await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("DOT5", "Đợt 5", null), default);
            var bulk = await courses.BulkEnrollAsync(course.Id, lecturer.Id, new BulkEnrollRequest(["student", "sv002@huce.edu.vn", "gv002", "khongco"]), default);
            Check(bulk[0].Status == "Enrolled" && bulk[1].Status == "Enrolled" && bulk[2].Status == "NotStudent" && bulk[3].Status == "NotFound",
                "Ghi danh theo danh sách username/email");
            var again = await courses.BulkEnrollAsync(course.Id, lecturer.Id, new BulkEnrollRequest(["student"]), default);
            Check(again[0].Status == "AlreadyEnrolled", "Ghi danh lại báo đã ghi danh");

            // ---------- Chủ đề: thứ tự, tóm tắt, ẩn, giới hạn truy cập
            var t1 = await courses.CreateTopicAsync(course.Id, lecturer.Id, new TopicRequest("Chương 1"), default);
            var t2 = await courses.CreateTopicAsync(course.Id, lecturer.Id, new TopicRequest("Chương 2"), default);
            var t3 = await courses.CreateTopicAsync(course.Id, lecturer.Id, new TopicRequest("Chương 3"), default);
            Check(t1.SortOrder == 1 && t3.SortOrder == 3, "Chủ đề mới nhận thứ tự tăng dần");
            var ordered = await courses.ReorderTopicsAsync(course.Id, lecturer.Id, new TopicOrderRequest([t3.Id, t1.Id, t2.Id]), default);
            Check(ordered[0].Id == t3.Id && ordered[2].Id == t2.Id, "Sắp xếp lại thứ tự chủ đề");
            await Reject(() => courses.ReorderTopicsAsync(course.Id, lecturer.Id, new TopicOrderRequest([t1.Id]), default), 400, "Thứ tự thiếu chủ đề bị từ chối");
            await courses.UpdateTopicSettingsAsync(course.Id, t3.Id, lecturer.Id, new TopicSettingsRequest("Đang soạn", true, null, null, null, null), default);
            await courses.UpdateTopicSettingsAsync(course.Id, t2.Id, lecturer.Id, new TopicSettingsRequest("Mở sau", false, DateTime.UtcNow.AddDays(1), null, null, null), default);
            var studentTopics = await courses.ListTopicsAsync(course.Id, student.Id, Roles.Student, default);
            Check(studentTopics.Count == 2 && studentTopics.All(t => t.Id != t3.Id) && studentTopics.Single(t => t.Id == t2.Id).Locked,
                "Sinh viên không thấy chủ đề ẩn; chủ đề chưa mở bị khóa");
            Check((await courses.ListTopicsAsync(course.Id, lecturer.Id, Roles.Lecturer, default)).Count == 3, "Giảng viên thấy mọi chủ đề");

            var storage = new LocalFileStorage(Path.Combine(storageDir, "materials"));
            var materials = new MaterialService(db, storage, courses);
            var text = "HTML là ngôn ngữ đánh dấu siêu văn bản. CSS dùng để định dạng trang web. JavaScript tạo tương tác cho trang.";
            var m1 = await materials.UploadAsync(course.Id, t1.Id, lecturer.Id, new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text)), "c1.txt", text.Length, default);
            var m2 = await materials.UploadAsync(course.Id, t2.Id, lecturer.Id, new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text)), "c2.txt", text.Length, default);
            var visible = await materials.ListAsync(course.Id, student.Id, Roles.Student, default);
            Check(visible.Count == 1 && visible[0].Id == m1.Id, "Học liệu của chủ đề bị khóa không hiện với sinh viên");
            await Reject(() => materials.DownloadAsync(m2.Id, student.Id, Roles.Student, default), 403, "Không tải được học liệu chủ đề chưa mở");

            // ---------- Câu hỏi nhiều loại, danh mục, nhân bản
            var questions = new QuestionService(db, courses);
            var cat = await questions.CreateCategoryAsync(course.Id, lecturer.Id, new CategoryRequest("Cơ bản"), default);
            await Reject(() => questions.CreateCategoryAsync(course.Id, lecturer.Id, new CategoryRequest("Cơ bản"), default), 409, "Danh mục trùng tên bị từ chối");
            var single = await questions.CreateAsync(lecturer.Id, new QuestionCreateRequest(course.Id, t1.Id, "HTML là gì?", "Giải thích", Four("S"), null, null, cat.Id), default);
            var multi = await questions.CreateAsync(lecturer.Id, new QuestionCreateRequest(course.Id, t1.Id, "Chọn ngôn ngữ chạy trên trình duyệt", "JS và WASM",
                [new("JavaScript", true), new("WebAssembly", true), new("COBOL", false), new("Fortran", false)], null, QuestionType.Multi), default);
            var tf = await questions.CreateAsync(lecturer.Id, new QuestionCreateRequest(course.Id, t1.Id, "CSS dùng để định dạng trang", "Đúng",
                [new("Đúng", true), new("Sai", false)], null, QuestionType.TrueFalse), default);
            await Reject(() => questions.CreateAsync(lecturer.Id, new QuestionCreateRequest(course.Id, t1.Id, "Sai loại", null,
                [new("A", true), new("B", false), new("C", false), new("D", false)], null, QuestionType.Multi), default), 400, "Câu nhiều đáp án cần ít nhất 2 đáp án đúng");
            await Reject(() => questions.CreateAsync(lecturer.Id, new QuestionCreateRequest(course.Id, t1.Id, "Sai TF", null, Four("T"), null, QuestionType.TrueFalse), default),
                400, "Câu Đúng/Sai cần đúng 2 phương án");
            Check(single.CategoryId == cat.Id && multi.Type == QuestionType.Multi && tf.Type == QuestionType.TrueFalse, "Tạo câu một đáp án, nhiều đáp án, Đúng/Sai");
            var copy = await questions.DuplicateAsync(single.Id, lecturer.Id, default);
            Check(copy.Status == QuestionStatus.Draft && copy.CategoryId == cat.Id && copy.Id != single.Id, "Nhân bản câu hỏi thành Draft");
            foreach (var id in new[] { single.Id, multi.Id, tf.Id }) await questions.ApproveAsync(id, lecturer.Id, default);
            var cats = await questions.CategoriesAsync(course.Id, lecturer.Id, default);
            Check(cats.Single().QuestionCount == 2, "Đếm câu hỏi theo danh mục");

            // ---------- Quiz chấm theo loại câu + thống kê
            var quizzes = new QuizService(db, courses);
            var ids = new List<int> { single.Id, multi.Id, tf.Id };
            var quiz = await quizzes.CreateAsync(lecturer.Id, new QuizCreateRequest(course.Id, "Quiz đợt 5", null, ids), default);
            quiz = await quizzes.UpdateSettingsAsync(quiz.Id, lecturer.Id, new QuizSettingsRequest(new QuizSettingsDto(MaxAttempts: 3)), default);
            quiz = await quizzes.PublishAsync(quiz.Id, lecturer.Id, new QuizPublishRequest(ids, quiz.Revision), default);
            var opts = await db.AnswerOptions.Where(o => ids.Contains(o.QuestionId)).ToListAsync();
            int Opt(int q, bool ok) => opts.First(o => o.QuestionId == q && o.IsCorrect == ok).Id;
            var multiCorrect = opts.Where(o => o.QuestionId == multi.Id && o.IsCorrect).Select(o => o.Id).ToList();
            var take = await quizzes.TakeAsync(quiz.Id, student.Id, default);
            Check(take.Questions.Single(q => q.Id == multi.Id).Type == QuestionType.Multi, "Đề trả loại câu cho giao diện");
            var full = await quizzes.SubmitAsync(quiz.Id, student.Id, new SubmitRequest([
                new(single.Id, Opt(single.Id, true)), new(multi.Id, multiCorrect[0], multiCorrect), new(tf.Id, Opt(tf.Id, true))]), default);
            Check(full.Score == 10, "Chọn đủ các đáp án đúng của câu nhiều đáp án được điểm");
            var half = await quizzes.SubmitAsync(quiz.Id, student.Id, new SubmitRequest([
                new(single.Id, Opt(single.Id, true)), new(multi.Id, multiCorrect[0], [multiCorrect[0]]), new(tf.Id, Opt(tf.Id, false))]), default);
            Check(half.Score == 3.33m, "Chọn thiếu đáp án câu nhiều đáp án tính sai (3,33 điểm)");
            await Reject(() => quizzes.SubmitAsync(quiz.Id, student.Id, new SubmitRequest([
                new(single.Id, Opt(single.Id, true), [Opt(single.Id, true), Opt(single.Id, false)]), new(multi.Id, multiCorrect[0]), new(tf.Id, Opt(tf.Id, true))]), default),
                400, "Câu một đáp án không nhận nhiều lựa chọn");
            var results = new ResultService(db);
            var detail = await results.GetAsync(half.AttemptId, student.Id, Roles.Student, default);
            var multiRow = detail.Answers.Single(a => a.QuestionId == multi.Id);
            Check(multiRow.CorrectOptionContent.Contains("JavaScript") && multiRow.CorrectOptionContent.Contains("WebAssembly") && !multiRow.IsCorrect,
                "Kết quả hiện đủ các đáp án đúng của câu nhiều đáp án");
            var stats = await quizzes.StatisticsAsync(quiz.Id, lecturer.Id, default);
            Check(stats.AttemptCount == 2 && stats.ScoreDistribution.Sum() == 2 && stats.Questions.Single(q => q.QuestionId == single.Id).FacilityPercent == 100 &&
                  stats.Questions.Single(q => q.QuestionId == multi.Id).FacilityPercent == 50, "Thống kê từng câu: tỷ lệ đúng, phân bố điểm");
            await Reject(() => quizzes.StatisticsAsync(quiz.Id, student.Id, default), 403, "Sinh viên không xem thống kê Quiz");

            // Điều kiện mở chủ đề theo điểm Quiz
            await courses.UpdateTopicSettingsAsync(course.Id, t2.Id, lecturer.Id, new TopicSettingsRequest("", false, null, null, quiz.Id, 8), default);
            var unlocked = await courses.ListTopicsAsync(course.Id, student.Id, Roles.Student, default);
            Check(!unlocked.Single(t => t.Id == t2.Id).Locked, "Đạt điểm Quiz yêu cầu thì chủ đề mở");
            var other = await auth.LoginAsync(new LoginRequest("sv002", rows[0].TemporaryPassword!), default);
            Check((await courses.ListTopicsAsync(course.Id, other.Id, Roles.Student, default)).Single(t => t.Id == t2.Id).LockReason?.Contains("Cần đạt") == true,
                "Chưa làm Quiz yêu cầu thì chủ đề vẫn khóa");

            // ---------- Thông báo trong hệ thống + diễn đàn
            var announcements = new AnnouncementService(db, courses);
            await announcements.CreateAsync(course.Id, lecturer.Id, new AnnouncementRequest("Nghỉ học", "Tuần sau nghỉ"), default);
            var notifications = new NotificationService(db);
            var mine = await notifications.MineAsync(student.Id, false, default);
            Check(mine.UnreadCount >= 2 && mine.Items.Any(n => n.Type == NotificationType.Announcement) && mine.Items.Any(n => n.Type == NotificationType.Quiz),
                "Sinh viên nhận thông báo khi có thông báo và Quiz mới");
            var marked = await notifications.MarkReadAsync(student.Id, new MarkReadRequest(null), default);
            Check(marked == mine.UnreadCount && (await notifications.MineAsync(student.Id, true, default)).UnreadCount == 0, "Đánh dấu đã đọc tất cả");
            var forum = new ForumService(db, courses);
            var thread = await forum.CreateThreadAsync(course.Id, student.Id, Roles.Student, new ThreadCreateRequest("Hỏi bài", "Em hỏi về CSS"), default);
            var reply = await forum.ReplyAsync(thread.Thread.Id, lecturer.Id, Roles.Lecturer, new PostCreateRequest("Thầy trả lời"), default);
            Check(thread.Posts.Count == 1 && reply.AuthorRole == Roles.Lecturer, "Tạo chủ đề thảo luận và trả lời");
            Check((await notifications.MineAsync(student.Id, true, default)).Items.Any(n => n.Type == NotificationType.ForumReply), "Người hỏi nhận thông báo có trả lời");
            await Reject(() => forum.HidePostAsync(reply.Id, student.Id, new HideRequest(true), default), 403, "Sinh viên không ẩn được bài viết");
            await forum.HidePostAsync(thread.Posts[0].Id, lecturer.Id, new HideRequest(true), default);
            var seen = await forum.GetAsync(thread.Thread.Id, other.Id, Roles.Student, default);
            Check(seen.Posts[0].IsHidden && seen.Posts[0].Body == "", "Bài viết bị ẩn không lộ nội dung với sinh viên");
            await forum.HideThreadAsync(thread.Thread.Id, lecturer.Id, new HideRequest(true), default);
            Check((await forum.ListAsync(course.Id, other.Id, Roles.Student, default)).Count == 0, "Chủ đề bị ẩn không hiện với sinh viên");

            // ---------- AI (adapter Mock): bật/tắt theo khóa, giải thích câu sai, tóm tắt, gợi ý nhận xét, sinh câu nhiều loại
            var mock = new MockAiClient();
            var ai = new AiAssistService(db, courses, mock, new SubmissionFileStorage(Path.Combine(storageDir, "sub")));
            var settings = await ai.SettingsAsync(course.Id, student.Id, Roles.Student, default);
            Check(settings.AiConfigured && settings.Features[AiFeature.Questions] && !settings.Features[AiFeature.Explain], "Mặc định chỉ bật AI sinh câu hỏi");
            await Reject(() => ai.ExplainAsync(half.AttemptId, tf.Id, student.Id, default), 403, "AI giải thích bị chặn khi chưa bật");
            await ai.UpdateSettingsAsync(course.Id, lecturer.Id, new CourseAiSettingsRequest(new() { [AiFeature.Explain] = true, [AiFeature.Summary] = true, [AiFeature.Feedback] = true }), default);
            var explain = await ai.ExplainAsync(half.AttemptId, tf.Id, student.Id, default);
            var cached = await ai.ExplainAsync(half.AttemptId, tf.Id, student.Id, default);
            Check(explain.Text.Length > 0 && cached.Cached && cached.Text == explain.Text, "AI giải thích câu sai và lưu lại lần sau");
            await Reject(() => ai.ExplainAsync(half.AttemptId, single.Id, student.Id, default), 409, "Không giải thích câu đã làm đúng");
            await Reject(() => ai.ExplainAsync(half.AttemptId, tf.Id, other.Id, default), 403, "Không xem giải thích bài của người khác");
            var summary = await ai.SummarizeAsync(m1.Id, lecturer.Id, default);
            Check(summary.Summary.Length > 0 && (await ai.GetSummaryAsync(m1.Id, student.Id, Roles.Student, default)).Summary == summary.Summary, "AI tóm tắt học liệu, sinh viên xem được");
            var assignments = new AssignmentService(db, courses, new SubmissionFileStorage(Path.Combine(storageDir, "sub")));
            var hw = await assignments.CreateAsync(lecturer.Id, new AssignmentRequest(course.Id, t1.Id, "Bài viết", "Viết đoạn văn", null, DateTime.UtcNow.AddDays(2), null, false, true), default);
            var sub = await assignments.SubmitAsync(hw.Id, student.Id, "Bài viết của em về HTML và CSS.", [], default);
            var draft = await ai.FeedbackDraftAsync(sub.Id, lecturer.Id, default);
            Check(draft.Text.Length > 0, "AI gợi ý nhận xét nháp cho bài tập");
            Check((await notifications.MineAsync(student.Id, true, default)).Items.Any(n => n.Type == NotificationType.Assignment), "Thông báo khi có bài tập mới");
            var usage = await ai.UsageAsync(30, default);
            Check(usage.Features.Single(f => f.Feature == AiFeature.Explain).Success == 1 && usage.Features.Single(f => f.Feature == AiFeature.Summary).Success == 1,
                "Báo cáo lượt gọi AI theo tính năng");
            var generator = new AiQuestionService(db, mock, courses);
            var generated = await generator.GenerateAsync(new GenerateRequest(m1.Id, 3, "Easy", QuestionType.TrueFalse), lecturer.Id, default);
            Check(generated.Count > 0 && generated.All(q => q.Type == QuestionType.TrueFalse && q.Options.Count == 2), "AI sinh câu Đúng/Sai");
            var generatedMulti = await generator.GenerateAsync(new GenerateRequest(m1.Id, 3, "Easy", QuestionType.Multi), lecturer.Id, default);
            Check(generatedMulti.All(q => q.Options.Count(o => o.IsCorrect) >= 2), "AI sinh câu nhiều đáp án");
            var dupe = await generator.GenerateAsync(new GenerateRequest(m1.Id, 3, "Easy", QuestionType.TrueFalse), lecturer.Id, default);
            Check(dupe.Any(q => q.DuplicateOfId is not null), "Cảnh báo câu AI trùng với ngân hàng");
            await ai.UpdateSettingsAsync(course.Id, lecturer.Id, new CourseAiSettingsRequest(new() { [AiFeature.Questions] = false }), default);
            await Reject(() => generator.GenerateAsync(new GenerateRequest(m1.Id, 3, "Easy"), lecturer.Id, default), 403, "Tắt AI sinh câu hỏi theo khóa");
            var disabled = new AiAssistService(db, courses, new DisabledAiClient());
            await Reject(() => disabled.SummarizeAsync(m1.Id, lecturer.Id, default), 503, "Máy chủ chưa cấu hình AI thì báo 503");

            // ---------- Sao chép khóa học
            var target = await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("DOT5-B", "Đợt 5 lớp B", null), default);
            var copier = new CourseCopyService(db, courses, storage);
            var copied = await copier.CopyAsync(course.Id, lecturer.Id, new CourseCopyRequest(target.Id), default);
            Check(copied.Topics == 3 && copied.Materials == 2 && copied.Quizzes == 1 && copied.Assignments == 1, "Sao chép chủ đề, học liệu, Quiz, bài tập");
            Check(!await db.Enrollments.AnyAsync(e => e.CourseId == target.Id) && await db.Quizzes.AllAsync(q => q.CourseId != target.Id || q.Status == QuizStatus.Draft),
                "Bản sao không có sinh viên; Quiz về Draft");
            var copiedTopic = await db.Topics.SingleAsync(t => t.CourseId == target.Id && t.Name == "Chương 2");
            Check(copiedTopic.RequiredQuizId is int rq && await db.Quizzes.AnyAsync(q => q.Id == rq && q.CourseId == target.Id), "Điều kiện mở chủ đề trỏ sang Quiz bản sao");
            await Reject(() => copier.CopyAsync(course.Id, student.Id, new CourseCopyRequest(target.Id), default), 403, "Sinh viên không sao chép khóa học");

            // ---------- NFR14: sổ điểm và xuất Excel khóa 200 sinh viên
            var big = await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("PERF200", "Hiệu năng", null), default);
            var hasher = new PasswordHasher<User>();
            var users = Enumerable.Range(1, 200).Select(i => new User { Username = $"perf{i:000}", FullName = $"SV {i:000}", Role = Roles.Student, PasswordHash = "x" }).ToList();
            db.Users.AddRange(users);
            await db.SaveChangesAsync();
            db.Enrollments.AddRange(users.Select(u => new Enrollment { CourseId = big.Id, StudentId = u.Id }));
            var perfQuiz = new Quiz { CourseId = big.Id, Title = "Perf", Status = QuizStatus.Published, PublishedAt = DateTime.UtcNow };
            db.Quizzes.Add(perfQuiz);
            await db.SaveChangesAsync();
            db.QuizAttempts.AddRange(users.Select(u => new QuizAttempt { QuizId = perfQuiz.Id, StudentId = u.Id, Score = u.Id % 11, AttemptNo = 1 }));
            await db.SaveChangesAsync();
            var gradebook = new GradebookService(db, courses);
            var timer = Stopwatch.StartNew();
            var book = await gradebook.GetAsync(big.Id, lecturer.Id, Roles.Lecturer, default);
            var loadMs = timer.ElapsedMilliseconds;
            timer.Restart();
            var (xlsx, _) = await gradebook.ExportAsync(big.Id, lecturer.Id, default);
            var exportMs = timer.ElapsedMilliseconds;
            Check(book.Rows.Count == 200 && loadMs < 2000 && xlsx.Length > 1000 && exportMs < 5000,
                $"NFR14: sổ điểm 200 sinh viên {loadMs} ms (< 2000), xuất Excel {exportMs} ms (< 5000)");
        }
        finally
        {
            try { Directory.Delete(storageDir, true); } catch (IOException) { }
        }
        Console.WriteLine($"Dot 5 tests passed: {passed}");
        return passed;
    }
}
