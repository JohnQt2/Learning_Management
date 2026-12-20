// Kiểm thử các chức năng bổ sung ở đợt 3: Quiz Revision/đóng Quiz, loại câu Draft, sửa học liệu,
// gỡ sinh viên khỏi khóa học, Admin đặt lại mật khẩu, kiểm tra phiên và quy tắc gợi ý dùng chung.
using System.Text;
using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Adapters;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.AdminModule.Implements;
using LMS.CoreApplicationServices.AuthenticationModule.Dtos;
using LMS.CoreApplicationServices.AuthenticationModule.Implements;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Dtos;
using LMS.CoreApplicationServices.CourseModule.Implements;
using LMS.CoreApplicationServices.MaterialModule.Dtos;
using LMS.CoreApplicationServices.MaterialModule.Implements;
using LMS.CoreApplicationServices.QuestionModule.Dtos;
using LMS.CoreApplicationServices.QuestionModule.Implements;
using LMS.CoreApplicationServices.QuizModule.Dtos;
using LMS.CoreApplicationServices.QuizModule.Implements;
using LMS.CoreApplicationServices.ResultModule.Implements;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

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
List<OptionInput> Options(string prefix) => [new(prefix + " A", true), new(prefix + " B", false), new(prefix + " C", false), new(prefix + " D", false)];

using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
var options = new DbContextOptionsBuilder<LmsDbContext>().UseSqlite(connection).Options;
await using var db = new LmsDbContext(options);
await db.Database.EnsureCreatedAsync();
var password = "Feature!" + Guid.NewGuid().ToString("N");
await DemoSeeder.SeedAsync(db, password);
var hasher = new PasswordHasher<User>();
var auth = new AuthService(db, hasher);
var lecturer = await auth.LoginAsync(new LoginRequest("lecturer", password), default);
var student = await auth.LoginAsync(new LoginRequest("student", password), default);
var admin = await auth.LoginAsync(new LoginRequest("admin", password), default);

// Quy tắc gợi ý dùng chung
Check(RecommendationPolicy.IsWeak(1, 2) && !RecommendationPolicy.IsWeak(3, 5) && !RecommendationPolicy.IsWeak(0, 0),
    "RecommendationPolicy: dưới 60% là yếu, đúng 60% không yếu, chưa có câu trả lời không yếu");
Check(RecommendationPolicy.ThresholdText == "60%" && RecommendationPolicy.MaxMaterialsPerTopic == 2, "Ngưỡng và số gợi ý lấy từ LearningRules");

// Kiểm tra phiên
Check(await auth.IsSessionValidAsync(student.Id, Roles.Student, student.SecurityVersion, default), "Phiên hợp lệ khi tài khoản không đổi");
Check(!await auth.IsSessionValidAsync(student.Id, Roles.Lecturer, student.SecurityVersion, default), "Phiên bị từ chối khi vai trò trong token khác CSDL");
Check(!await auth.IsSessionValidAsync(student.Id, Roles.Student, student.SecurityVersion + 1, default), "Phiên bị từ chối khi SecurityVersion lệch");

// Dữ liệu khóa học
var courses = new CourseService(db);
var course = await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("FEAT101", "Feature course", null), default);
await courses.EnrollAsync(student.Id, course.Id, new EnrollmentRequest(course.JoinCode!), default);
var topicA = await courses.CreateTopicAsync(course.Id, lecturer.Id, new TopicRequest("Topic A"), default);
var topicB = await courses.CreateTopicAsync(course.Id, lecturer.Id, new TopicRequest("Topic B"), default);

// Sửa học liệu
var storageDir = Path.Combine(Path.GetTempPath(), "lms-feature-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(storageDir);
try
{
    var materials = new MaterialService(db, new LocalFileStorage(storageDir), courses);
    var bytes = Encoding.UTF8.GetBytes("Nội dung ôn tập chủ đề A");
    var material = await materials.UploadAsync(course.Id, topicA.Id, lecturer.Id, new MemoryStream(bytes), "on-tap.txt", bytes.Length, "text/plain", default);
    var updated = await materials.UpdateAsync(material.Id, lecturer.Id, new MaterialUpdateRequest("  Bài ôn tập chương 1 ", topicB.Id), default);
    Check(updated.Title == "Bài ôn tập chương 1" && updated.TopicId == topicB.Id && updated.OriginalFileName == "on-tap.txt",
        "Sửa tiêu đề và Topic học liệu, giữ tên tệp gốc");
    await Reject(() => materials.UpdateAsync(material.Id, lecturer.Id, new MaterialUpdateRequest("", topicA.Id), default), 400, "Tiêu đề học liệu rỗng bị từ chối");
    var other = await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("FEAT102", "Other", null), default);
    var otherTopic = await courses.CreateTopicAsync(other.Id, lecturer.Id, new TopicRequest("Other topic"), default);
    await Reject(() => materials.UpdateAsync(material.Id, lecturer.Id, new MaterialUpdateRequest("X", otherTopic.Id), default), 400, "Không chuyển học liệu sang Topic của khóa học khác");
    await Reject(() => materials.UpdateAsync(material.Id, student.Id, new MaterialUpdateRequest("X", topicA.Id), default), 403, "Sinh viên không sửa được học liệu");
}
finally { Directory.Delete(storageDir, true); }

