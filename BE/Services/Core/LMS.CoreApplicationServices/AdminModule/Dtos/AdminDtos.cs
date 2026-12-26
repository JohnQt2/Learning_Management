namespace LMS.CoreApplicationServices.AdminModule.Dtos;
public record CreateLecturerRequest(string Username, string FullName, string Password, string? Email = null);
public record LockRequest(bool IsLocked);
/// <summary>Mật khẩu tạm chỉ trả về một lần; Admin chuyển riêng cho người dùng, người dùng đổi lại sau khi đăng nhập.</summary>
public record ResetPasswordResponse(int UserId, string Username, string TemporaryPassword);
public record UserDto(int Id, string Username, string FullName, string Role, bool IsLocked,
    string? Email = null, DateTime? CreatedAt = null, bool MustChangePassword = false, DateTime? LastLoginAt = null);
/// <summary>Tài khoản do quản trị viên cấp: Role Student hoặc Lecturer; Password để trống thì hệ thống sinh mật khẩu tạm.</summary>
/// <summary>MustChangePassword null: bắt đổi khi hệ thống sinh mật khẩu tạm, không bắt khi admin tự đặt mật khẩu.</summary>
public record CreateUserRequest(string Username, string FullName, string Role, string? Password = null, string? Email = null,
    bool? MustChangePassword = null);
/// <summary>Sửa tài khoản: họ tên, email, vai trò (chỉ Student/Lecturer).</summary>
public record UpdateUserRequest(string FullName, string? Email, string Role);
/// <summary>Action: lock | unlock | reset-password. Tối đa 200 tài khoản mỗi lần.</summary>
public record BulkUserRequest(List<int> UserIds, string Action);
/// <summary>Status: Done | Skipped | NotFound. TemporaryPassword chỉ có khi đặt lại mật khẩu.</summary>
public record BulkUserRow(int UserId, string Username, string Status, string Message, string? TemporaryPassword = null);
public record CreatedUserDto(UserDto User, string? TemporaryPassword);
public record ImportUsersRequest(List<CreateUserRequest> Users);
/// <summary>Status: Created | Exists | Invalid. TemporaryPassword chỉ trả một lần cho tài khoản mới tạo không kèm mật khẩu.</summary>
public record ImportUserRow(int Row, string Username, string Status, string Message, string? TemporaryPassword = null);
