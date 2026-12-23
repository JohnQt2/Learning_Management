using LMS.CoreApplicationServices.GradebookModule.Dtos;

namespace LMS.CoreApplicationServices.GradebookModule.Abstracts;

/// <summary>UC16: sổ điểm khóa học gồm Quiz và bài tập, trọng số, điểm tổng và xuất Excel.</summary>
public interface IGradebookService
{
    Task<GradebookDto> GetAsync(int courseId, int userId, string role, CancellationToken ct);
    Task<GradebookDto> SetWeightsAsync(int courseId, int lecturerId, GradeWeightsRequest request, CancellationToken ct);
    Task<(byte[] Content, string FileName)> ExportAsync(int courseId, int lecturerId, CancellationToken ct);
}
