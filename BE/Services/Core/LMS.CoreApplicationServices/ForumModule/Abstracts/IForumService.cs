using LMS.CoreApplicationServices.ForumModule.Dtos;

namespace LMS.CoreApplicationServices.ForumModule.Abstracts;

/// <summary>UC14 (FR28): diễn đàn theo khóa học; thành viên tạo chủ đề và trả lời, giảng viên ẩn bài vi phạm.</summary>
public interface IForumService
{
    Task<List<ForumThreadDto>> ListAsync(int courseId, int userId, string role, CancellationToken ct);
    Task<ForumThreadDetailDto> GetAsync(int threadId, int userId, string role, CancellationToken ct);
    Task<ForumThreadDetailDto> CreateThreadAsync(int courseId, int userId, string role, ThreadCreateRequest request, CancellationToken ct);
    Task<ForumPostDto> ReplyAsync(int threadId, int userId, string role, PostCreateRequest request, CancellationToken ct);
    Task<ForumThreadDto> HideThreadAsync(int threadId, int lecturerId, HideRequest request, CancellationToken ct);
    Task<ForumPostDto> HidePostAsync(int postId, int lecturerId, HideRequest request, CancellationToken ct);
}
