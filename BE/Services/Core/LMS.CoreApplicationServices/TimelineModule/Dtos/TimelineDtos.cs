using LMS.CoreApplicationServices.AnnouncementModule.Dtos;

namespace LMS.CoreApplicationServices.TimelineModule.Dtos;
/// <summary>Kind: Assignment | QuizOpen | QuizClose | Grading. Done = sinh viên đã nộp / giảng viên đã chấm hết.</summary>
public record TimelineItemDto(string Kind, int CourseId, string CourseCode, int RefId, string Title, DateTime When, string Label, bool Done, bool Overdue);
public record TimelineDto(DateTime ServerTime, List<TimelineItemDto> Items, List<AnnouncementDto> Announcements);
