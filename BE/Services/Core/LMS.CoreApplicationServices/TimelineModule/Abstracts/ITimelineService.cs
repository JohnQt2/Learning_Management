using LMS.CoreApplicationServices.TimelineModule.Dtos;

namespace LMS.CoreApplicationServices.TimelineModule.Abstracts;

/// <summary>UC17: Timeline trên Dashboard (giống Moodle): bài tập sắp đến hạn, Quiz sắp mở/đóng, bài chờ chấm và thông báo mới.</summary>
public interface ITimelineService
{
    Task<TimelineDto> MineAsync(int userId, string role, CancellationToken ct);
}