// Loại câu hỏi Draft
var questions = new QuestionService(db, courses);
var q1 = await questions.CreateAsync(lecturer.Id, new QuestionCreateRequest(course.Id, topicA.Id, "Câu 1", null, Options("Q1")), default);
var q2 = await questions.CreateAsync(lecturer.Id, new QuestionCreateRequest(course.Id, topicA.Id, "Câu 2", null, Options("Q2")), default);
var bad = await questions.CreateAsync(lecturer.Id, new QuestionCreateRequest(course.Id, topicA.Id, "Câu sai", null, Options("Bad")), default);
q1 = await questions.ApproveAsync(q1.Id, lecturer.Id, default);
q2 = await questions.ApproveAsync(q2.Id, lecturer.Id, default);
var rejected = await questions.RejectAsync(bad.Id, lecturer.Id, default);
Check(rejected.Status == QuestionStatus.Rejected, "Loại câu hỏi Draft chuyển sang Rejected");
await Reject(() => questions.RejectAsync(q1.Id, lecturer.Id, default), 409, "Không loại được câu đã Approved");
await Reject(() => questions.ApproveAsync(bad.Id, lecturer.Id, default), 409, "Không duyệt lại câu đã Rejected");
await Reject(() => questions.EditAsync(bad.Id, lecturer.Id, new QuestionEditRequest("Sửa", null, Options("Edit")), default), 409, "Không sửa câu đã Rejected");

// Quiz Revision và đóng Quiz
var quizzes = new QuizService(db, courses);
await Reject(() => quizzes.CreateAsync(lecturer.Id, new QuizCreateRequest(course.Id, "Quiz có câu bị loại", null, [bad.Id]), default), 400, "Câu Rejected không được chọn vào Quiz");
var quiz = await quizzes.CreateAsync(lecturer.Id, new QuizCreateRequest(course.Id, "Quiz 1", null, [q1.Id]), default);
var authoring = await quizzes.AuthoringAsync(quiz.Id, lecturer.Id, default);
Check(authoring.Revision == quiz.Revision, "Authoring trả về Revision hiện tại");
var saved = await quizzes.UpdateAsync(quiz.Id, lecturer.Id, new QuizUpdateRequest("Quiz 1", null, [q1.Id, q2.Id], authoring.Revision), default);
Check(saved.Revision == authoring.Revision + 1 && saved.QuestionCount == 2, "Lưu Draft tăng Revision");
await Reject(() => quizzes.UpdateAsync(quiz.Id, lecturer.Id, new QuizUpdateRequest("Tab cũ", null, [q1.Id], authoring.Revision), default), 409, "Tab cũ (Revision cũ) không ghi đè được Draft mới");
await Reject(() => quizzes.PublishAsync(quiz.Id, lecturer.Id, new QuizPublishRequest([q1.Id], authoring.Revision), default), 409, "Tab cũ không phát hành được");
var noRevision = await quizzes.UpdateAsync(quiz.Id, lecturer.Id, new QuizUpdateRequest("Quiz 1", null, [q1.Id, q2.Id]), default);
Check(noRevision.Revision == saved.Revision + 1, "Request không gửi Revision vẫn hoạt động như trước (tương thích ngược)");
var published = await quizzes.PublishAsync(quiz.Id, lecturer.Id, new QuizPublishRequest([q1.Id, q2.Id], noRevision.Revision), default);
Check(published.Status == QuizStatus.Published, "Phát hành với Revision đúng");

