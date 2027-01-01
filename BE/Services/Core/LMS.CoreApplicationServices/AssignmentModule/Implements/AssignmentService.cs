using System.IO.Compression;
using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Adapters;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.AssignmentModule.Abstracts;
using LMS.CoreApplicationServices.AssignmentModule.Dtos;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.QuizModule.Implements;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.AssignmentModule.Implements;

public sealed class AssignmentService : IAssignmentService
{
    private readonly LmsDbContext _db;
    private readonly ICourseService _courses;
    private readonly ISubmissionStorage _storage;
    private readonly TimeProvider _clock;
    public AssignmentService(LmsDbContext db, ICourseService courses, ISubmissionStorage storage, TimeProvider? clock = null)
    { _db = db; _courses = courses; _storage = storage; _clock = clock ?? TimeProvider.System; }
    private DateTime Now => _clock.GetUtcNow().UtcDateTime;
    private static DateTime? Utc(DateTime? value) => QuizService.AsUtc(value);

    private static SubmissionDto MapSubmission(AssignmentSubmission s) => new(s.Id, s.AssignmentId, s.StudentId, s.Student?.FullName ?? "",
        s.Student?.Username ?? "", s.Text, s.Status, Utc(s.SubmittedAt)!.Value, s.Grade, s.Feedback, Utc(s.GradedAt),
        s.Files.OrderBy(f => f.Id).Select(f => new SubmissionFileDto(f.Id, f.OriginalName, f.SizeBytes, f.ContentType)).ToList());
    private AssignmentDto Map(Assignment a, int submitted = 0, int graded = 0, int students = 0, AssignmentSubmission? mine = null, bool forStudent = false)
    {
        var reason = forStudent ? BlockedReason(a, mine) : null;
        return new(a.Id, a.CourseId, a.TopicId, a.Title, a.Description, Utc(a.AllowFrom), Utc(a.DueAt)!.Value, Utc(a.CutoffAt), a.AllowFile,
            a.AllowText, a.MaxFiles, a.MaxBytes, a.MaxGrade, Utc(a.CreatedAt)!.Value, submitted, graded, students,
            mine is null ? null : MapSubmission(mine), forStudent && reason is null, reason);
    }
    /// <summary>Lý do sinh viên không nộp/sửa được bài lúc này; null = được nộp.</summary>
    private string? BlockedReason(Assignment a, AssignmentSubmission? mine)
    {
        var now = Now;
        if (Utc(a.AllowFrom) is DateTime from && now < from) return "Bài tập chưa mở nộp";
        if (Utc(a.CutoffAt) is DateTime cutoff && now > cutoff) return "Đã quá hạn khóa nộp bài";
        if (mine?.Grade is not null) return "Bài đã được chấm, không sửa được";
        return null;
    }

