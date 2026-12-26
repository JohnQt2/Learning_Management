using LMS.Constants;
using LMS.Core.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LMS.Core.Infrastructure.Persistence;

/// <summary>Khóa học mẫu DEMO-MOODLE để kiểm thử nhanh các chức năng theo Moodle (chỉ chạy khi Demo:Seed=true, môi trường Development).
/// Chỉ tạo một lần; không sửa dữ liệu đã có.</summary>
public static class DemoCourseSeeder
{
    public const string Code = "DEMO-MOODLE";

    public static async Task SeedAsync(LmsDbContext db, string password, CancellationToken ct = default)
    {
        var lecturer = await db.Users.SingleOrDefaultAsync(u => u.Username == "lecturer" && u.Role == Roles.Lecturer, ct);
        var student = await db.Users.SingleOrDefaultAsync(u => u.Username == "student" && u.Role == Roles.Student, ct);
        if (lecturer is null || student is null || await db.Courses.AnyAsync(c => c.Code == Code, ct)) return;
        var student2 = await db.Users.SingleOrDefaultAsync(u => u.Username == "student2", ct);
        if (student2 is null && password.Length >= 8)
        {
            student2 = new User { Username = "student2", FullName = "Sinh viên Demo 2", Role = Roles.Student, Email = "student2@example.com" };
            student2.PasswordHash = new PasswordHasher<User>().HashPassword(student2, password);
            db.Users.Add(student2);
        }
        var now = DateTime.UtcNow;
        var course = new Course
        {
            Code = Code, Title = "Lập trình Web – khóa demo chức năng Moodle", LecturerId = lecturer.Id,
            Description = "Khóa mẫu có sẵn thông báo, liên kết, bài tập, Quiz nhiều loại câu, diễn đàn để kiểm thử.",
            JoinCode = "DEMO" + Random.Shared.Next(100000, 999999)
        };
        db.Courses.Add(course);
        await db.SaveChangesAsync(ct);
        db.Enrollments.Add(new Enrollment { CourseId = course.Id, StudentId = student.Id, EnrolledAt = now });
        if (student2 is not null && student2.Role == Roles.Student)
            db.Enrollments.Add(new Enrollment { CourseId = course.Id, StudentId = student2.Id, EnrolledAt = now });

        var t1 = new Topic { CourseId = course.Id, Name = "Chương 1. HTML và CSS", SortOrder = 1,
            Summary = "Cấu trúc trang HTML, thẻ ngữ nghĩa, bộ chọn CSS và mô hình hộp." };
        var t2 = new Topic { CourseId = course.Id, Name = "Chương 2. JavaScript cơ bản", SortOrder = 2,
            Summary = "Biến, hàm, DOM và sự kiện. Mở khi đạt từ 5 điểm Quiz Chương 1." , RequiredScore = 5 };
        var t3 = new Topic { CourseId = course.Id, Name = "Chương 3. React (đang soạn – ẩn với sinh viên)", SortOrder = 3, IsHidden = true };
        db.Topics.AddRange(t1, t2, t3);
        var category = new QuestionCategory { CourseId = course.Id, Name = "HTML/CSS" };
        db.QuestionCategories.Add(category);
        await db.SaveChangesAsync(ct);

        db.Announcements.Add(new Announcement { CourseId = course.Id, AuthorId = lecturer.Id, IsPinned = true, CreatedAt = now,
            Title = "Chào mừng đến khóa demo", Body = "Khóa này dùng để kiểm thử: thông báo, liên kết, bài tập, Quiz, diễn đàn và sổ điểm." });
        db.CourseResources.Add(new CourseResource { CourseId = course.Id, TopicId = t1.Id, Kind = ResourceKind.Url, Title = "MDN – HTML cơ bản",
            Url = "https://developer.mozilla.org/vi/docs/Learn/HTML", Description = "Tài liệu tham khảo" });
        db.Assignments.Add(new Assignment { CourseId = course.Id, TopicId = t1.Id, Title = "Bài tập 1: Trang giới thiệu bản thân",
            Description = "Nộp tệp HTML nén ZIP hoặc PDF ảnh chụp trang, kèm vài dòng mô tả.", DueAt = now.AddDays(7), CutoffAt = now.AddDays(9),
            AllowFile = true, AllowText = true, MaxFiles = 2, MaxBytes = 5_000_000, MaxGrade = 10, CreatedAt = now });

        Question Q(string type, string content, string explanation, params (string Text, bool Ok)[] options) => new()
        {
            CourseId = course.Id, TopicId = t1.Id, Type = type, Content = content, Explanation = explanation, Status = QuestionStatus.Approved,
            Source = QuestionSource.Manual, Difficulty = "Easy", CategoryId = category.Id,
            Options = options.Select(o => new AnswerOption { Content = o.Text, IsCorrect = o.Ok }).ToList()
        };
        var questions = new List<Question>
        {
            Q(QuestionType.Single, "Thẻ nào khai báo tiêu đề lớn nhất trong HTML?", "h1 là cấp tiêu đề cao nhất.",
                ("<h1>", true), ("<h6>", false), ("<head>", false), ("<title>", false)),
            Q(QuestionType.Single, "Thuộc tính CSS nào đổi màu chữ?", "color đặt màu chữ; background-color đặt màu nền.",
                ("color", true), ("background-color", false), ("font-color", false), ("text-style", false)),
            Q(QuestionType.Multi, "Những thẻ nào là thẻ ngữ nghĩa HTML5?", "header, article, nav là thẻ ngữ nghĩa; div và span không mang nghĩa.",
                ("<header>", true), ("<article>", true), ("<div>", false), ("<span>", false)),
            Q(QuestionType.TrueFalse, "Thuộc tính margin nằm bên trong đường viền (border) của phần tử.", "margin nằm ngoài border; padding mới nằm trong.",
                ("Đúng", false), ("Sai", true)),
            Q(QuestionType.Single, "Bộ chọn nào chọn phần tử có id=\"menu\"?", "Dấu # chọn theo id, dấu . chọn theo class.",
                ("#menu", true), (".menu", false), ("menu", false), ("*menu", false)),
        };
        db.Questions.AddRange(questions);
        await db.SaveChangesAsync(ct);
        var quiz1 = new Quiz { CourseId = course.Id, Title = "Quiz Chương 1 (2 lượt, lấy điểm cao nhất)", Status = QuizStatus.Published, PublishedAt = now,
            Description = "Có câu một đáp án, nhiều đáp án và Đúng/Sai.", MaxAttempts = 2, GradingMethod = GradingMethod.Highest, PassGrade = 5,
            QuizQuestions = questions.Select(q => new QuizQuestion { QuestionId = q.Id }).ToList() };
        var quiz2 = new Quiz { CourseId = course.Id, Title = "Kiểm tra 10 phút (có giờ, trộn câu)", Status = QuizStatus.Published, PublishedAt = now,
            TimeLimitMinutes = 10, MaxAttempts = 1, ShuffleQuestions = true, ShuffleOptions = true, ReviewShowAnswers = false, CloseAt = now.AddDays(14),
            QuizQuestions = questions.Take(3).Select(q => new QuizQuestion { QuestionId = q.Id }).ToList() };
        db.Quizzes.AddRange(quiz1, quiz2);
        await db.SaveChangesAsync(ct);
        t2.RequiredQuizId = quiz1.Id;

        var thread = new ForumThread { CourseId = course.Id, AuthorId = student.Id, Title = "Hỏi về margin và padding", CreatedAt = now, LastPostAt = now };
        thread.Posts.Add(new ForumPost { AuthorId = student.Id, Body = "Em chưa phân biệt được margin và padding, thầy giải thích giúp em ạ.", CreatedAt = now });
        thread.Posts.Add(new ForumPost { AuthorId = lecturer.Id, Body = "padding là khoảng cách bên trong viền, margin là khoảng cách bên ngoài viền.", CreatedAt = now.AddMinutes(5) });
        db.ForumThreads.Add(thread);
        foreach (var feature in AiFeature.All) db.CourseAiSettings.Add(new CourseAiSetting { CourseId = course.Id, Feature = feature, Enabled = true });
        db.Notifications.Add(new Notification { UserId = student.Id, CourseId = course.Id, Type = NotificationType.Announcement, Message = "Bạn đã được ghi danh vào khóa DEMO-MOODLE", CreatedAt = now });
        await db.SaveChangesAsync(ct);
    }
}
