namespace LMS.CoreApplicationServices.AssignmentModule.Dtos;
/// <summary>Thời gian theo UTC. CutoffAt null: sau hạn nộp vẫn nhận bài nhưng đánh dấu nộp muộn.</summary>
public record AssignmentRequest(int CourseId, int? TopicId, string Title, string? Description, DateTime? AllowFrom, DateTime DueAt,
    DateTime? CutoffAt, bool AllowFile = true, bool AllowText = false, int MaxFiles = 1, long MaxBytes = 5_000_000, decimal MaxGrade = 10m);
public record SubmissionFileDto(int Id, string OriginalName, long SizeBytes, string ContentType);
public record SubmissionDto(int Id, int AssignmentId, int StudentId, string StudentName, string Username, string Text, string Status,
    DateTime SubmittedAt, decimal? Grade, string Feedback, DateTime? GradedAt, List<SubmissionFileDto> Files);
public record AssignmentDto(int Id, int CourseId, int? TopicId, string Title, string Description, DateTime? AllowFrom, DateTime DueAt,
    DateTime? CutoffAt, bool AllowFile, bool AllowText, int MaxFiles, long MaxBytes, decimal MaxGrade, DateTime CreatedAt,
    int SubmittedCount = 0, int GradedCount = 0, int StudentCount = 0, SubmissionDto? MySubmission = null, bool CanSubmit = false, string? SubmitBlockedReason = null);
/// <summary>Một dòng trong bảng chấm (giống Moodle "View all submissions"): cả sinh viên chưa nộp.</summary>
public record GradingRowDto(int StudentId, string StudentName, string Username, string? Email, SubmissionDto? Submission);
public record GradeRequest(decimal? Grade, string? Feedback);
public record UploadedFile(Stream Content, string FileName, long Length);
public record FileDownload(Stream Stream, string ContentType, string Name);
