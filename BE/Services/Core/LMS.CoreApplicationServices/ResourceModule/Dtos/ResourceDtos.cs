namespace LMS.CoreApplicationServices.ResourceModule.Dtos;
public record CourseResourceRequest(int TopicId, string Title, string Url, string? Description = null);
/// <summary>EmbedUrl chỉ có với video YouTube (dùng youtube-nocookie.com để nhúng trong trang chủ đề).</summary>
public record CourseResourceDto(int Id, int CourseId, int TopicId, string Kind, string Title, string Url, string Description, string? EmbedUrl, DateTime CreatedAt);
