// Kiểm thử các chức năng bổ sung theo Moodle (đợt 4): bài tập nộp/chấm/ZIP, cấu hình Quiz (giờ mở/đóng,
// giới hạn thời gian, nhiều lượt, cách tính điểm, tùy chọn xem lại), thông báo, tài nguyên URL/video, sổ điểm + Excel, Timeline.
using System.IO.Compression;
using System.Text;
using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Adapters;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.AnnouncementModule.Dtos;
using LMS.CoreApplicationServices.AnnouncementModule.Implements;
using LMS.CoreApplicationServices.AssignmentModule.Dtos;
using LMS.CoreApplicationServices.AssignmentModule.Implements;
using LMS.CoreApplicationServices.AuthenticationModule.Dtos;
using LMS.CoreApplicationServices.AuthenticationModule.Implements;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Dtos;
using LMS.CoreApplicationServices.CourseModule.Implements;
using LMS.CoreApplicationServices.GradebookModule.Dtos;
using LMS.CoreApplicationServices.GradebookModule.Implements;
using LMS.CoreApplicationServices.QuestionModule.Dtos;
using LMS.CoreApplicationServices.QuestionModule.Implements;
using LMS.CoreApplicationServices.QuizModule.Dtos;
using LMS.CoreApplicationServices.QuizModule.Implements;
using LMS.CoreApplicationServices.ResourceModule.Dtos;
using LMS.CoreApplicationServices.ResourceModule.Implements;
using LMS.CoreApplicationServices.ResultModule.Implements;
using LMS.CoreApplicationServices.TimelineModule.Implements;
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
var password = "Moodle!" + Guid.NewGuid().ToString("N");
await DemoSeeder.SeedAsync(db, password);
var auth = new AuthService(db, new PasswordHasher<User>());
var lecturer = await auth.LoginAsync(new LoginRequest("lecturer", password), default);
var student = await auth.LoginAsync(new LoginRequest("student", password), default);
var clock = new ManualClock(new DateTimeOffset(2026, 12, 22, 1, 0, 0, TimeSpan.Zero));
var t0 = clock.GetUtcNow().UtcDateTime;

var courses = new CourseService(db);
var course = await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("MOODLE101", "Moodle parity", null), default);
await courses.EnrollAsync(student.Id, course.Id, new EnrollmentRequest(course.JoinCode!), default);
var topic = await courses.CreateTopicAsync(course.Id, lecturer.Id, new TopicRequest("Chương 1"), default);

// ---------- Thông báo (FR20)
var announcements = new AnnouncementService(db, courses, clock);
var a1 = await announcements.CreateAsync(course.Id, lecturer.Id, new AnnouncementRequest("Lịch học", "Tuần sau nghỉ", false), default);
clock.Advance(TimeSpan.FromMinutes(1));
var a2 = await announcements.CreateAsync(course.Id, lecturer.Id, new AnnouncementRequest("Quan trọng", "Đọc kỹ đề cương", true), default);
var list = await announcements.ListAsync(course.Id, student.Id, Roles.Student, default);
Check(list.Count == 2 && list[0].Id == a2.Id && list[0].AuthorName.Length > 0, "Thông báo ghim lên đầu, sinh viên xem được");
await Reject(() => announcements.CreateAsync(course.Id, student.Id, new AnnouncementRequest("x", "y"), default), 403, "Sinh viên không đăng được thông báo");
await Reject(() => announcements.CreateAsync(course.Id, lecturer.Id, new AnnouncementRequest("", "y"), default), 400, "Thông báo thiếu tiêu đề bị từ chối");
await announcements.DeleteAsync(a1.Id, lecturer.Id, default);
Check((await announcements.ListAsync(course.Id, lecturer.Id, Roles.Lecturer, default)).Count == 1, "Xóa thông báo");

