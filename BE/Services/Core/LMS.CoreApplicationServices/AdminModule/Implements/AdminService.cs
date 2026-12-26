using LMS.Core.Infrastructure.Persistence;
using LMS.Core.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using LMS.CoreApplicationServices.AdminModule.Dtos;
using LMS.CoreApplicationServices.Common;
using Microsoft.EntityFrameworkCore;
using LMS.Constants;
using LMS.CoreApplicationServices.AdminModule.Abstracts;
using System.Security.Cryptography;

namespace LMS.CoreApplicationServices.AdminModule.Implements;
public sealed class AdminService : IAdminService
{
    private readonly LmsDbContext _db;
    private readonly IPasswordHasher<User> _hasher;
    public AdminService(LmsDbContext db, IPasswordHasher<User> hasher) { _db = db; _hasher = hasher; }
    public Task<object> ListAsync(int page, int pageSize, CancellationToken ct)
        => ListAsync(page, pageSize, null, null, null, ct);

    public async Task<object> ListAsync(int page, int pageSize, string? search, string? role, bool? isLocked, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 1000000); pageSize = Math.Clamp(pageSize, 1, 100);
        var term = search?.Trim().ToLowerInvariant() ?? "";
        if (term.Length > 150) throw new AppException(400, "Từ khóa tìm kiếm tối đa 150 ký tự");
        role = role?.Trim();
        if (!string.IsNullOrEmpty(role) && !Roles.IsValid(role))
            throw new AppException(400, "Vai trò phải là Admin, Lecturer hoặc Student");
        IQueryable<User> query = _db.Users.AsNoTracking();
        if (term.Length > 0) query = query.Where(u => u.Username.ToLower().Contains(term) ||
            u.FullName.ToLower().Contains(term) || (u.Email != null && u.Email.ToLower().Contains(term)));
        if (!string.IsNullOrEmpty(role)) query = query.Where(u => u.Role == role);
        if (isLocked.HasValue) query = query.Where(u => u.IsLocked == isLocked.Value);
        return new { Total = await query.CountAsync(ct), Items = await query.OrderBy(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new UserDto(u.Id, u.Username, u.FullName, u.Role, u.IsLocked, u.Email, u.CreatedAt)).ToListAsync(ct), Page = page, PageSize = pageSize };
    }
    public async Task<UserDto> GetAsync(int userId, CancellationToken ct)
        => await _db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new UserDto(u.Id, u.Username, u.FullName, u.Role, u.IsLocked, u.Email, u.CreatedAt)).SingleOrDefaultAsync(ct)
            ?? throw new AppException(404, "User không tồn tại");
    public async Task<UserDto> LockAsync(int targetId, int actorId, LockRequest request, CancellationToken ct)
    {
        if (targetId == actorId && request.IsLocked) throw new AppException(400, "Admin không được tự khóa chính mình");
        var user = await _db.Users.FindAsync(new object[] { targetId }, ct) ?? throw new AppException(404, "User không tồn tại");
        if (user.IsLocked != request.IsLocked)
        {
            user.IsLocked = request.IsLocked;
            user.SecurityVersion++;
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException) { throw new AppException(409, "Tài khoản vừa thay đổi; hãy tải lại danh sách"); }
        }
        return new(user.Id, user.Username, user.FullName, user.Role, user.IsLocked, user.Email, user.CreatedAt);
    }
    public async Task<UserDto> CreateLecturerAsync(CreateLecturerRequest request, CancellationToken ct)
    {
        var username = request.Username?.Trim().ToLowerInvariant() ?? "";
        var name = request.FullName?.Trim() ?? "";
        if (username.Length is < 3 or > 40 || !System.Text.RegularExpressions.Regex.IsMatch(username, @"^[a-z0-9_.-]+$") || name.Length is < 2 or > 100)
            throw new AppException(400, "Thông tin tài khoản không hợp lệ");
        if (request.Password == null || request.Password.Length is < 8 or > 128)
            throw new AppException(400, "Mật khẩu cần từ 8-128 ký tự");
        if (await _db.Users.AnyAsync(u => u.Username == username, ct))
            throw new AppException(409, "Username đã tồn tại");
        var email = ProfileValidation.NormalizeEmail(request.Email);
        var u = new User { Username = username, FullName = name, Role = Roles.Lecturer, Email = email };
        u.PasswordHash = _hasher.HashPassword(u, request.Password);
        _db.Users.Add(u);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex))
        {
            _db.Entry(u).State = EntityState.Detached;
            throw new AppException(409, "Username đã tồn tại");
        }
        return new(u.Id, u.Username, u.FullName, u.Role, u.IsLocked, u.Email, u.CreatedAt);
    }
    public async Task<ResetPasswordResponse> ResetPasswordAsync(int targetId, int actorId, CancellationToken ct)
    {
        // Hệ thống chưa gửi email nên Admin đặt mật khẩu tạm thay cho chức năng quên mật khẩu.
        if (targetId == actorId) throw new AppException(400, "Admin đổi mật khẩu của chính mình ở trang Tài khoản");
        var user = await _db.Users.FindAsync(new object[] { targetId }, ct) ?? throw new AppException(404, "User không tồn tại");
        var temporaryPassword = TemporaryPassword();
        user.PasswordHash = _hasher.HashPassword(user, temporaryPassword);
        // Tăng SecurityVersion để mọi phiên đăng nhập cũ của tài khoản này hết hiệu lực.
        user.SecurityVersion++;
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new AppException(409, "Tài khoản vừa thay đổi; hãy tải lại danh sách"); }
        return new(user.Id, user.Username, temporaryPassword);
    }
    private static (string Username, string Name, string? Email, string Role) ValidateNew(CreateUserRequest request)
    {
        var username = request.Username?.Trim().ToLowerInvariant() ?? "";
        var name = request.FullName?.Trim() ?? "";
        if (username.Length is < 3 or > 40 || !System.Text.RegularExpressions.Regex.IsMatch(username, @"^[a-z0-9_.-]+$"))
            throw new AppException(400, "Username cần 3–40 ký tự a-z, 0-9, dấu chấm, gạch dưới, gạch ngang");
        if (name.Length is < 2 or > 100) throw new AppException(400, "Họ tên cần 2–100 ký tự");
        if (request.Role is not (Roles.Student or Roles.Lecturer)) throw new AppException(400, "Vai trò chỉ nhận Student hoặc Lecturer");
        if (request.Password is { } p && p.Length is < 8 or > 128) throw new AppException(400, "Mật khẩu cần từ 8-128 ký tự");
        return (username, name, ProfileValidation.NormalizeEmail(request.Email), request.Role);
    }
    public async Task<CreatedUserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct)
    {
        var (username, name, email, role) = ValidateNew(request);
        if (await _db.Users.AnyAsync(u => u.Username == username, ct)) throw new AppException(409, "Username đã tồn tại");
        var password = string.IsNullOrEmpty(request.Password) ? TemporaryPassword() : request.Password;
        var u = new User { Username = username, FullName = name, Role = role, Email = email };
        u.PasswordHash = _hasher.HashPassword(u, password);
        _db.Users.Add(u);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex))
        {
            _db.Entry(u).State = EntityState.Detached;
            throw new AppException(409, "Username đã tồn tại");
        }
        return new(new(u.Id, u.Username, u.FullName, u.Role, u.IsLocked, u.Email, u.CreatedAt),
            string.IsNullOrEmpty(request.Password) ? password : null);
    }
    public async Task<List<ImportUserRow>> ImportUsersAsync(ImportUsersRequest request, CancellationToken ct)
    {
        var rows = request.Users ?? new List<CreateUserRequest>();
        if (rows.Count is < 1 or > 500) throw new AppException(400, "Mỗi lần nhập từ 1 đến 500 tài khoản");
        var result = new List<ImportUserRow>();
        var existing = (await _db.Users.Select(u => u.Username).ToListAsync(ct)).ToHashSet();
        var created = new List<(int Row, User User, string? Temp)>();
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            try
            {
                if (row is null) throw new AppException(400, "Dòng trống");
                var (username, name, email, role) = ValidateNew(row);
                if (!existing.Add(username)) { result.Add(new(i + 1, username, "Exists", "Username đã tồn tại")); continue; }
                var password = string.IsNullOrEmpty(row.Password) ? TemporaryPassword() : row.Password;
                var u = new User { Username = username, FullName = name, Role = role, Email = email };
                u.PasswordHash = _hasher.HashPassword(u, password);
                _db.Users.Add(u);
                created.Add((i + 1, u, string.IsNullOrEmpty(row.Password) ? password : null));
            }
            catch (AppException ex) { result.Add(new(i + 1, row?.Username?.Trim() ?? "", "Invalid", ex.Message)); }
        }
        await _db.SaveChangesAsync(ct);
        result.AddRange(created.Select(c => new ImportUserRow(c.Row, c.User.Username, "Created",
            c.User.Role == Roles.Lecturer ? "Đã tạo giảng viên" : "Đã tạo sinh viên", c.Temp)));
        return result.OrderBy(r => r.Row).ToList();
    }
    private static string TemporaryPassword()
    {
        // 12 ký tự, bỏ các ký tự dễ nhầm (0/O, 1/l/I); luôn có chữ thường, chữ hoa và chữ số.
        const string lower = "abcdefghijkmnpqrstuvwxyz", upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", digits = "23456789";
        const string all = lower + upper + digits;
        var chars = new char[12];
        chars[0] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[1] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        for (var i = 3; i < chars.Length; i++) chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        RandomNumberGenerator.Shuffle(chars.AsSpan());
        return new string(chars);
    }
}
