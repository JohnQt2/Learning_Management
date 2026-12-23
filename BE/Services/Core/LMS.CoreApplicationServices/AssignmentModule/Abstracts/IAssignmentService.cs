using LMS.CoreApplicationServices.AssignmentModule.Dtos;

namespace LMS.CoreApplicationServices.AssignmentModule.Abstracts;

/// <summary>UC12, UC13: giảng viên giao bài tập, sinh viên nộp tệp/văn bản, giảng viên chấm, nhận xét và tải toàn bộ bài nộp.</summary>
public interface IAssignmentService
{
    Task<List<AssignmentDto>> ListAsync(int courseId, int userId, string role, CancellationToken ct);
    Task<AssignmentDto> GetAsync(int assignmentId, int userId, string role, CancellationToken ct);
    Task<AssignmentDto> CreateAsync(int lecturerId, AssignmentRequest request, CancellationToken ct);
    Task<AssignmentDto> UpdateAsync(int assignmentId, int lecturerId, AssignmentRequest request, CancellationToken ct);
    Task DeleteAsync(int assignmentId, int lecturerId, CancellationToken ct);
    Task<SubmissionDto> SubmitAsync(int assignmentId, int studentId, string? text, List<UploadedFile> files, CancellationToken ct);
    Task RemoveSubmissionAsync(int assignmentId, int studentId, CancellationToken ct);
    Task<List<GradingRowDto>> GradingTableAsync(int assignmentId, int lecturerId, CancellationToken ct);
    Task<SubmissionDto> GradeAsync(int submissionId, int lecturerId, GradeRequest request, CancellationToken ct);
    Task<FileDownload> DownloadFileAsync(int fileId, int userId, string role, CancellationToken ct);
    Task<FileDownload> DownloadAllAsync(int assignmentId, int lecturerId, CancellationToken ct);
}
