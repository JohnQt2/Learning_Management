namespace LMS.CoreApplicationServices.AnnouncementModule.Dtos;
public record AnnouncementRequest(string Title, string Body, bool IsPinned = false);
public record AnnouncementDto(int Id, int CourseId, string CourseCode, string Title, string Body, bool IsPinned, DateTime CreatedAt, string AuthorName);