// ---------- Tài nguyên URL / video (FR19)
var resources = new CourseResourceService(db, courses);
var video = await resources.CreateAsync(course.Id, lecturer.Id, new CourseResourceRequest(topic.Id, "Bài giảng video", "https://youtu.be/dQw4w9WgXcQ"), default);
var link = await resources.CreateAsync(course.Id, lecturer.Id, new CourseResourceRequest(topic.Id, "Tài liệu tham khảo", "https://docs.moodle.org/501/en/Assignment_activity"), default);
Check(video.Kind == ResourceKind.Video && video.EmbedUrl == "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ", "Nhận diện video YouTube và tạo link nhúng");
Check(link.Kind == ResourceKind.Url && link.EmbedUrl is null, "Liên kết thường không nhúng");
Check(CourseResourceService.YoutubeVideoId(new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=10")) == "dQw4w9WgXcQ", "Đọc mã video từ watch?v=");
await Reject(() => resources.CreateAsync(course.Id, lecturer.Id, new CourseResourceRequest(topic.Id, "Xấu", "javascript:alert(1)"), default), 400, "Từ chối liên kết không phải http/https");
Check((await resources.ListAsync(course.Id, student.Id, Roles.Student, default)).Count == 2, "Sinh viên xem tài nguyên của khóa");

// ---------- Bài tập (FR21–FR23)
var storageDir = Path.Combine(Path.GetTempPath(), "lms-moodle-" + Guid.NewGuid().ToString("N"));
try
{
    var storage = new SubmissionFileStorage(storageDir);
    var assignments = new AssignmentService(db, courses, storage, clock);
    var request = new AssignmentRequest(course.Id, topic.Id, "Bài tập 1", "Nộp báo cáo PDF", t0, t0.AddDays(2), t0.AddDays(3),
        AllowFile: true, AllowText: true, MaxFiles: 2, MaxBytes: 10_000, MaxGrade: 100);
    await Reject(() => assignments.CreateAsync(lecturer.Id, request with { CutoffAt = t0.AddDays(1) }, default), 400, "Hạn khóa trước hạn nộp bị từ chối");
    await Reject(() => assignments.CreateAsync(lecturer.Id, request with { AllowFile = false, AllowText = false }, default), 400, "Phải chọn ít nhất một kiểu nộp");
    await Reject(() => assignments.CreateAsync(student.Id, request, default), 403, "Sinh viên không tạo được bài tập");
    var hw = await assignments.CreateAsync(lecturer.Id, request, default);
    var pdf = Encoding.ASCII.GetBytes("%PDF-1.4\n% bai lam\n");
    UploadedFile File(byte[] bytes, string name) => new(new MemoryStream(bytes), name, bytes.Length);

    await Reject(() => assignments.SubmitAsync(hw.Id, student.Id, null, [File(Encoding.ASCII.GetBytes("not a pdf"), "fake.pdf")], default), 400, "Tệp giả đuôi PDF bị từ chối");
    await Reject(() => assignments.SubmitAsync(hw.Id, student.Id, null, [File(pdf, "virus.exe")], default), 400, "Định dạng không hỗ trợ bị từ chối");
    await Reject(() => assignments.SubmitAsync(hw.Id, student.Id, null, [File(new byte[20_000], "big.txt")], default), 400, "Tệp vượt dung lượng bị từ chối");
    await Reject(() => assignments.SubmitAsync(hw.Id, student.Id, null, [File(pdf, "a.pdf"), File(pdf, "b.pdf"), File(pdf, "c.pdf")], default), 400, "Vượt số tệp tối đa bị từ chối");
    await Reject(() => assignments.SubmitAsync(hw.Id, student.Id, "", [], default), 400, "Bài nộp rỗng bị từ chối");
    var sub = await assignments.SubmitAsync(hw.Id, student.Id, "Ghi chú", [File(pdf, "bao_cao.pdf")], default);
    Check(sub.Status == SubmissionStatus.Submitted && sub.Files.Count == 1 && sub.Files[0].OriginalName == "bao_cao.pdf", "Nộp bài đúng hạn");
    Check(Directory.GetFiles(storageDir).Length == 1 && Path.GetFileName(Directory.GetFiles(storageDir)[0]) != "bao_cao.pdf", "Tên tệp trên đĩa do server sinh");
    var resub = await assignments.SubmitAsync(hw.Id, student.Id, "Bản sửa", [File(pdf, "bao_cao_v2.pdf")], default);
    Check(resub.Id == sub.Id && resub.Files.Single().OriginalName == "bao_cao_v2.pdf" && Directory.GetFiles(storageDir).Length == 1,
        "Nộp lại khi còn hạn thay bài cũ và xóa tệp cũ");
    var mine = await assignments.GetAsync(hw.Id, student.Id, Roles.Student, default);
    Check(mine.MySubmission?.Text == "Bản sửa" && mine.CanSubmit, "Sinh viên xem bài nộp của mình");

    var file = await assignments.DownloadFileAsync(resub.Files[0].Id, student.Id, Roles.Student, default);
    await using (file.Stream) Check(file.Name == "bao_cao_v2.pdf", "Sinh viên tải lại tệp của mình");
    var table = await assignments.GradingTableAsync(hw.Id, lecturer.Id, default);
    Check(table.Count == 1 && table[0].Submission?.Id == sub.Id, "Bảng chấm liệt kê sinh viên và bài nộp");
    await Reject(() => assignments.GradeAsync(sub.Id, lecturer.Id, new GradeRequest(101, null), default), 400, "Điểm vượt điểm tối đa bị từ chối");
    var graded = await assignments.GradeAsync(sub.Id, lecturer.Id, new GradeRequest(85, "Tốt"), default);
    Check(graded.Grade == 85 && graded.Feedback == "Tốt" && graded.GradedAt is not null, "Giảng viên chấm điểm và nhận xét");
    await Reject(() => assignments.SubmitAsync(hw.Id, student.Id, "sửa sau chấm", [], default), 409, "Không sửa bài đã chấm");
    await Reject(() => assignments.DeleteAsync(hw.Id, lecturer.Id, default), 409, "Không xóa bài tập đã có bài nộp");
    var zip = await assignments.DownloadAllAsync(hw.Id, lecturer.Id, default);
    using (var archive = new ZipArchive(zip.Stream))
        Check(archive.Entries.Any(e => e.FullName.EndsWith("bao_cao_v2.pdf")) && archive.Entries.Any(e => e.FullName.EndsWith("bai_lam_van_ban.txt")),
            "Tải toàn bộ bài nộp dạng ZIP");

    // Nộp muộn và hạn khóa
    var hw2 = await assignments.CreateAsync(lecturer.Id, request with { Title = "Bài tập 2", AllowFrom = null, DueAt = t0.AddHours(1), CutoffAt = t0.AddHours(2) }, default);
    clock.Advance(TimeSpan.FromMinutes(90));
    var late = await assignments.SubmitAsync(hw2.Id, student.Id, "Nộp muộn", [], default);
    Check(late.Status == SubmissionStatus.Late, "Nộp sau hạn nộp được đánh dấu muộn");
    clock.Advance(TimeSpan.FromHours(1));
    await Reject(() => assignments.SubmitAsync(hw2.Id, student.Id, "Quá cut-off", [], default), 409, "Sau hạn khóa không nộp được");
    await Reject(() => assignments.RemoveSubmissionAsync(hw2.Id, student.Id, default), 409, "Sau hạn khóa không xóa bài được");
    var hw3 = await assignments.CreateAsync(lecturer.Id, request with { Title = "Bài tập 3", AllowFrom = clock.GetUtcNow().UtcDateTime.AddDays(1), DueAt = clock.GetUtcNow().UtcDateTime.AddDays(2), CutoffAt = null }, default);
    await Reject(() => assignments.SubmitAsync(hw3.Id, student.Id, "Sớm", [], default), 409, "Trước giờ mở nộp không nộp được");

    // ---------- Quiz theo Moodle (FR24–FR25)
    var questions = new QuestionService(db, courses);
    var ids = new List<int>();
    for (var i = 1; i <= 4; i++)
    {
        var q = await questions.CreateAsync(lecturer.Id, new QuestionCreateRequest(course.Id, topic.Id, $"Câu {i}", $"Giải thích {i}", Options($"Q{i}")), default);
        ids.Add((await questions.ApproveAsync(q.Id, lecturer.Id, default)).Id);
    }
    var quizzes = new QuizService(db, courses, clock);
    var now = clock.GetUtcNow().UtcDateTime;
    var quiz = await quizzes.CreateAsync(lecturer.Id, new QuizCreateRequest(course.Id, "Quiz có giờ", null, ids), default);
    Check(quiz.Settings?.MaxAttempts == 1 && quiz.Settings.TimeLimitMinutes is null && quiz.Settings.ReviewShowAnswers, "Quiz mới giữ cấu hình mặc định như cũ");
    await Reject(() => quizzes.UpdateSettingsAsync(quiz.Id, lecturer.Id, new QuizSettingsRequest(new QuizSettingsDto(now.AddHours(2), now.AddHours(1))), default), 400, "Giờ đóng trước giờ mở bị từ chối");
    await Reject(() => quizzes.UpdateSettingsAsync(quiz.Id, lecturer.Id, new QuizSettingsRequest(new QuizSettingsDto(MaxAttempts: 0)), default), 400, "Số lượt 0 bị từ chối");
    var settings = new QuizSettingsDto(now.AddMinutes(10), now.AddDays(1), 15, 2, GradingMethod.Highest, 5m, true, true, true, false);
    quiz = await quizzes.UpdateSettingsAsync(quiz.Id, lecturer.Id, new QuizSettingsRequest(settings), default);
    quiz = await quizzes.PublishAsync(quiz.Id, lecturer.Id, new QuizPublishRequest(ids, quiz.Revision), default);
    await Reject(() => quizzes.StartAsync(quiz.Id, student.Id, default), 409, "Chưa tới giờ mở thì không bắt đầu được");
    clock.Advance(TimeSpan.FromMinutes(11));
    var preview = await quizzes.TakeAsync(quiz.Id, student.Id, default);
    Check(preview.Questions.Count == 0 && preview.Info!.RequiresStart && preview.Info.MaxAttempts == 2, "Quiz giới hạn giờ không lộ câu hỏi trước khi bắt đầu");
    await Reject(() => quizzes.SubmitAsync(quiz.Id, student.Id, new SubmitRequest([]), default), 409, "Chưa bắt đầu thì không nộp được Quiz giới hạn giờ");
    var take = await quizzes.StartAsync(quiz.Id, student.Id, default);
    Check(take.Questions.Count == 4 && take.Info!.AttemptNo == 1 && take.Info.DeadlineAt == clock.GetUtcNow().UtcDateTime.AddMinutes(15), "Bắt đầu lượt 1, hạn nộp theo giờ máy chủ");
    var again = await quizzes.StartAsync(quiz.Id, student.Id, default);
    Check(again.Info!.AttemptId == take.Info.AttemptId && again.Questions.Select(q => q.Id).SequenceEqual(take.Questions.Select(q => q.Id)),
        "Tải lại trang tiếp tục đúng lượt và giữ thứ tự trộn");
    var correct = await db.AnswerOptions.Where(o => ids.Contains(o.QuestionId) && o.IsCorrect).ToDictionaryAsync(o => o.QuestionId, o => o.Id);
    var wrong = await db.AnswerOptions.Where(o => ids.Contains(o.QuestionId) && !o.IsCorrect).GroupBy(o => o.QuestionId)
        .ToDictionaryAsync(g => g.Key, g => g.Min(o => o.Id));
    // Lượt 1: trả lời 2 câu đúng, bỏ trống 2 câu -> 5 điểm
    var r1 = await quizzes.SubmitAsync(quiz.Id, student.Id, new SubmitRequest([new(ids[0], correct[ids[0]]), new(ids[1], correct[ids[1]])]), default);
    Check(r1.Score == 5m && r1.TotalQuestions == 4 && r1.AttemptNo == 1 && r1.Passed == true, "Nộp thiếu khi có giới hạn giờ: câu trống tính sai, đạt điểm 5");
    var results = new ResultService(db);
    var result = await results.GetAsync(r1.AttemptId, student.Id, Roles.Student, default);
    Check(result.AnswersHidden && result.Answers.All(a => a.CorrectOptionContent == "" && a.Explanation == ""), "Tùy chọn xem lại ẩn đáp án đúng với sinh viên");
    var lecturerView = await results.GetAsync(r1.AttemptId, lecturer.Id, Roles.Lecturer, default);
    Check(!lecturerView.AnswersHidden && lecturerView.Answers.All(a => a.CorrectOptionContent.Length > 0), "Giảng viên luôn xem đủ đáp án");
    // Lượt 2: quá giờ -> chốt 0 điểm
    var take2 = await quizzes.StartAsync(quiz.Id, student.Id, default);
    Check(take2.Info!.AttemptNo == 2, "Bắt đầu lượt 2");
    clock.Advance(TimeSpan.FromMinutes(17));
    await Reject(() => quizzes.SubmitAsync(quiz.Id, student.Id, new SubmitRequest([new(ids[0], correct[ids[0]])]), default), 409, "Nộp quá hạn + thời gian bù bị chốt");
    await Reject(() => quizzes.StartAsync(quiz.Id, student.Id, default), 409, "Hết 2 lượt thì không bắt đầu được nữa");
    var attempts = await db.QuizAttempts.Where(a => a.QuizId == quiz.Id && a.StudentId == student.Id).OrderBy(a => a.AttemptNo).ToListAsync();
    Check(attempts.Count == 2 && attempts[1].Score == 0 && attempts[1].Status == AttemptStatus.Submitted, "Lượt quá hạn được chốt 0 điểm");
    await Reject(() => quizzes.UpdateSettingsAsync(quiz.Id, lecturer.Id, new QuizSettingsRequest(settings with { MaxAttempts = 1 }), default), 409,
        "Không giảm số lượt dưới số lượt sinh viên đã làm");

    // Quiz không giới hạn giờ, 3 lượt, tính lượt cuối
    var quiz2 = await quizzes.CreateAsync(lecturer.Id, new QuizCreateRequest(course.Id, "Quiz luyện tập", null, ids), default);
    quiz2 = await quizzes.UpdateSettingsAsync(quiz2.Id, lecturer.Id, new QuizSettingsRequest(new QuizSettingsDto(MaxAttempts: 3, GradingMethod: GradingMethod.Last)), default);
    quiz2 = await quizzes.PublishAsync(quiz2.Id, lecturer.Id, new QuizPublishRequest(ids, quiz2.Revision), default);
    var allCorrect = ids.Select(id => new SubmitItem(id, correct[id])).ToList();
    var allWrong = ids.Select(id => new SubmitItem(id, wrong[id])).ToList();
    await Reject(() => quizzes.SubmitAsync(quiz2.Id, student.Id, new SubmitRequest(allCorrect.Take(2).ToList()), default), 400, "Quiz không giới hạn giờ vẫn phải trả lời đủ");
    var p1 = await quizzes.SubmitAsync(quiz2.Id, student.Id, new SubmitRequest(allCorrect), default);
    var p2 = await quizzes.SubmitAsync(quiz2.Id, student.Id, new SubmitRequest(allWrong), default);
    Check(p1.AttemptNo == 1 && p2.AttemptNo == 2 && p1.Score == 10 && p2.Score == 0, "Làm nhiều lượt, mỗi lượt chấm riêng");

    // ---------- Sổ điểm (FR26)
    var gradebook = new GradebookService(db, courses);
    var book = await gradebook.GetAsync(course.Id, lecturer.Id, Roles.Lecturer, default);
    Check(book.Columns.Count == 5 && book.Rows.Count == 1 && !book.CustomWeights, "Sổ điểm gồm 2 Quiz và 3 bài tập");
    var row = book.Rows[0];
    var quiz1Col = book.Columns.FindIndex(c => c.SourceType == GradeSource.Quiz && c.SourceId == quiz.Id);
    var quiz2Col = book.Columns.FindIndex(c => c.SourceType == GradeSource.Quiz && c.SourceId == quiz2.Id);
    var hwCol = book.Columns.FindIndex(c => c.SourceType == GradeSource.Assignment && c.SourceId == hw.Id);
    Check(row.Scores[quiz1Col] == 5 && row.Scores[quiz2Col] == 0 && row.Scores[hwCol] == 8.5m, "Điểm cao nhất, lượt cuối và bài tập quy về thang 10");
    await Reject(() => gradebook.SetWeightsAsync(course.Id, lecturer.Id, new GradeWeightsRequest(book.Columns.Select(c => new GradeWeightItem(c.SourceType, c.SourceId, 10)).ToList()), default),
        400, "Tổng trọng số khác 100% bị từ chối");
    var weights = book.Columns.Select(c => new GradeWeightItem(c.SourceType, c.SourceId, c.SourceId == hw.Id && c.SourceType == GradeSource.Assignment ? 60 : 10)).ToList();
    book = await gradebook.SetWeightsAsync(course.Id, lecturer.Id, new GradeWeightsRequest(weights), default);
    Check(book.CustomWeights && book.Rows[0].Total == 5.6m, "Điểm tổng theo trọng số (0,6×8,5 + 0,1×5 = 5,6)");
    var studentBook = await gradebook.GetAsync(course.Id, student.Id, Roles.Student, default);
    Check(studentBook.Rows.Count == 1 && studentBook.Rows[0].StudentId == student.Id, "Sinh viên chỉ thấy dòng điểm của mình");
    await Reject(() => gradebook.ExportAsync(course.Id, student.Id, default), 403, "Sinh viên không xuất được sổ điểm");
    var (xlsx, name) = await gradebook.ExportAsync(course.Id, lecturer.Id, default);
    using (var x = new ZipArchive(new MemoryStream(xlsx)))
    {
        var sheet = new StreamReader(x.GetEntry("xl/worksheets/sheet1.xml")!.Open()).ReadToEnd();
        Check(name == "so_diem_MOODLE101.xlsx" && sheet.Contains("Sinh viên Demo") && sheet.Contains("<v>5.6</v>"), "Xuất sổ điểm ra .xlsx");
    }

    // ---------- Timeline (FR27)
    var timeline = new TimelineService(db, clock);
    var mineTimeline = await timeline.MineAsync(student.Id, Roles.Student, default);
    Check(mineTimeline.Items.Any(i => i.Kind == "Assignment" && i.RefId == hw3.Id && !i.Done) &&
          mineTimeline.Items.Any(i => i.Kind == "Assignment" && i.RefId == hw.Id && i.Done) &&
          mineTimeline.Items.Any(i => i.Kind == "QuizClose" && i.RefId == quiz.Id && i.Done) &&
          mineTimeline.Announcements.Any(a => a.Id == a2.Id), "Timeline sinh viên: hạn nộp, Quiz sắp đóng, thông báo ghim");
    var lecturerTimeline = await timeline.MineAsync(lecturer.Id, Roles.Lecturer, default);
    Check(lecturerTimeline.Items.Any(i => i.Kind == "Grading" && i.RefId == hw2.Id), "Timeline giảng viên: bài chờ chấm");
}
finally
{
    try { Directory.Delete(storageDir, true); } catch (IOException) { }
}

Console.WriteLine($"Moodle parity tests passed: {passed}");
passed += await Dot5Tests.RunAsync();
passed += await Dot6Tests.RunAsync();
passed += await AdminTests.RunAsync();
passed += await Dot7Tests.RunAsync();
Console.WriteLine($"All Moodle tests passed: {passed}");

sealed class ManualClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
}
