using LMS.CoreApplicationServices.AdminModule.Dtos;

namespace LMS.CoreApplicationServices.AdminModule.Abstracts;

/// <summary>Quản trị tài khoản: danh sách có lọc, tạo giảng viên, khóa/mở khóa.</summary>
public interface IAdminService
{
    Task<object> ListAsync(int page, int pageSize, CancellationToken ct);
    Task<object> ListAsync(int page, int pageSize, string? search, string? role, bool? isLocked, CancellationToken ct);
    Task<UserDto> GetAsync(int userId, CancellationToken ct);
    Task<UserDto> LockAsync(int targetId, int actorId, LockRequest request, CancellationToken ct);
    Task<UserDto> CreateLecturerAsync(CreateLecturerRequest request, CancellationToken ct);
    Task<ResetPasswordResponse> ResetPasswordAsync(int targetId, int actorId, CancellationToken ct);
    Task<CreatedUserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct);
    Task<List<ImportUserRow>> ImportUsersAsync(ImportUsersRequest request, CancellationToken ct);
}