var submit = await quizzes.SubmitAsync(quiz.Id, student.Id, new SubmitRequest([new(q1.Id, q1.Options.Single(o => o.IsCorrect).Id), new(q2.Id, q2.Options.First(o => !o.IsCorrect).Id)]), default);
Check(submit.Score == 5m, "Chấm điểm thang 10 không đổi");
await Reject(() => quizzes.CloseAsync(quiz.Id, student.Id, default), 403, "Sinh viên không đóng được Quiz");
var closed = await quizzes.CloseAsync(quiz.Id, lecturer.Id, default);
Check(closed.Status == QuizStatus.Closed, "Giảng viên đóng Quiz đang phát hành");
await Reject(() => quizzes.CloseAsync(quiz.Id, lecturer.Id, default), 409, "Không đóng lại Quiz đã đóng");
Check((await quizzes.ListAsync(course.Id, student.Id, Roles.Student, default)).Any(x => x.Id == quiz.Id && x.Status == QuizStatus.Closed),
    "Sinh viên vẫn thấy Quiz đã đóng để xem kết quả");

// Sinh viên thứ hai chưa làm bài thì không làm được Quiz đã đóng
var late = await auth.RegisterStudentAsync(new RegisterRequest("latestudent", "Late Student", "LateStudent2026!"), default);
await courses.EnrollAsync(late.Id, course.Id, new EnrollmentRequest(course.JoinCode!), default);
await Reject(() => quizzes.TakeAsync(quiz.Id, late.Id, default), 409, "Không mở đề Quiz đã đóng");
await Reject(() => quizzes.SubmitAsync(quiz.Id, late.Id, new SubmitRequest([new(q1.Id, q1.Options[0].Id), new(q2.Id, q2.Options[0].Id)]), default), 409, "Không nộp bài Quiz đã đóng");

var results = new ResultService(db);
var stats = await results.CourseStatisticsAsync(course.Id, lecturer.Id, default);
Check(stats.PublishedQuizCount == 1 && stats.SubmittedAttemptCount == 1, "Thống kê vẫn tính Quiz đã đóng và bài đã nộp");
var dashboard = await results.DashboardAsync(student.Id, default);
Check(dashboard.PublishedQuizCount == 1 && dashboard.CompletedQuizCount == 1, "Dashboard sinh viên tính Quiz đã đóng");

// Gỡ sinh viên khỏi khóa học
await Reject(() => courses.RemoveStudentAsync(student.Id, course.Id, late.Id, default), 403, "Sinh viên không gỡ được người khác");
await courses.RemoveStudentAsync(lecturer.Id, course.Id, late.Id, default);
Check(!(await courses.StudentsAsync(lecturer.Id, course.Id, default)).Any(s => s.StudentId == late.Id), "Gỡ sinh viên ghi danh nhầm");
await Reject(() => courses.RemoveStudentAsync(lecturer.Id, course.Id, late.Id, default), 404, "Gỡ lần hai trả 404");
Check(await db.QuizAttempts.AnyAsync(a => a.StudentId == student.Id && a.QuizId == quiz.Id), "Bài nộp cũ được giữ nguyên");

// Admin đặt lại mật khẩu
var admins = new AdminService(db, hasher);
await Reject(() => admins.ResetPasswordAsync(admin.Id, admin.Id, default), 400, "Admin không tự đặt lại mật khẩu của mình");
var before = (await db.Users.AsNoTracking().SingleAsync(u => u.Id == student.Id)).SecurityVersion;
var reset = await admins.ResetPasswordAsync(student.Id, admin.Id, default);
Check(reset.TemporaryPassword.Length == 12 && reset.TemporaryPassword.Any(char.IsDigit) && reset.TemporaryPassword.Any(char.IsUpper) && reset.TemporaryPassword.Any(char.IsLower),
    "Mật khẩu tạm 12 ký tự có chữ hoa, chữ thường, chữ số");
var relogin = await auth.LoginAsync(new LoginRequest("student", reset.TemporaryPassword), default);
Check(relogin.Id == student.Id, "Đăng nhập được bằng mật khẩu tạm");
await Reject(() => auth.LoginAsync(new LoginRequest("student", password), default), 401, "Mật khẩu cũ hết hiệu lực");
Check(relogin.SecurityVersion == before + 1 && !await auth.IsSessionValidAsync(student.Id, Roles.Student, before, default), "Phiên cũ bị thu hồi sau khi đặt lại mật khẩu");
await Reject(() => admins.ResetPasswordAsync(999999, admin.Id, default), 404, "Tài khoản không tồn tại trả 404");

Console.WriteLine($"LMS.FeatureTests: {passed} checks passed");
