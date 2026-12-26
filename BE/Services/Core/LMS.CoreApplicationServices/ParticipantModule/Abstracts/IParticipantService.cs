using LMS.CoreApplicationServices.ParticipantModule.Dtos;
namespace LMS.CoreApplicationServices.ParticipantModule.Abstracts;
public interface IParticipantService
{
    Task RecordAccessAsync(int courseId, int userId, string role, CancellationToken ct);
    Task<ParticipantListDto> ListAsync(int courseId, int userId, string role, CancellationToken ct);
    Task DeleteTopicAsync(int courseId, int topicId, int lecturerId, CancellationToken ct);
    Task SetQuizTopicAsync(int quizId, int lecturerId, QuizTopicRequest request, CancellationToken ct);
}
