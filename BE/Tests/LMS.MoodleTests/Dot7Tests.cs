// Kiểm thử đợt 7 (rà soát): Quiz và bài tập thuộc chủ đề ẩn/khóa không lộ cho sinh viên, thông báo và lịch theo quyền xem,
// trọng số chia đều đúng 100%, email không trùng, CSV không chạy công thức, thống kê theo ngày Việt Nam.
using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Adapters;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.AdminModule.Dtos;
using LMS.CoreApplicationServices.AdminModule.Implements;
using LMS.CoreApplicationServices.AnnouncementModule.Dtos;
using LMS.CoreApplicationServices.AnnouncementModule.Implements;
using LMS.CoreApplicationServices.AssignmentModule.Dtos;
using LMS.CoreApplicationServices.AssignmentModule.Implements;
using LMS.CoreApplicationServices.AuthenticationModule.Dtos;
using LMS.CoreApplicationServices.AuthenticationModule.Implements;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Dtos;
using LMS.CoreApplicationServices.CourseModule.Implements;
using LMS.CoreApplicationServices.GradebookModule.Implements;
using LMS.CoreApplicationServices.ParticipantModule.Dtos;
using LMS.CoreApplicationServices.ParticipantModule.Implements;
using LMS.CoreApplicationServices.QuestionModule.Dtos;
using LMS.CoreApplicationServices.QuestionModule.Implements;
using LMS.CoreApplicationServices.QuizModule.Dtos;
using LMS.CoreApplicationServices.QuizModule.Implements;
using LMS.CoreApplicationServices.ResultModule.Implements;
using LMS.CoreApplicationServices.SystemReportModule.Implements;
using LMS.CoreApplicationServices.TimelineModule.Implements;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

