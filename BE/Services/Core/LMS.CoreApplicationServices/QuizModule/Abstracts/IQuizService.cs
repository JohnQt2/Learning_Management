using LMS.CoreApplicationServices.QuizModule.Dtos;

namespace LMS.CoreApplicationServices.QuizModule.Abstracts;

/// <summary>UC07, UC08, UC15: soạn, cấu hình và phát hành Quiz; sinh viên làm bài (nhiều lượt, có giới hạn thời gian), nộp và được chấm điểm.</summary>
public interface IQuizService
{
    Task<List<QuizDto>> ListAsync(int courseId, int userId, string role, CancellationToken ct);
    Task<QuizAuthoringDto> AuthoringAsync(int quizId, int lecturerId, CancellationToken ct);
    Task<QuizDto> CreateAsync(int lecturerId, QuizCreateRequest request, CancellationToken ct);
    Task<QuizDto> UpdateAsync(int quizId, int lecturerId, QuizUpdateRequest request, CancellationToken ct);
    Task<QuizDto> UpdateSettingsAsync(int quizId, int lecturerId, QuizSettingsRequest request, CancellationToken ct);
    Task<QuizDto> PublishAsync(int quizId, int lecturerId, QuizPublishRequest request, CancellationToken ct);
    Task<QuizDto> CloseAsync(int quizId, int lecturerId, CancellationToken ct);
    Task<QuizTakeDto> TakeAsync(int quizId, int studentId, CancellationToken ct);
    Task<QuizTakeDto> StartAsync(int quizId, int studentId, CancellationToken ct);
    Task<SubmitResponse> SubmitAsync(int quizId, int studentId, SubmitRequest request, CancellationToken ct);
    Task<QuizStatisticsDto> StatisticsAsync(int quizId, int lecturerId, CancellationToken ct);
}
