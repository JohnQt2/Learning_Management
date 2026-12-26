// Kiểm thử đợt 6 (giao diện kiểu HUCE LMS): nhóm chuyên môn/học kỳ, lần truy cập khóa học, danh sách thành viên theo vai trò,
// Quiz gắn vào chủ đề, xóa chủ đề rỗng, sao chép giữ chủ đề của Quiz, khóa mẫu cũ được bổ sung trường mới.
using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.AuthenticationModule.Dtos;
using LMS.CoreApplicationServices.AuthenticationModule.Implements;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseCopyModule.Implements;
using LMS.CoreApplicationServices.CourseModule.Dtos;
using LMS.CoreApplicationServices.CourseModule.Implements;
using LMS.CoreApplicationServices.ParticipantModule.Dtos;
using LMS.CoreApplicationServices.ParticipantModule.Implements;
using LMS.CoreApplicationServices.QuizModule.Dtos;
using LMS.CoreApplicationServices.QuizModule.Implements;
using LMS.CoreApplicationServices.MaterialModule.Implements;
using LMS.Core.Infrastructure.Adapters;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

static class Dot6Tests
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
        var options = new DbContextOptionsBuilder<LmsDbContext>().UseSqlite(connection).Options;
        await using var db = new LmsDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var password = "Dot6!" + Guid.NewGuid().ToString("N");
        await DemoSeeder.SeedAsync(db, password);
        var auth = new AuthService(db, new PasswordHasher<User>());
        var lecturer = await auth.LoginAsync(new LoginRequest("lecturer", password), default);
        var student = await auth.LoginAsync(new LoginRequest("student", password), default);
        var clock = new ManualClock(new DateTimeOffset(2026, 12, 22, 3, 0, 0, TimeSpan.Zero));
        var courses = new CourseService(db);
        var participants = new ParticipantService(db, courses, clock);

        // ---------- Nhóm chuyên môn, học kỳ
        var course = await courses.CreateAsync(lecturer.Id,
            new CourseCreateRequest("DOT6", "Cơ sở dữ liệu nâng cao", null, " Nhóm chuyên môn Công nghệ phần mềm ", "HK1 2026-2027"), default);
        Check(course.Category == "Nhóm chuyên môn Công nghệ phần mềm" && course.Semester == "HK1 2026-2027", "Tạo khóa học có nhóm chuyên môn và học kỳ");
        var updated = await courses.UpdateAsync(lecturer.Id, course.Id, new CourseUpdateRequest("Cơ sở dữ liệu nâng cao", "Mô tả", null, "HK2 2026-2027"), default);
        Check(updated.Category == "Nhóm chuyên môn Công nghệ phần mềm" && updated.Semester == "HK2 2026-2027", "Sửa học kỳ, giữ nguyên nhóm chuyên môn khi không gửi");
        await Reject(() => courses.CreateAsync(lecturer.Id, new CourseCreateRequest("DOT6B", "X", null, null, new string('x', 41)), default), 400, "Học kỳ quá dài bị từ chối");
        Check((await courses.ListAsync(lecturer.Id, Roles.Lecturer, default)).Single(c => c.Id == course.Id).LecturerName.Length > 0, "Danh sách khóa học có tên giảng viên");

        await courses.EnrollAsync(student.Id, course.Id, new EnrollmentRequest(course.JoinCode!), default);

        // ---------- Lần truy cập khóa học
        Check((await courses.ListAsync(student.Id, Roles.Student, default)).Single(c => c.Id == course.Id).LastAccessAt is null, "Chưa vào khóa học thì chưa có lần truy cập");
        await participants.RecordAccessAsync(course.Id, student.Id, Roles.Student, default);
        var first = (await courses.ListAsync(student.Id, Roles.Student, default)).Single(c => c.Id == course.Id).LastAccessAt;
        Check(first == clock.GetUtcNow().UtcDateTime, "Ghi lần truy cập khi sinh viên mở khóa học");
        clock.Advance(TimeSpan.FromSeconds(20));
        await participants.RecordAccessAsync(course.Id, student.Id, Roles.Student, default);
        Check((await courses.GetAsync(course.Id, student.Id, Roles.Student, default)).LastAccessAt == first, "Mở lại trong 1 phút không ghi thêm");
        clock.Advance(TimeSpan.FromHours(2));
        await participants.RecordAccessAsync(course.Id, student.Id, Roles.Student, default);
        Check((await courses.GetAsync(course.Id, student.Id, Roles.Student, default)).LastAccessAt == clock.GetUtcNow().UtcDateTime, "Mở lại sau 2 giờ cập nhật lần truy cập");
        Check(await db.CourseAccesses.CountAsync(a => a.CourseId == course.Id) == 1, "Mỗi người một bản ghi truy cập cho mỗi khóa");
        var outsider = new User { Username = "sv_ngoai", FullName = "Sinh viên ngoài", Role = Roles.Student };
        db.Users.Add(outsider); await db.SaveChangesAsync();
        await Reject(() => participants.RecordAccessAsync(course.Id, outsider.Id, Roles.Student, default), 403, "Người ngoài khóa học không ghi được lần truy cập");

        // ---------- Danh sách thành viên theo vai trò
        var full = await participants.ListAsync(course.Id, lecturer.Id, Roles.Lecturer, default);
        var me = full.Participants.Single(p => p.UserId == student.Id);
        Check(full.FullDetails && full.Participants[0].Role == Roles.Lecturer && full.Participants.Count == 2, "Giảng viên thấy cả giảng viên và sinh viên, giảng viên đứng đầu");
        Check(me.Username == "student" && me.EnrolledAt is not null && me.LastAccessAt == clock.GetUtcNow().UtcDateTime && me.IsLocked == false,
            "Giảng viên thấy tên đăng nhập, ngày ghi danh, lần truy cập gần nhất");
        var limited = await participants.ListAsync(course.Id, student.Id, Roles.Student, default);
        Check(!limited.FullDetails && limited.Participants.All(p => p.Username is null && p.Email is null && p.LastAccessAt is null),
            "Sinh viên chỉ thấy họ tên và vai trò");
        Check(limited.Participants.Single(p => p.UserId == student.Id).IsMe, "Đánh dấu dòng của chính mình");
        await Reject(() => participants.ListAsync(course.Id, outsider.Id, Roles.Student, default), 403, "Người ngoài không xem được danh sách thành viên");

        // ---------- Quiz gắn vào chủ đề, xóa chủ đề rỗng
        var t1 = await courses.CreateTopicAsync(course.Id, lecturer.Id, new TopicRequest("Chương 1"), default);
        var t2 = await courses.CreateTopicAsync(course.Id, lecturer.Id, new TopicRequest("Chương 2"), default);
        var t3 = await courses.CreateTopicAsync(course.Id, lecturer.Id, new TopicRequest("Chương 3"), default);
        var quizzes = new QuizService(db, courses);
        var quiz = await quizzes.CreateAsync(lecturer.Id, new QuizCreateRequest(course.Id, "Quiz chương 1", null, null, t1.Id), default);
        Check(quiz.TopicId == t1.Id, "Tạo Quiz trong chủ đề");
        await participants.SetQuizTopicAsync(quiz.Id, lecturer.Id, new QuizTopicRequest(t2.Id), default);
        Check((await quizzes.ListAsync(course.Id, lecturer.Id, Roles.Lecturer, default)).Single().TopicId == t2.Id, "Chuyển Quiz sang chủ đề khác");
        var other = await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("DOT6C", "Khóa khác", null), default);
        var foreign = await courses.CreateTopicAsync(other.Id, lecturer.Id, new TopicRequest("Ngoài"), default);
        await Reject(() => participants.SetQuizTopicAsync(quiz.Id, lecturer.Id, new QuizTopicRequest(foreign.Id), default), 400, "Không gắn Quiz vào chủ đề của khóa khác");
        await Reject(() => participants.DeleteTopicAsync(course.Id, t2.Id, lecturer.Id, default), 409, "Không xóa chủ đề còn Quiz");
        await participants.DeleteTopicAsync(course.Id, t1.Id, lecturer.Id, default);
        var left = await courses.ListTopicsAsync(course.Id, lecturer.Id, Roles.Lecturer, default);
        Check(left.Count == 2 && left[0].Id == t2.Id && left[0].SortOrder == 1 && left[1].SortOrder == 2, "Xóa chủ đề rỗng, đánh lại thứ tự");
        await Reject(() => participants.DeleteTopicAsync(course.Id, t3.Id, student.Id, default), 403, "Sinh viên không xóa được chủ đề");

        // ---------- Sao chép khóa học giữ chủ đề của Quiz
        var storageDir = Path.Combine(Path.GetTempPath(), "lms-dot6-" + Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new LocalFileStorage(storageDir);
            var copy = new CourseCopyService(db, courses, storage);
            await copy.CopyAsync(course.Id, lecturer.Id, new CourseCopyRequest(other.Id), default);
            var copiedQuiz = await db.Quizzes.SingleAsync(q => q.CourseId == other.Id);
            var copiedTopic = await db.Topics.SingleAsync(t => t.Id == copiedQuiz.TopicId);
            Check(copiedTopic.CourseId == other.Id && copiedTopic.Name == "Chương 2", "Sao chép khóa học giữ Quiz trong đúng chủ đề mới");
        }
        finally
        {
            try { Directory.Delete(storageDir, true); } catch (IOException) { }
        }

        // ---------- Khóa mẫu DEMO-MOODLE: tạo mới đủ trường; bản cũ được bổ sung
        await DemoCourseSeeder.SeedAsync(db, password);
        var demo = await db.Courses.SingleAsync(c => c.Code == DemoCourseSeeder.Code);
        Check(demo.Category == DemoCourseSeeder.DemoCategory && demo.Semester == DemoCourseSeeder.DemoSemester, "Khóa mẫu có nhóm chuyên môn và học kỳ");
        Check(await db.Quizzes.Where(q => q.CourseId == demo.Id).AllAsync(q => q.TopicId != null), "Quiz của khóa mẫu nằm trong chủ đề");
        demo.Category = ""; demo.Semester = "";
        foreach (var q in await db.Quizzes.Where(q => q.CourseId == demo.Id).ToListAsync()) q.TopicId = null;
        await db.SaveChangesAsync();
        await DemoCourseSeeder.SeedAsync(db, password);
        Check(demo.Semester == DemoCourseSeeder.DemoSemester && await db.Quizzes.Where(q => q.CourseId == demo.Id).AllAsync(q => q.TopicId != null),
            "Khóa mẫu tạo từ bản trước được bổ sung học kỳ và chủ đề của Quiz");

        Console.WriteLine($"Dot 6 tests passed: {passed}");
        return passed;
    }
}