static class Dot7Tests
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

        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new LmsDbContext(new DbContextOptionsBuilder<LmsDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var password = "Dot7!" + Guid.NewGuid().ToString("N");
        await DemoSeeder.SeedAsync(db, password);
        var hasher = new PasswordHasher<User>();
        var auth = new AuthService(db, hasher);
        var lecturer = await auth.LoginAsync(new LoginRequest("lecturer", password), default);
        var student = await auth.LoginAsync(new LoginRequest("student", password), default);
        var admin = await auth.LoginAsync(new LoginRequest("admin", password), default);
        var clock = new ManualClock(new DateTimeOffset(2026, 12, 29, 3, 0, 0, TimeSpan.Zero));
        DateTime Now() => clock.GetUtcNow().UtcDateTime;
        var storageDir = Path.Combine(Path.GetTempPath(), "lms-dot7-" + Guid.NewGuid().ToString("N"));
        try
        {
            var courses = new CourseService(db);
            var participants = new ParticipantService(db, courses, clock);
            var questions = new QuestionService(db, courses);
            var quizzes = new QuizService(db, courses, clock);
            var assignments = new AssignmentService(db, courses, new SubmissionFileStorage(storageDir), clock);
            var announcements = new AnnouncementService(db, courses, clock);
            var timeline = new TimelineService(db, clock);
            var gradebook = new GradebookService(db, courses);

            var course = await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("DOT7", "Rà soát", null), default);
            await courses.EnrollAsync(student.Id, course.Id, new EnrollmentRequest(course.JoinCode!), default);
            var open = await courses.CreateTopicAsync(course.Id, lecturer.Id, new TopicRequest("Mở"), default);
            var closed = await courses.CreateTopicAsync(course.Id, lecturer.Id, new TopicRequest("Hạn chế"), default);
            Task<TopicDto> Settings(bool hidden = false, DateTime? from = null, DateTime? until = null, int? quizId = null, decimal? score = null)
                => courses.UpdateTopicSettingsAsync(course.Id, closed.Id, lecturer.Id, new TopicSettingsRequest("", hidden, from, until, quizId, score), default);
            Task<int> Notices() => db.Notifications.CountAsync(n => n.UserId == student.Id && n.CourseId == course.Id);

            var q = await questions.CreateAsync(lecturer.Id, new QuestionCreateRequest(course.Id, open.Id, "1 + 1 = ?", null,
                [new("2", true), new("3", false), new("4", false), new("5", false)]), default);
            await questions.ApproveAsync(q.Id, lecturer.Id, default);
            var right = q.Options.Single(o => o.IsCorrect).Id;
            async Task<QuizDto> PublishQuiz(string title, int? topicId, int? minutes = null)
            {
                var draft = await quizzes.CreateAsync(lecturer.Id, new QuizCreateRequest(course.Id, title, null, null, topicId), default);
                await quizzes.UpdateSettingsAsync(draft.Id, lecturer.Id, new QuizSettingsRequest(new QuizSettingsDto(CloseAt: Now().AddDays(5), TimeLimitMinutes: minutes, MaxAttempts: 3)), default);
                return await quizzes.PublishAsync(draft.Id, lecturer.Id, new QuizPublishRequest([q.Id]), default);
            }
            var answer = new SubmitRequest([new SubmitItem(q.Id, right)]);

            // ---------- Thông báo theo quyền xem
            await Settings(hidden: true);
            var before = await Notices();
            var gate = await PublishQuiz("Quiz điều kiện", open.Id);
            Check(await Notices() == before + 1, "Phát hành Quiz trong chủ đề mở có gửi thông báo");
            var inside = await PublishQuiz("Quiz trong chủ đề hạn chế", closed.Id);
            var timed = await PublishQuiz("Quiz có giờ trong chủ đề hạn chế", closed.Id, 10);
            var homework = await assignments.CreateAsync(lecturer.Id, new AssignmentRequest(course.Id, closed.Id, "Bài trong chủ đề hạn chế", null, null,
                Now().AddDays(3), null, false, true), default);
            Check(await Notices() == before + 1, "Quiz, bài tập trong chủ đề ẩn không gửi thông báo cho sinh viên");

            // ---------- Chủ đề ẩn
            async Task<bool> Sees(int quizId) => (await quizzes.ListAsync(course.Id, student.Id, Roles.Student, default)).Any(x => x.Id == quizId);
            async Task<bool> OnTimeline(string kind, int id) => (await timeline.MineAsync(student.Id, Roles.Student, default)).Items.Any(i => i.Kind == kind && i.RefId == id);
            Check(await Sees(gate.Id) && !await Sees(inside.Id), "Sinh viên không thấy Quiz thuộc chủ đề ẩn");
            Check((await quizzes.ListAsync(course.Id, lecturer.Id, Roles.Lecturer, default)).Count == 3, "Giảng viên vẫn thấy đủ Quiz");
            await Reject(() => quizzes.TakeAsync(inside.Id, student.Id, default), 403, "Mở Quiz trong chủ đề ẩn bằng đường dẫn trực tiếp bị chặn");
            await Reject(() => quizzes.StartAsync(timed.Id, student.Id, default), 403, "Bắt đầu Quiz trong chủ đề ẩn bị chặn");
            await Reject(() => quizzes.SubmitAsync(inside.Id, student.Id, answer, default), 403, "Nộp Quiz trong chủ đề ẩn bị chặn");
            await Reject(() => assignments.GetAsync(homework.Id, student.Id, Roles.Student, default), 403, "Xem chi tiết bài tập trong chủ đề ẩn bị chặn");
            Check((await assignments.GetAsync(homework.Id, lecturer.Id, Roles.Lecturer, default)).Id == homework.Id, "Giảng viên vẫn xem được bài tập trong chủ đề ẩn");
            Check(!await OnTimeline("Assignment", homework.Id) && !await OnTimeline("QuizClose", inside.Id) && await OnTimeline("QuizClose", gate.Id),
                "Lịch sắp đến hạn bỏ mục thuộc chủ đề ẩn");
            var results = new ResultService(db);
            Check((await results.DashboardAsync(student.Id, default)).CourseProgress.Single(c => c.CourseId == course.Id).PublishedQuizCount == 1, "Tiến độ không tính Quiz thuộc chủ đề ẩn");

            // ---------- Chủ đề mở theo điểm Quiz
            await Settings(quizId: gate.Id, score: 5);
            Check(!await Sees(inside.Id), "Chưa đạt điểm thì chưa thấy Quiz của chủ đề bị khóa");
            await quizzes.SubmitAsync(gate.Id, student.Id, answer, default);
            Check(await Sees(inside.Id) && await OnTimeline("Assignment", homework.Id), "Đạt điểm thì Quiz và bài tập của chủ đề mở ra");
            Check((await quizzes.TakeAsync(inside.Id, student.Id, default)).Questions.Count == 1, "Làm được Quiz sau khi chủ đề mở");
            await Reject(() => Settings(quizId: inside.Id, score: 5), 400, "Quiz nằm trong chủ đề không làm điều kiện mở chính chủ đề đó");
            await Reject(() => participants.SetQuizTopicAsync(gate.Id, lecturer.Id, new QuizTopicRequest(closed.Id), default), 400, "Không chuyển Quiz điều kiện vào chủ đề mà nó mở khóa");
            // Dữ liệu cũ đã lỡ cấu hình vòng: sinh viên vẫn làm được Quiz điều kiện để tự mở chủ đề.
            await db.Topics.Where(t => t.Id == closed.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.RequiredQuizId, inside.Id).SetProperty(t => t.RequiredScore, 5m));
            db.ChangeTracker.Clear();
            Check(await Sees(inside.Id) && !await Sees(timed.Id), "Cấu hình vòng cũ không khóa chết Quiz điều kiện");

            // ---------- Chủ đề đóng khi đang làm
            await Settings(until: Now().AddMinutes(5));
            await quizzes.StartAsync(timed.Id, student.Id, default);
            clock.Advance(TimeSpan.FromMinutes(6));
            Check((await quizzes.TakeAsync(timed.Id, student.Id, default)).Questions.Count == 1, "Chủ đề đóng giữa chừng: lượt đang làm vẫn mở lại được");
            Check((await quizzes.SubmitAsync(timed.Id, student.Id, answer, default)).Score == 10, "Chủ đề đóng giữa chừng: lượt đang làm vẫn nộp được");
            await Reject(() => quizzes.StartAsync(timed.Id, student.Id, default), 403, "Chủ đề đã đóng: không bắt đầu lượt mới");
            await Settings();

            // ---------- Khóa học ẩn không gửi thông báo
            before = await Notices();
            await db.Courses.Where(c => c.Id == course.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsHidden, true));
            await announcements.CreateAsync(course.Id, lecturer.Id, new AnnouncementRequest("Đang soạn", "Nội dung"), default);
            Check(await Notices() == before, "Thông báo trong khóa học ẩn không gửi cho sinh viên");
            await db.Courses.Where(c => c.Id == course.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsHidden, false));
            db.ChangeTracker.Clear();

            // ---------- Giờ hiển thị
            var later = await quizzes.CreateAsync(lecturer.Id, new QuizCreateRequest(course.Id, "Quiz mở sau"), default);
            await quizzes.UpdateSettingsAsync(later.Id, lecturer.Id, new QuizSettingsRequest(new QuizSettingsDto(OpenAt: new DateTime(2026, 12, 30, 18, 30, 0, DateTimeKind.Utc))), default);
            await quizzes.PublishAsync(later.Id, lecturer.Id, new QuizPublishRequest([q.Id]), default);
            try { await quizzes.TakeAsync(later.Id, student.Id, default); Check(false, "Quiz chưa mở phải bị chặn"); }
            catch (AppException e) { Check(e.StatusCode == 409 && e.Message.Contains("01:30 31/12/2026"), "Giờ mở Quiz báo theo giờ Việt Nam"); }

            // ---------- Trọng số chia đều
            var book = await gradebook.GetAsync(course.Id, lecturer.Id, Roles.Lecturer, default);
            Check(book.Columns.Count == 5 && book.Columns.Sum(c => c.Weight) == 100m, "Trọng số chia đều 5 cột cộng đúng 100%");
            for (var i = 0; i < 2; i++)
                await assignments.CreateAsync(lecturer.Id, new AssignmentRequest(course.Id, null, $"Bài {i}", null, null, Now().AddDays(9), null, false, true), default);
            book = await gradebook.GetAsync(course.Id, lecturer.Id, Roles.Lecturer, default);
            Check(book.Columns.Count == 7 && book.Columns.Sum(c => c.Weight) == 100m && book.Columns[0].Weight == 14.28m && book.Columns[^1].Weight == 14.32m,
                "Trọng số chia đều 7 cột cộng đúng 100%, cột cuối nhận phần lẻ");
            book = await gradebook.SetWeightsAsync(course.Id, lecturer.Id,
                new(book.Columns.Select(c => new LMS.CoreApplicationServices.GradebookModule.Dtos.GradeWeightItem(c.SourceType, c.SourceId, c.Weight)).ToList()), default);
            Check(book.CustomWeights, "Lưu được ngay bộ trọng số mặc định");

            // ---------- Email không trùng
            var admins = new AdminService(db, hasher);
            var first = (await admins.CreateUserAsync(new CreateUserRequest("dot7_a", "Sinh Viên A", Roles.Student, null, "a@huce.edu.vn"), default)).User;
            await Reject(() => admins.CreateUserAsync(new CreateUserRequest("dot7_b", "Sinh Viên B", Roles.Student, null, "A@HUCE.edu.vn"), default), 409, "Tạo tài khoản trùng email bị từ chối (không phân biệt hoa thường)");
            await Reject(() => auth.UpdateProfileAsync(student.Id, new UpdateProfileRequest("Sinh Viên", "a@huce.edu.vn"), default), 409, "Sinh viên không lấy được email của người khác");
            await Reject(() => admins.UpdateUserAsync(student.Id, admin.Id, new UpdateUserRequest("Sinh Viên", "a@huce.edu.vn", Roles.Student), default), 409, "Admin sửa trùng email bị từ chối");
            Check((await auth.UpdateProfileAsync(first.Id, new UpdateProfileRequest("Sinh Viên A1", "a@huce.edu.vn"), default)).FullName == "Sinh Viên A1", "Giữ nguyên email của mình vẫn lưu được");
            var rows = await admins.ImportUsersAsync(new ImportUsersRequest([
                new("dot7_c", "Sinh Viên C", Roles.Student, null, "c@huce.edu.vn"), new("dot7_d", "Sinh Viên D", Roles.Student, null, "c@huce.edu.vn"),
                new("dot7_d", "Sinh Viên D", Roles.Student, null, "d@huce.edu.vn")]), default);
            Check(rows.Select(r => r.Status).SequenceEqual(["Created", "Exists", "Created"]), "Nhập danh sách: dòng trùng email bị bỏ, dòng sau vẫn dùng được username");

            // ---------- CSV
            await auth.UpdateProfileAsync(first.Id, new UpdateProfileRequest("=HYPERLINK(\"http://x\",\"A\")", "a@huce.edu.vn"), default);
            Check((await admins.ExportCsvAsync("dot7_a", null, null, default)).Contains("\"'=HYPERLINK(\"\"http://x\"\",\"\"A\"\")\""), "CSV không để họ tên chạy như công thức Excel");

            // ---------- Thống kê theo ngày Việt Nam
            var reports = new SystemReportService(db, clock); // 10:06 ngày 29/12 giờ Việt Nam
            db.AuditLogs.RemoveRange(db.AuditLogs);
            db.AuditLogs.Add(new AuditLog { At = new DateTime(2026, 12, 28, 23, 0, 0, DateTimeKind.Utc), ActorName = "sv", Action = AuditAction.LoginSuccess });
            db.AuditLogs.Add(new AuditLog { At = new DateTime(2026, 12, 28, 16, 0, 0, DateTimeKind.Utc), ActorName = "sv", Action = AuditAction.LoginSuccess });
            await db.SaveChangesAsync();
            var days = (await reports.OverviewAsync(default)).Logins7d;
            Check(days[^1].Date == "2026-12-29" && days[^1].Success == 1 && days[^2].Success == 1, "Đăng nhập 6 giờ sáng 29/12 tính vào ngày 29/12");
            Check((await reports.AuditAsync(null, null, new DateTime(2026, 12, 29), new DateTime(2026, 12, 29), 1, 50, default)).Total == 1, "Lọc nhật ký theo ngày Việt Nam");
            return passed;
        }
        finally
        {
            if (Directory.Exists(storageDir)) Directory.Delete(storageDir, true);
        }
    }
}
