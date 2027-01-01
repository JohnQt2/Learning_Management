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

    private IQueryable<User> Filter(string? search, string? role, bool? isLocked)
    {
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
        return query;
    }

    public async Task<object> ListAsync(int page, int pageSize, string? search, string? role, bool? isLocked, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 1000000); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Filter(search, role, isLocked);
        return new { Total = await query.CountAsync(ct), Items = await query.OrderBy(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new UserDto(u.Id, u.Username, u.FullName, u.Role, u.IsLocked, u.Email, u.CreatedAt, u.MustChangePassword, u.LastLoginAt)).ToListAsync(ct), Page = page, PageSize = pageSize };
    }
    public async Task<UserDto> GetAsync(int userId, CancellationToken ct)
        => await _db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new UserDto(u.Id, u.Username, u.FullName, u.Role, u.IsLocked, u.Email, u.CreatedAt, u.MustChangePassword, u.LastLoginAt)).SingleOrDefaultAsync(ct)
            ?? throw new AppException(404, "User không tồn tại");
    public async Task<UserDto> LockAsync(int targetId, int actorId, LockRequest request, CancellationToken ct)
    {
        if (targetId == actorId && request.IsLocked) throw new AppException(400, "Admin không được tự khóa chính mình");
        var user = await _db.Users.FindAsync(new object[] { targetId }, ct) ?? throw new AppException(404, "User không tồn tại");
        if (user.IsLocked != request.IsLocked)
        {
            user.IsLocked = request.IsLocked;
            user.SecurityVersion++;
            AuditTrail.Add(_db, actorId, await ActorNameAsync(actorId, ct), request.IsLocked ? AuditAction.UserLock : AuditAction.UserUnlock,
                "User", user.Id, user.Username);
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException) { throw new AppException(409, "Tài khoản vừa thay đổi; hãy tải lại danh sách"); }
        }
        return Dto(user);
    }
    private static UserDto Dto(User u) => new(u.Id, u.Username, u.FullName, u.Role, u.IsLocked, u.Email, u.CreatedAt, u.MustChangePassword, u.LastLoginAt);
    private async Task<string> ActorNameAsync(int? actorId, CancellationToken ct)
        => actorId is int id ? AuditTrail.NameOf(await _db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct)) : "";
    public async Task<UserDto> CreateLecturerAsync(CreateLecturerRequest request, CancellationToken ct, int? actorId = null)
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
        await ProfileValidation.RequireEmailFreeAsync(_db, email, null, ct);
        var u = new User { Username = username, FullName = name, Role = Roles.Lecturer, Email = email };
        u.PasswordHash = _hasher.HashPassword(u, request.Password);
        _db.Users.Add(u);
        if (actorId is not null) AuditTrail.Add(_db, actorId, await ActorNameAsync(actorId, ct), AuditAction.UserCreate, "User", null, $"{username} ({Roles.Lecturer})");
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex))
        {
            _db.Entry(u).State = EntityState.Detached;
            throw new AppException(409, "Username đã tồn tại");
        }
        return Dto(u);
    }
    public async Task<ResetPasswordResponse> ResetPasswordAsync(int targetId, int actorId, CancellationToken ct)
    {
        // Hệ thống chưa gửi email nên Admin đặt mật khẩu tạm thay cho chức năng quên mật khẩu.
        if (targetId == actorId) throw new AppException(400, "Admin đổi mật khẩu của chính mình ở trang Tài khoản");
        var user = await _db.Users.FindAsync(new object[] { targetId }, ct) ?? throw new AppException(404, "User không tồn tại");
        var temporaryPassword = TemporaryPassword();
        user.PasswordHash = _hasher.HashPassword(user, temporaryPassword);
        // Tăng SecurityVersion để mọi phiên đăng nhập cũ của tài khoản này hết hiệu lực; bắt đổi mật khẩu khi đăng nhập lại.
        user.SecurityVersion++;
        user.MustChangePassword = true;
        AuditTrail.Add(_db, actorId, await ActorNameAsync(actorId, ct), AuditAction.UserResetPassword, "User", user.Id, user.Username);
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
    public async Task<CreatedUserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct, int? actorId = null)
    {
        var (username, name, email, role) = ValidateNew(request);
        if (await _db.Users.AnyAsync(u => u.Username == username, ct)) throw new AppException(409, "Username đã tồn tại");
        await ProfileValidation.RequireEmailFreeAsync(_db, email, null, ct);
        var generated = string.IsNullOrEmpty(request.Password);
        var password = generated ? TemporaryPassword() : request.Password!;
        var u = new User { Username = username, FullName = name, Role = role, Email = email,
            MustChangePassword = request.MustChangePassword ?? generated };
        u.PasswordHash = _hasher.HashPassword(u, password);
        _db.Users.Add(u);
        AuditTrail.Add(_db, actorId, await ActorNameAsync(actorId, ct), AuditAction.UserCreate, "User", null, $"{username} ({role})");
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex))
        {
            _db.Entry(u).State = EntityState.Detached;
            throw new AppException(409, "Username đã tồn tại");
        }
        return new(Dto(u), generated ? password : null);
    }
    public async Task<List<ImportUserRow>> ImportUsersAsync(ImportUsersRequest request, CancellationToken ct, int? actorId = null)
    {
        var rows = request.Users ?? new List<CreateUserRequest>();
        if (rows.Count is < 1 or > 500) throw new AppException(400, "Mỗi lần nhập từ 1 đến 500 tài khoản");
        var result = new List<ImportUserRow>();
        var existing = (await _db.Users.Select(u => u.Username).ToListAsync(ct)).ToHashSet();
        var emails = (await _db.Users.Where(u => u.Email != null).Select(u => u.Email!).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var created = new List<(int Row, User User, string? Temp)>();
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            try
            {
                if (row is null) throw new AppException(400, "Dòng trống");
                var (username, name, email, role) = ValidateNew(row);
                if (existing.Contains(username)) { result.Add(new(i + 1, username, "Exists", "Username đã tồn tại")); continue; }
                if (email is not null && !emails.Add(email)) { result.Add(new(i + 1, username, "Exists", "Email đã được tài khoản khác sử dụng")); continue; }
                existing.Add(username);
                var generated = string.IsNullOrEmpty(row.Password);
                var password = generated ? TemporaryPassword() : row.Password!;
                var u = new User { Username = username, FullName = name, Role = role, Email = email,
                    MustChangePassword = row.MustChangePassword ?? generated };
                u.PasswordHash = _hasher.HashPassword(u, password);
                _db.Users.Add(u);
                created.Add((i + 1, u, generated ? password : null));
            }
            catch (AppException ex) { result.Add(new(i + 1, row?.Username?.Trim() ?? "", "Invalid", ex.Message)); }
        }
        if (created.Count > 0)
            AuditTrail.Add(_db, actorId, await ActorNameAsync(actorId, ct), AuditAction.UserImport, "User", null,
                $"Tạo {created.Count}/{rows.Count} tài khoản: " + string.Join(", ", created.Take(20).Select(c => c.User.Username)));
        await _db.SaveChangesAsync(ct);
        result.AddRange(created.Select(c => new ImportUserRow(c.Row, c.User.Username, "Created",
            c.User.Role == Roles.Lecturer ? "Đã tạo giảng viên" : "Đã tạo sinh viên", c.Temp)));
        return result.OrderBy(r => r.Row).ToList();
    }
    public async Task<UserDto> UpdateUserAsync(int targetId, int actorId, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await _db.Users.FindAsync(new object[] { targetId }, ct) ?? throw new AppException(404, "User không tồn tại");
        var name = request.FullName?.Trim() ?? "";
        if (name.Length is < 2 or > 100) throw new AppException(400, "Họ tên cần 2–100 ký tự");
        var email = ProfileValidation.NormalizeEmail(request.Email);
        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            await ProfileValidation.RequireEmailFreeAsync(_db, email, targetId, ct);
        var role = request.Role?.Trim() ?? user.Role;
        var changes = new List<string>();
        if (user.FullName != name) changes.Add($"họ tên: {user.FullName} → {name}");
        if ((user.Email ?? "") != (email ?? "")) changes.Add($"email: {user.Email ?? "trống"} → {email ?? "trống"}");
        if (role != user.Role)
        {
            if (targetId == actorId) throw new AppException(400, "Không tự đổi vai trò của chính mình");
            if (user.Role == Roles.Admin || role is not (Roles.Student or Roles.Lecturer))
                throw new AppException(400, "Chỉ đổi vai trò giữa Sinh viên và Giảng viên");
            if (user.Role == Roles.Lecturer)
            {
                var owned = await _db.Courses.CountAsync(c => c.LecturerId == targetId && c.DeletedAt == null, ct);
                if (owned > 0) throw new AppException(409, $"Giảng viên đang phụ trách {owned} khóa học; đổi giảng viên của các khóa đó trước");
            }
            else
            {
                var enrolled = await _db.Enrollments.CountAsync(e => e.StudentId == targetId, ct);
                if (enrolled > 0) throw new AppException(409, $"Sinh viên đang ghi danh {enrolled} khóa học; gỡ ghi danh trước khi đổi sang giảng viên");
            }
            changes.Add($"vai trò: {user.Role} → {role}");
            user.Role = role;
            user.SecurityVersion++; // token cũ mang vai trò cũ hết hiệu lực
        }
        if (changes.Count == 0) return Dto(user);
        user.FullName = name;
        user.Email = email;
        AuditTrail.Add(_db, actorId, await ActorNameAsync(actorId, ct), AuditAction.UserUpdate, "User", user.Id, $"{user.Username}: {string.Join("; ", changes)}");
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new AppException(409, "Tài khoản vừa thay đổi; hãy tải lại danh sách"); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex)) { throw new AppException(409, "Email đã được tài khoản khác sử dụng"); }
        return Dto(user);
    }

    public async Task<List<BulkUserRow>> BulkAsync(int actorId, BulkUserRequest request, CancellationToken ct)
    {
        var ids = (request.UserIds ?? new List<int>()).Distinct().ToList();
        if (ids.Count is < 1 or > 200) throw new AppException(400, "Chọn từ 1 đến 200 tài khoản");
        var action = request.Action?.Trim().ToLowerInvariant();
        if (action is not ("lock" or "unlock" or "reset-password")) throw new AppException(400, "Thao tác phải là lock, unlock hoặc reset-password");
        var users = await _db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
        var actorName = await ActorNameAsync(actorId, ct);
        var rows = new List<BulkUserRow>();
        foreach (var id in ids)
        {
            if (!users.TryGetValue(id, out var user)) { rows.Add(new(id, "", "NotFound", "Không có tài khoản")); continue; }
            if (id == actorId) { rows.Add(new(id, user.Username, "Skipped", "Không thao tác trên tài khoản của chính mình")); continue; }
            switch (action)
            {
                case "lock" or "unlock":
                    var locked = action == "lock";
                    if (user.IsLocked == locked) { rows.Add(new(id, user.Username, "Skipped", locked ? "Đã khóa sẵn" : "Đang hoạt động")); break; }
                    user.IsLocked = locked;
                    user.SecurityVersion++;
                    AuditTrail.Add(_db, actorId, actorName, locked ? AuditAction.UserLock : AuditAction.UserUnlock, "User", id, user.Username + " (hàng loạt)");
                    rows.Add(new(id, user.Username, "Done", locked ? "Đã khóa" : "Đã mở khóa"));
                    break;
                default:
                    var temp = TemporaryPassword();
                    user.PasswordHash = _hasher.HashPassword(user, temp);
                    user.SecurityVersion++;
                    user.MustChangePassword = true;
                    AuditTrail.Add(_db, actorId, actorName, AuditAction.UserResetPassword, "User", id, user.Username + " (hàng loạt)");
                    rows.Add(new(id, user.Username, "Done", "Đã đặt lại mật khẩu", temp));
                    break;
            }
        }
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new AppException(409, "Có tài khoản vừa thay đổi; hãy tải lại danh sách và thử lại"); }
        return rows;
    }

    public async Task<string> ExportCsvAsync(string? search, string? role, bool? isLocked, CancellationToken ct)
    {
        var all = await Filter(search, role, isLocked).OrderBy(u => u.Id).Take(10000)
            .Select(u => new UserDto(u.Id, u.Username, u.FullName, u.Role, u.IsLocked, u.Email, u.CreatedAt, u.MustChangePassword, u.LastLoginAt)).ToListAsync(ct);
        static string Time(DateTime? v) => v is null ? "" : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc).ToString("yyyy-MM-dd HH:mm 'UTC'");
        var lines = new List<string> { "Id,Username,FullName,Email,Role,Locked,MustChangePassword,CreatedAt,LastLoginAt" };
        lines.AddRange(all.Select(u => string.Join(",", u.Id.ToString(), CsvCell.Quote(u.Username), CsvCell.Quote(u.FullName), CsvCell.Quote(u.Email), u.Role,
            u.IsLocked ? "yes" : "no", u.MustChangePassword ? "yes" : "no", Time(u.CreatedAt), Time(u.LastLoginAt))));
        return "\uFEFF" + string.Join("\r\n", lines) + "\r\n";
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
