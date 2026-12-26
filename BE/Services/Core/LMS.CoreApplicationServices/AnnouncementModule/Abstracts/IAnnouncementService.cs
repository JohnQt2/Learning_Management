using LMS.CoreApplicationServices.AnnouncementModule.Dtos;

namespace LMS.CoreApplicationServices.AnnouncementModule.Abstracts;

/// <summary>UC11: thông báo khóa học một chiều (giảng viên đăng, sinh viên chỉ xem), có ghim.</summary>
public interface IAnnouncementService
{
    Task<List<AnnouncementDto>> ListAsync(int courseId, int userId, string role, CancellationToken ct);
    Task<AnnouncementDto> CreateAsync(int courseId, int lecturerId, AnnouncementRequest request, CancellationToken ct);
    Task<AnnouncementDto> UpdateAsync(int announcementId, int lecturerId, AnnouncementRequest request, CancellationToken ct);
    Task DeleteAsync(int announcementId, int lecturerId, CancellationToken ct);
}
