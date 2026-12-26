namespace LMS.CoreApplicationServices.ForumModule.Dtos;
public record ThreadCreateRequest(string Title, string Body);
public record PostCreateRequest(string Body);
public record HideRequest(bool IsHidden);
public record ForumPostDto(int Id, int AuthorId, string AuthorName, string AuthorRole, string Body, bool IsHidden, DateTime CreatedAt);
public record ForumThreadDto(int Id, int CourseId, string Title, int AuthorId, string AuthorName, bool IsHidden, DateTime CreatedAt,
    DateTime LastPostAt, int ReplyCount);
public record ForumThreadDetailDto(ForumThreadDto Thread, List<ForumPostDto> Posts);