    private static void Validate(AssignmentRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.Title) || r.Title.Trim().Length > 200 || (r.Description?.Length ?? 0) > 10000)
            throw new AppException(400, "Tên bài tập từ 1 đến 200 ký tự; mô tả tối đa 10000 ký tự");
        var from = Utc(r.AllowFrom); var due = Utc(r.DueAt)!.Value; var cutoff = Utc(r.CutoffAt);
        if (due == default) throw new AppException(400, "Cần nhập hạn nộp");
        if (from is not null && from >= due) throw new AppException(400, "Giờ mở nộp phải trước hạn nộp");
        if (cutoff is not null && cutoff < due) throw new AppException(400, "Hạn khóa nộp không được trước hạn nộp");
        if (!r.AllowFile && !r.AllowText) throw new AppException(400, "Chọn ít nhất một kiểu nộp: tệp hoặc văn bản");
        if (r.MaxFiles < 1 || r.MaxFiles > LearningRules.MaxSubmissionFiles)
            throw new AppException(400, $"Số tệp tối đa từ 1 đến {LearningRules.MaxSubmissionFiles}");
        if (r.MaxBytes < 1024 || r.MaxBytes > LearningRules.MaxSubmissionFileBytes)
            throw new AppException(400, $"Dung lượng mỗi tệp từ 1 KB đến {LearningRules.MaxSubmissionFileBytes / 1_000_000} MB");
        if (r.MaxGrade <= 0 || r.MaxGrade > 1000) throw new AppException(400, "Điểm tối đa từ lớn hơn 0 đến 1000");
    }
    private async Task RequireTopicAsync(int courseId, int? topicId, CancellationToken ct)
    {
        if (topicId is int id && !await _db.Topics.AnyAsync(t => t.Id == id && t.CourseId == courseId, ct))
            throw new AppException(400, "Topic không thuộc Course");
    }
    /// <summary>Bài tập thuộc chủ đề ẩn hoặc đang khóa: sinh viên không xem, nộp hay gỡ bài được.</summary>
    private async Task RequireTopicOpenAsync(Assignment a, int studentId, int statusCode, CancellationToken ct)
    {
        if (a.TopicId is int topicId && (await TopicAccess.LockedForStudentAsync(_db, a.CourseId, studentId, Now, ct)).TryGetValue(topicId, out var reason))
            throw new AppException(statusCode, TopicAccess.Message(reason));
    }
    private static void Apply(Assignment a, AssignmentRequest r)
    {
        a.TopicId = r.TopicId; a.Title = r.Title.Trim(); a.Description = r.Description?.Trim() ?? "";
        a.AllowFrom = Utc(r.AllowFrom); a.DueAt = Utc(r.DueAt)!.Value; a.CutoffAt = Utc(r.CutoffAt);
        a.AllowFile = r.AllowFile; a.AllowText = r.AllowText; a.MaxFiles = r.MaxFiles; a.MaxBytes = r.MaxBytes;
        a.MaxGrade = Math.Round(r.MaxGrade, 2, MidpointRounding.AwayFromZero);
    }
    private async Task<Assignment> LoadAsync(int assignmentId, CancellationToken ct)
        => await _db.Assignments.SingleOrDefaultAsync(a => a.Id == assignmentId, ct) ?? throw new AppException(404, "Không tìm thấy bài tập");

    public async Task<List<AssignmentDto>> ListAsync(int courseId, int userId, string role, CancellationToken ct)
    {
        await _courses.RequireMemberAsync(courseId, userId, role, ct);
        var items = await _db.Assignments.AsNoTracking().Where(a => a.CourseId == courseId).OrderBy(a => a.DueAt).ThenBy(a => a.Id).ToListAsync(ct);
        var ids = items.Select(a => a.Id).ToList();
        if (role == Roles.Student)
        {
            var blocked = await TopicAccess.LockedForStudentAsync(_db, courseId, userId, Now, ct);
            items = items.Where(a => a.TopicId is not int t || !blocked.ContainsKey(t)).ToList();
            ids = items.Select(a => a.Id).ToList();
            var mine = await _db.AssignmentSubmissions.AsNoTracking().Include(s => s.Files).Include(s => s.Student)
                .Where(s => ids.Contains(s.AssignmentId) && s.StudentId == userId).ToListAsync(ct);
            return items.Select(a => Map(a, mine: mine.SingleOrDefault(s => s.AssignmentId == a.Id), forStudent: true)).ToList();
        }
        var counts = await _db.AssignmentSubmissions.AsNoTracking().Where(s => ids.Contains(s.AssignmentId) &&
                _db.Enrollments.Any(e => e.CourseId == courseId && e.StudentId == s.StudentId))
            .GroupBy(s => s.AssignmentId).Select(g => new { g.Key, Submitted = g.Count(), Graded = g.Count(s => s.Grade != null) }).ToListAsync(ct);
        var students = await _db.Enrollments.CountAsync(e => e.CourseId == courseId, ct);
        return items.Select(a =>
        {
            var c = counts.SingleOrDefault(x => x.Key == a.Id);
            return Map(a, c?.Submitted ?? 0, c?.Graded ?? 0, students);
        }).ToList();
    }

    public async Task<AssignmentDto> GetAsync(int assignmentId, int userId, string role, CancellationToken ct)
    {
        var a = await _db.Assignments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == assignmentId, ct) ?? throw new AppException(404, "Không tìm thấy bài tập");
        await _courses.RequireMemberAsync(a.CourseId, userId, role, ct);
        if (role != Roles.Student) return (await ListAsync(a.CourseId, userId, role, ct)).Single(x => x.Id == assignmentId);
        await RequireTopicOpenAsync(a, userId, 403, ct);
        var mine = await _db.AssignmentSubmissions.AsNoTracking().Include(s => s.Files).Include(s => s.Student)
            .SingleOrDefaultAsync(s => s.AssignmentId == assignmentId && s.StudentId == userId, ct);
        return Map(a, mine: mine, forStudent: true);
    }

    public async Task<AssignmentDto> CreateAsync(int lecturerId, AssignmentRequest request, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(request.CourseId, lecturerId, ct);
        Validate(request);
        await RequireTopicAsync(request.CourseId, request.TopicId, ct);
        var a = new Assignment { CourseId = request.CourseId, CreatedAt = Now };
        Apply(a, request);
        _db.Assignments.Add(a);
        await _db.SaveChangesAsync(ct);
        await Notifier.ForCourseStudentsAsync(_db, a.CourseId, NotificationType.Assignment, a.Id,
            $"Bài tập mới: {a.Title} – hạn nộp {VietnamTime.FromUtc(a.DueAt):HH:mm dd/MM}", Now, ct, a.TopicId);
        await _db.SaveChangesAsync(ct);
        return Map(a);
    }

    public async Task<AssignmentDto> UpdateAsync(int assignmentId, int lecturerId, AssignmentRequest request, CancellationToken ct)
    {
        var a = await LoadAsync(assignmentId, ct);
        await _courses.RequireOwnerAsync(a.CourseId, lecturerId, ct);
        if (request.CourseId != a.CourseId) throw new AppException(400, "Không chuyển bài tập sang khóa học khác");
        Validate(request);
        await RequireTopicAsync(a.CourseId, request.TopicId, ct);
        var maxGraded = (await _db.AssignmentSubmissions.Where(s => s.AssignmentId == a.Id && s.Grade != null).Select(s => s.Grade).ToListAsync(ct)).Max();
        if (maxGraded is decimal g && request.MaxGrade < g)
            throw new AppException(409, "Đã có bài được chấm cao hơn điểm tối đa mới");
        Apply(a, request);
        await _db.SaveChangesAsync(ct);
        return Map(a);
    }

    public async Task DeleteAsync(int assignmentId, int lecturerId, CancellationToken ct)
    {
        var a = await LoadAsync(assignmentId, ct);
        await _courses.RequireOwnerAsync(a.CourseId, lecturerId, ct);
        if (await _db.AssignmentSubmissions.AnyAsync(s => s.AssignmentId == a.Id, ct))
            throw new AppException(409, "Bài tập đã có bài nộp, không xóa được để giữ kết quả của sinh viên");
        _db.GradeItems.RemoveRange(_db.GradeItems.Where(g => g.SourceType == GradeSource.Assignment && g.SourceId == a.Id));
        _db.Assignments.Remove(a);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<SubmissionDto> SubmitAsync(int assignmentId, int studentId, string? text, List<UploadedFile> files, CancellationToken ct)
    {
        var a = await LoadAsync(assignmentId, ct);
        await _courses.RequireMemberAsync(a.CourseId, studentId, Roles.Student, ct);
        var existing = await _db.AssignmentSubmissions.Include(s => s.Files).Include(s => s.Student)
            .SingleOrDefaultAsync(s => s.AssignmentId == a.Id && s.StudentId == studentId, ct);
        if (BlockedReason(a, existing) is string reason) throw new AppException(409, reason);
        await RequireTopicOpenAsync(a, studentId, 409, ct);
        text = text?.Trim() ?? "";
        files ??= [];
        if (!a.AllowText && text.Length > 0) throw new AppException(400, "Bài tập này không nhận nộp dạng văn bản");
        if (!a.AllowFile && files.Count > 0) throw new AppException(400, "Bài tập này không nhận nộp tệp");
        if (text.Length > 20000) throw new AppException(400, "Văn bản nộp tối đa 20000 ký tự");
        if (files.Count > a.MaxFiles) throw new AppException(400, $"Chỉ được nộp tối đa {a.MaxFiles} tệp");
        if (text.Length == 0 && files.Count == 0) throw new AppException(400, "Bài nộp cần có văn bản hoặc ít nhất một tệp");
        var names = new List<string>();
        foreach (var file in files)
        {
            var name = (file.FileName ?? "").Replace('\\', '/').Split('/').Last().Trim();
            if (name.Length is < 1 or > 180 || name.Any(char.IsControl) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new AppException(400, "Tên tệp không hợp lệ hoặc dài hơn 180 ký tự");
            if (file.Length <= 0 || file.Length > a.MaxBytes)
                throw new AppException(400, $"Tệp {name} phải từ 1 byte đến {a.MaxBytes} byte");
            if (!SubmissionFormats.Extensions.Contains(Path.GetExtension(name).ToLowerInvariant()))
                throw new AppException(400, $"Định dạng {Path.GetExtension(name)} không được hỗ trợ");
            names.Add(name);
        }
        var saved = new List<SubmissionFile>();
        try
        {
            for (var i = 0; i < files.Count; i++)
            {
                var stored = await _storage.SaveAsync(files[i].Content, names[i], a.MaxBytes, ct);
                saved.Add(new SubmissionFile { OriginalName = names[i], StoredName = stored.StoredName, SizeBytes = stored.SizeBytes, ContentType = stored.ContentType });
            }
        }
        catch (InvalidDataException ex)
        {
            foreach (var f in saved) _storage.Delete(f.StoredName);
            throw new AppException(400, ex.Message);
        }
        catch (IOException)
        {
            foreach (var f in saved) _storage.Delete(f.StoredName);
            throw new AppException(503, "Không lưu được tệp bài nộp; hãy thử lại");
        }
        var now = Now;
        var submission = existing ?? new AssignmentSubmission { AssignmentId = a.Id, StudentId = studentId };
        var oldFiles = existing?.Files.ToList() ?? new List<SubmissionFile>();
        // Nộp lại khi còn hạn: thay toàn bộ bài cũ, giống Moodle "Edit submission".
        if (existing is not null) _db.SubmissionFiles.RemoveRange(oldFiles);
        submission.Text = text;
        submission.SubmittedAt = now;
        submission.Status = now > Utc(a.DueAt)!.Value ? SubmissionStatus.Late : SubmissionStatus.Submitted;
        foreach (var f in saved) submission.Files.Add(f);
        if (existing is null) _db.AssignmentSubmissions.Add(submission);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex))
        {
            foreach (var f in saved) _storage.Delete(f.StoredName);
            throw new AppException(409, "Bài nộp vừa được gửi ở cửa sổ khác; hãy tải lại trang");
        }
        foreach (var f in oldFiles) _storage.Delete(f.StoredName);
        if (submission.Student is null) await _db.Entry(submission).Reference(s => s.Student).LoadAsync(ct);
        return MapSubmission(submission);
    }

    public async Task RemoveSubmissionAsync(int assignmentId, int studentId, CancellationToken ct)
    {
        var a = await LoadAsync(assignmentId, ct);
        await _courses.RequireMemberAsync(a.CourseId, studentId, Roles.Student, ct);
        var existing = await _db.AssignmentSubmissions.Include(s => s.Files)
            .SingleOrDefaultAsync(s => s.AssignmentId == a.Id && s.StudentId == studentId, ct) ?? throw new AppException(404, "Chưa có bài nộp");
        if (BlockedReason(a, existing) is string reason) throw new AppException(409, reason);
        await RequireTopicOpenAsync(a, studentId, 409, ct);
        var files = existing.Files.ToList();
        _db.SubmissionFiles.RemoveRange(files);
        _db.AssignmentSubmissions.Remove(existing);
        await _db.SaveChangesAsync(ct);
        foreach (var f in files) _storage.Delete(f.StoredName);
    }

    public async Task<List<GradingRowDto>> GradingTableAsync(int assignmentId, int lecturerId, CancellationToken ct)
    {
        var a = await LoadAsync(assignmentId, ct);
        await _courses.RequireOwnerAsync(a.CourseId, lecturerId, ct);
        var students = await _db.Enrollments.AsNoTracking().Where(e => e.CourseId == a.CourseId)
            .OrderBy(e => e.Student.FullName).ThenBy(e => e.StudentId).Select(e => e.Student).ToListAsync(ct);
        var submissions = await _db.AssignmentSubmissions.AsNoTracking().Include(s => s.Files).Include(s => s.Student)
            .Where(s => s.AssignmentId == a.Id).ToListAsync(ct);
        return students.Select(st => new GradingRowDto(st.Id, st.FullName, st.Username, st.Email,
            submissions.SingleOrDefault(s => s.StudentId == st.Id) is { } s ? MapSubmission(s) : null)).ToList();
    }

    public async Task<SubmissionDto> GradeAsync(int submissionId, int lecturerId, GradeRequest request, CancellationToken ct)
    {
        var s = await _db.AssignmentSubmissions.Include(x => x.Assignment).Include(x => x.Files).Include(x => x.Student)
            .SingleOrDefaultAsync(x => x.Id == submissionId, ct) ?? throw new AppException(404, "Không tìm thấy bài nộp");
        await _courses.RequireOwnerAsync(s.Assignment.CourseId, lecturerId, ct);
        if (request.Grade is decimal g && (g < 0 || g > s.Assignment.MaxGrade))
            throw new AppException(400, $"Điểm từ 0 đến {s.Assignment.MaxGrade}");
        if ((request.Feedback?.Length ?? 0) > 5000) throw new AppException(400, "Nhận xét tối đa 5000 ký tự");
        s.Grade = request.Grade is decimal grade ? Math.Round(grade, 2, MidpointRounding.AwayFromZero) : null;
        s.Feedback = request.Feedback?.Trim() ?? "";
        s.GradedAt = s.Grade is null && s.Feedback.Length == 0 ? null : Now;
        s.GradedById = s.GradedAt is null ? null : lecturerId;
        if (s.Grade is decimal given)
            Notifier.ForUser(_db, s.StudentId, s.Assignment.CourseId, NotificationType.Graded, s.AssignmentId,
                $"Bài tập \"{s.Assignment.Title}\" đã có điểm: {given:0.##}/{s.Assignment.MaxGrade:0.##}", Now);
        await _db.SaveChangesAsync(ct);
        return MapSubmission(s);
    }

    public async Task<FileDownload> DownloadFileAsync(int fileId, int userId, string role, CancellationToken ct)
    {
        var f = await _db.SubmissionFiles.AsNoTracking().Include(x => x.Submission).ThenInclude(s => s.Assignment)
            .SingleOrDefaultAsync(x => x.Id == fileId, ct) ?? throw new AppException(404, "Không tìm thấy tệp");
        var owner = role == Roles.Student && f.Submission.StudentId == userId;
        var teaches = role == Roles.Lecturer && await _db.Courses.AnyAsync(c => c.Id == f.Submission.Assignment.CourseId && c.LecturerId == userId, ct);
        if (!owner && !teaches) throw new AppException(403, "Không có quyền tải tệp bài nộp");
        try { return new(_storage.OpenRead(f.StoredName), f.ContentType, f.OriginalName); }
        catch (FileNotFoundException) { throw new AppException(404, "Tệp bài nộp không còn trên máy chủ"); }
    }

    public async Task<FileDownload> DownloadAllAsync(int assignmentId, int lecturerId, CancellationToken ct)
    {
        var a = await LoadAsync(assignmentId, ct);
        await _courses.RequireOwnerAsync(a.CourseId, lecturerId, ct);
        var submissions = await _db.AssignmentSubmissions.AsNoTracking().Include(s => s.Files).Include(s => s.Student)
            .Where(s => s.AssignmentId == a.Id).OrderBy(s => s.Student.Username).ToListAsync(ct);
        if (submissions.Count == 0) throw new AppException(404, "Chưa có bài nộp nào");
        var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var s in submissions)
            {
                var folder = Safe($"{s.Student.Username}_{s.Student.FullName}");
                if (s.Text.Length > 0)
                {
                    var entry = zip.CreateEntry($"{folder}/bai_lam_van_ban.txt");
                    await using var writer = new StreamWriter(entry.Open());
                    await writer.WriteAsync(s.Text);
                }
                foreach (var f in s.Files.OrderBy(x => x.Id))
                {
                    var entry = zip.CreateEntry($"{folder}/{f.Id}_{Safe(f.OriginalName)}");
                    await using var target = entry.Open();
                    try
                    {
                        await using var source = _storage.OpenRead(f.StoredName);
                        await source.CopyToAsync(target, ct);
                    }
                    catch (FileNotFoundException) { /* Bỏ qua tệp đã mất trên đĩa; các bài khác vẫn được tải. */ }
                }
            }
        }
        buffer.Position = 0;
        return new(buffer, "application/zip", $"bai_nop_{a.Id}.zip");
    }

    private static string Safe(string value)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(new[] { '/', '\\', ':' }).ToHashSet();
        var cleaned = new string(value.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray()).Trim();
        return cleaned.Length == 0 ? "khong_ten" : cleaned.Length > 100 ? cleaned[..100] : cleaned;
    }
}
