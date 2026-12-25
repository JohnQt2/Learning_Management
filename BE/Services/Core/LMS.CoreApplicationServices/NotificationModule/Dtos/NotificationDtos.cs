namespace LMS.CoreApplicationServices.NotificationModule.Dtos;
public record NotificationDto(int Id, string Type, int? CourseId, int? RefId, string Message, DateTime CreatedAt, bool IsRead);
public record NotificationListDto(int UnreadCount, List<NotificationDto> Items);
/// <summary>Ids null hoặc rỗng = đánh dấu đã đọc tất cả.</summary>
public record MarkReadRequest(List<int>? Ids);
