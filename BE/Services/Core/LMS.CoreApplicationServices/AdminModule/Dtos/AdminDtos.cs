namespace LMS.CoreApplicationServices.AdminModule.Dtos;
public record CreateLecturerRequest(string Username, string FullName, string Password, string? Email = null);
public record LockRequest(bool IsLocked);
/// <summary>Mật khẩu tạm chỉ trả về một lần; Admin chuyển riêng cho người dùng, người dùng đổi lại sau khi đăng nhập.</summary>
public record ResetPasswordResponse(int UserId, string Username, string TemporaryPassword);
public record UserDto(int Id, string Username, string FullName, string Role, bool IsLocked,
    string? Email = null, DateTime? CreatedAt = null);
