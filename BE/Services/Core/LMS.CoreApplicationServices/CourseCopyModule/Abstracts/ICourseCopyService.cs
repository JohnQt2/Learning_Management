using LMS.CoreApplicationServices.CourseModule.Dtos;

namespace LMS.CoreApplicationServices.CourseCopyModule.Abstracts;

/// <summary>UC23 (FR38): sao chép nội dung khóa học (chủ đề, học liệu, liên kết, câu hỏi, Quiz, bài tập) sang khóa khác của cùng giảng viên,
/// không mang dữ liệu sinh viên (NFR16). Quiz sao chép ở trạng thái Draft.</summary>
public interface ICourseCopyService
{
    Task<CourseCopyResult> CopyAsync(int sourceCourseId, int lecturerId, CourseCopyRequest request, CancellationToken ct);
}
